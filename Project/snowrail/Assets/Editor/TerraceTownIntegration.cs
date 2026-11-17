using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static partial class TerraceTownReview
    {
        [MenuItem("Snowrail/Art/重建坡台暖院（使用当前组合配方）")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(ReviewOutput);
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var root = MapRoot(); var settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(SettingsPath);
            var data = MapDataLoader.LoadFromStreamingAssets();
            PcgClimate.Apply(data, settings.climate); PcgLakeBasin.Apply(data, settings); PcgBiome.Apply(data, settings.biome);
            PcgLayoutPreparation.Apply(data, settings);
            if (!data.Layout.Settlements.centers.Any(c => c.i == 9445 && c.lv == 2 && !c.lost)) throw new Exception("9445 已不是有人城镇。");
            var site = TerraceTownAssets.Build(data);
            settings.siteAppearances = settings.siteAppearances.Where(a => a.centerCell != 9445).Concat(new[] { site }).ToArray();
            EditorUtility.SetDirty(settings); PcgLayoutPreparation.Apply(data, settings);
            var terrain = Enumerable.Range(0, 6).Select(i => AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Terrain_" + MapData.TerrainName(i) + ".mat")).ToArray();
            var staging = new GameObject("Terrace scenery staging"); staging.transform.SetParent(root, false);
            var context = new PcgContext(data, settings, staging.transform, terrain, null);
            foreach (var layer in new IPcgLayer[] { new SettlementLayer(), new SoilLayer(), new BushLayer(), new TreeLayer(), new StoneLayer() }) layer.Build(context);
            int n = 0;
            foreach (var filter in staging.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || AssetDatabase.Contains(filter.sharedMesh)) continue;
                string path = Root + "/Meshes/Scene" + (n++).ToString("D3") + ".asset";
                filter.sharedMesh.name = Path.GetFileNameWithoutExtension(path);
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing) { EditorUtility.CopySerialized(filter.sharedMesh, existing); Object.DestroyImmediate(filter.sharedMesh); filter.sharedMesh = existing; EditorUtility.SetDirty(existing); }
                else AssetDatabase.CreateAsset(filter.sharedMesh, path);
            }
            foreach (Transform child in staging.transform.Cast<Transform>().ToArray())
            { var old = root.Find(child.name); if (old) Object.DestroyImmediate(old.gameObject); child.SetParent(root, false); }
            Object.DestroyImmediate(staging);
            var legacy = AssetDatabase.LoadAssetAtPath<PcgSettings>("Assets/Settings/PcgSettings.asset");
            EditorUtility.CopySerialized(settings, legacy); EditorUtility.SetDirty(legacy); AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("第二聚落保存失败。");
            File.WriteAllText(Path.Combine(ReviewOutput, "build-report.txt"), "Site=9445\nAppearance count=" + settings.siteAppearances.Length + "\nScene meshes=" + n + "\nRailway and terrain retained.\n");
            Verify();
        }
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath); var root = MapRoot();
            var settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(SettingsPath); var data = MapDataLoader.LoadFromStreamingAssets(); PcgLayoutPreparation.Apply(data, settings);
            var site = settings.siteAppearances.Single(a => a.centerCell == 9445);
            var town = root.Find("[PCG聚落]/[Town9445] " + site.name);
            if (!town) town = root.Find("[PCG聚落]").Cast<Transform>().Single(t => t.name.StartsWith("[Town9445]"));
            if (!root.Find("[PCG聚落]/[Town12941] 河湾暖站") || !root.Find("[PCG铁轨-河湾样式]")) throw new Exception("旧暖站或铁路丢失。");
            var distances = new System.Collections.Generic.List<string>();
            foreach (Transform group in town)
            foreach (Transform module in group)
            {
                if (group.name == "Paths and stepped approaches") continue;
                float min = float.PositiveInfinity;
                foreach (var filter in module.GetComponentsInChildren<MeshFilter>()) foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var p = root.InverseTransformPoint(filter.transform.TransformPoint(vertex)); min = Mathf.Min(min, data.Placement.RailDistance(p.x,p.z));
                }
                distances.Add(module.name + " nearest track center=" + min.ToString("F3"));
                if(min < .62f) throw new Exception("建筑侵入轨道净空："+module.name+" "+min);
            }
            File.WriteAllLines(Path.Combine(ReviewOutput,"rail-clearance.txt"),distances);
            foreach (var zone in site.zones)
                if (!data.Placement.Blocks(zone.bounds.center.x, zone.bounds.center.z)) throw new Exception("新区净空未生效。");
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                if (!renderer.GetComponent<MeshFilter>()?.sharedMesh || renderer.sharedMaterials.Any(m => !m)) throw new Exception("缺失模型或材质：" + renderer.name);
            var test = new GameObject("Two town regeneration check");
            try
            {
                new SettlementLayer().Build(new PcgContext(data, settings, test.transform, new[] { AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Terrain_山.mat") }, null));
                if (test.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("[Town")) != 2) throw new Exception("两个聚落未同时重建。");
                foreach (var f in test.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh && !AssetDatabase.Contains(f.sharedMesh)) Object.DestroyImmediate(f.sharedMesh);
            }
            finally { Object.DestroyImmediate(test); }
            Capture(root, site.position + new Vector3(-.7f, 1, -2.1f), 13, "02-terrace-after.png", 20);
            Capture(root, site.position + new Vector3(-.7f, 1, -2.1f), 10, "03-terrace-close.png", 100);
            Capture(root, new Vector3(302, 5.5f, 63), 13, "04-riverbend-comparison.png", 60);
            File.WriteAllText(Path.Combine(ReviewOutput,"verified.txt"),"PASS: saved scene, two settlement appearances regenerated, new zones respected, models/materials resolved. Visual inspection still required.");
            Debug.Log("TERRACE_SAVED_VERIFIED");
        }
        [MenuItem("Snowrail/Art/定位 Sandbox 中的坡台暖院")]
        public static void FocusTerrace()
        {
            var town = Object.FindObjectsOfType<Transform>().FirstOrDefault(t => t.name.StartsWith("[Town9445]"));
            if (!town) { Debug.LogWarning("请先打开已更新的 SandboxMap 场景。"); return; }
            Selection.activeGameObject = town.gameObject;
            if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.Frame(SettlementCompositionBaker.BoundsOf(town.gameObject), false);
        }
    }
}
