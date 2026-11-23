using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgSceneDeliveryTools
    {
        public const string RecipePath = "Assets/Settings/PcgSettings/SandboxSceneRecipe.asset";
        static readonly HashSet<string> GeneratedLayers = new HashSet<string> {
            "[PCG地形]", "[PCG湖泊]", "[PCG水面]", "[PCG积雪]", "[PCG土斑]", "[PCG灌木]",
            "[PCG树]", "[PCG石头]", "[PCG聚落]", "[PCG铁轨]", "[PCG铁轨-河湾样式]", "[PCG废墟]", "[PCG地热]"
        };

        [MenuItem("Snowrail/沙盘交付/生成当前场景预览（不写入场景）")]
        public static void Preview()
        {
            if (SceneManager.GetActiveScene().path == PcgLocalSandbox.LocalPath)
            { PcgLocalSandbox.Regenerate(); return; }
            var bootstrap = FindBootstrap(SceneManager.GetActiveScene());
            bootstrap.Generate();
            foreach (var scatter in sceneScatters(bootstrap.gameObject.scene))
                if (scatter.generateOnLoad) scatter.Rebuild();
            Selection.activeGameObject = bootstrap.gameObject;
            SceneView.RepaintAll();
        }

        [MenuItem("Snowrail/沙盘交付/清除当前场景预览")]
        public static void ClearPreview()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path == PcgLocalSandbox.LocalPath)
                throw new InvalidOperationException("本地沙盘为持久场景；需要更新请使用“重新生成并保存本地沙盘”。");
            FindBootstrap(scene).Clear();
            foreach (var scatter in sceneScatters(scene)) if (scatter.generateOnLoad) scatter.ClearGenerated();
        }

        static HexTreeScatter[] sceneScatters(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<HexTreeScatter>(true)).ToArray();

        public static PcgSceneBootstrap FindBootstrap(Scene scene)
        {
            var values = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PcgSceneBootstrap>(true)).ToArray();
            if (values.Length != 1) throw new InvalidOperationException("请先打开已配置的轻量沙盘场景。");
            return values[0];
        }

        // Explicit one-time migration. Never automatically runs on import or opens the user's main scene.
        public static void Convert(Scene scene, string destination)
        {
            var roots = scene.GetRootGameObjects();
            var pcg = roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "[PCG]");
            if (pcg.GetComponent<PcgSceneBootstrap>()) throw new InvalidOperationException("场景已是轻量版本，无需再转换。");
            var remove = pcg.Cast<Transform>().Where(t => GeneratedLayers.Contains(t.name)).ToArray();
            if (remove.Length == 0) throw new InvalidOperationException("没有识别到可重建的地图层。");
            CheckReferences(scene, remove);
            var scatters = sceneScatters(scene);
            foreach (var scatter in scatters)
            {
                if (!scatter.treeMesh || !scatter.treeMaterial) throw new InvalidOperationException("旧装饰树缺少模型/材质，不能安全转为按需生成。");
                CheckReferences(scene, scatter.transform.Cast<Transform>().Where(t => t.name.StartsWith("Trees_")).ToArray());
            }
            var settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(PcgPhaseOneAssets.SettingsPath);
            var recipe = AssetDatabase.LoadAssetAtPath<PcgSceneRecipe>(RecipePath);
            if (!recipe)
            {
                recipe = ScriptableObject.CreateInstance<PcgSceneRecipe>();
                AssetDatabase.CreateAsset(recipe, RecipePath);
            }
            recipe.settings = settings;
            recipe.terrainMaterials = Enumerable.Range(0, MapData.TerrainCount).Select(i =>
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Terrain_" + MapData.TerrainName(i) + ".mat")).ToArray();
            recipe.waterMaterials = Enumerable.Range(0, MapData.IceKindCount).Select(i =>
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Water_" + WaterLayer.IceName(i) + ".mat")).ToArray();
            recipe.Validate();
            EditorUtility.SetDirty(recipe);
            var bootstrap = pcg.gameObject.AddComponent<PcgSceneBootstrap>();
            bootstrap.recipe = recipe;
            // Build first: a missing dependency or invalid layout cannot erase the existing scenery.
            bootstrap.Generate();
            try { CheckReusableArt(remove, bootstrap.GeneratedRoot); }
            catch { bootstrap.Clear(); Object.DestroyImmediate(bootstrap); throw; }
            foreach (var layer in remove) Object.DestroyImmediate(layer.gameObject);
            foreach (var scatter in scatters)
            {
                scatter.ClearGenerated();
                scatter.generateOnLoad = true;
                scatter.Rebuild();
                EditorUtility.SetDirty(scatter);
            }
            foreach (var system in roots.SelectMany(g => g.GetComponentsInChildren<PcgMapSystem>(true)))
            {
                system.generationSettings = settings;
                var serialized = new SerializedObject(system);
                serialized.FindProperty("mapRoot").objectReferenceValue = pcg;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, destination)) throw new IOException("轻量场景保存失败。");
        }

        static void CheckReferences(Scene scene, Transform[] removed)
        {
            var objects = new HashSet<Object>();
            foreach (var root in removed)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    objects.Add(t.gameObject);
                    foreach (var c in t.GetComponents<Component>()) if (c) objects.Add(c);
                }
            foreach (var component in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)))
            {
                if (!component || objects.Contains(component) || component is Transform) continue;
                var serialized = new SerializedObject(component);
                var property = serialized.GetIterator();
                while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && objects.Contains(property.objectReferenceValue))
                        throw new InvalidOperationException(component.name + "." + property.propertyPath + " 引用了将重建的对象，请先改为数据/根节点绑定。");
            }
        }

        static void CheckReusableArt(Transform[] oldLayers, Transform generated)
        {
            var oldArt = oldLayers.SelectMany(t=>t.GetComponentsInChildren<Transform>(true))
                .Where(t=>t.name.StartsWith("[Town") || t.name=="[PCG铁轨-河湾样式]");
            foreach (var old in oldArt)
            {
                var next = generated.GetComponentsInChildren<Transform>(true).SingleOrDefault(t=>t.name==old.name);
                if (!next || !SameGeometry(old,next))
                    throw new InvalidOperationException(old.name+" 与配方外观不同，请先将场景修改回写美术资产；原生成层未删除。");
            }
        }

        static bool SameGeometry(Transform a, Transform b)
        {
            var left=a.GetComponentsInChildren<MeshFilter>(true); var right=b.GetComponentsInChildren<MeshFilter>(true);
            if(left.Length!=right.Length)return false;
            for(int i=0;i<left.Length;i++)
            {
                if(left[i].name!=right[i].name)return false;
                var x=left[i].transform.localToWorldMatrix;var y=right[i].transform.localToWorldMatrix;
                for(int k=0;k<16;k++) if(Mathf.Abs(x[k]-y[k])>.001f)return false;
                var lm=left[i].sharedMesh;var rm=right[i].sharedMesh;
                if(!lm || !rm || lm.vertexCount!=rm.vertexCount)return false;
                if(lm!=rm && (!lm.vertices.SequenceEqual(rm.vertices) || !lm.triangles.SequenceEqual(rm.triangles)))return false;
                var lr=left[i].GetComponent<MeshRenderer>();var rr=right[i].GetComponent<MeshRenderer>();
                if(lr && (!rr || !lr.sharedMaterials.SequenceEqual(rr.sharedMaterials)))return false;
            }
            return true;
        }
    }
}
