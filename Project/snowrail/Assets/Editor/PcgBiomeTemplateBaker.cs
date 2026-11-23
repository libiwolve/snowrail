using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Rebuild derived meshes and views without recreating the artist's source prefabs.
    public static class PcgBiomeTemplateBaker
    {
        [MenuItem("Tools/Snowrail/沙盘美术/重烘选中表现配置的树模板")]
        static void RebuildSelected()
        {
            var world = Selection.activeObject as PcgWorldPresentation;
            if (!world || !world.vegetation || !world.vegetation.palette)
                throw new InvalidOperationException("请先选中已接入群落树模板的 PcgWorldPresentation 资产。");
            string parent = Path.GetDirectoryName(AssetDatabase.GetAssetPath(world)).Replace('\\', '/');
            string folder = AssetDatabase.GenerateUniqueAssetPath(parent + "/TreeTemplateBake");
            Rebuild(world, folder);
            Debug.Log("树模板已重烘：" + folder + "。源 Prefab 保留；已有森林块需主动重生成后采用新树形。", world);
        }

        public static void Rebuild(PcgWorldPresentation world, string folder)
        {
            if (!world || !world.vegetation || !world.vegetation.palette)
                throw new InvalidOperationException("缺少森林配置或树模板。");
            if (!folder.StartsWith("Assets/", StringComparison.Ordinal) || Directory.Exists(folder))
                throw new InvalidOperationException("请选择新的 Assets 子目录保存树模板烘焙结果。");
            var profile = world.vegetation;
            var templates = profile.palette.templates;
            Validate(profile, templates);
            if (profile.palette.source != world.world.settings.biome)
                throw new InvalidOperationException("树模板与世界群落配置不同源。");
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var staging = Object.Instantiate(profile);
            try
            {
                staging.palette = BakeModels(profile, templates, folder);
                var material = PcgForestViewAtlas.Bake(staging, folder);
                staging.overviewMaterial = material;
                PcgForestMaterialContract.Validate(staging, material, true);
                // Commit references only after both representations have baked successfully.
                Undo.RecordObjects(new Object[] { world, profile }, "重烘群落树模板");
                profile.palette = staging.palette;
                profile.overviewMaterial = material;
                world.groundForestOverviewMaterial = material;
                EditorUtility.SetDirty(world);
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(staging); }
        }

        public static PcgForestPalette BakeModels(PcgForestProfile profile, PcgBiomeTreeTemplate[] templates, string folder)
        {
            Validate(profile, templates);
            var palette = ScriptableObject.CreateInstance<PcgForestPalette>();
            palette.source = templates[0].source;
            palette.useBiomeShapes = true;
            palette.templates = (PcgBiomeTreeTemplate[])templates.Clone();
            var entries = new List<PcgForestPalette.Entry>();
            foreach (var template in templates)
            {
                var entry = new PcgForestPalette.Entry
                {
                    biome = template.biome, label = template.source.RuleOf(template.biome).name, models = new Mesh[3]
                };
                for (int variant = 0; variant < 3; variant++)
                {
                    var mesh = BakePrefab(template.prefabs[variant], profile.referenceHeight / template.referenceHeight,
                        "B" + template.biome + "Template" + variant);
                    AssetDatabase.CreateAsset(mesh, folder + "/" + mesh.name + ".asset");
                    entry.models[variant] = mesh;
                }
                entries.Add(entry);
            }
            palette.entries = entries.ToArray();
            AssetDatabase.CreateAsset(palette, folder + "/PrefabPalette.asset");
            return palette;
        }

        static void Validate(PcgForestProfile profile, PcgBiomeTreeTemplate[] templates)
        {
            if (!profile || profile.referenceHeight <= 0 || templates == null || templates.Length == 0)
                throw new InvalidOperationException("缺少可烘焙的群落树模板或基准高度。");
            var ids = new HashSet<int>();
            foreach (var template in templates)
            {
                if (!template) throw new InvalidOperationException("群落树模板引用为空。");
                template.Validate();
                if (template.source != templates[0].source || !ids.Add(template.biome))
                    throw new InvalidOperationException("群落树模板来源不同或群落编号重复：" + template.name);
            }
            if ((templates.Length + 1) * 168 > SystemInfo.maxTextureArraySlices)
                throw new InvalidOperationException("群落树图集超出设备纹理层数限制。");
        }

        static Mesh BakePrefab(GameObject prefab, float scale, string name)
        {
            var parts = new List<CombineInstance>();
            var root = prefab.transform;
            var origin = Matrix4x4.TRS(Vector3.zero, root.localRotation, root.localScale) * root.worldToLocalMatrix;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                bool active = true;
                for (var t = filter.transform; t != null; t = t.parent)
                {
                    active &= t.gameObject.activeSelf;
                    if (t == root) break;
                }
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!active || (renderer && !renderer.enabled)) continue;
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || mesh.colors32.Length != mesh.vertexCount)
                    throw new InvalidOperationException("树 Prefab 需要可读、带顶点颜色的网格：" + prefab.name);
                if (!renderer || renderer.sharedMaterials.Length != mesh.subMeshCount)
                    throw new InvalidOperationException("树 Prefab 子网格与材质数量不匹配：" + prefab.name);
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var material = renderer.sharedMaterials[sub];
                    if (!material || material.shader.name != "Snowrail/Journey Art")
                        throw new InvalidOperationException("树 Prefab 当前支持 Journey Art 顶点色材质：" + prefab.name);
                    parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub,
                        transform = Matrix4x4.Scale(Vector3.one * scale) * origin * filter.transform.localToWorldMatrix });
                }
            }
            if (parts.Count == 0) throw new InvalidOperationException("树 Prefab 没有可见网格：" + prefab.name);
            var result = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            result.CombineMeshes(parts.ToArray(), true, true);
            result.uv = new Vector2[result.vertexCount];
            result.RecalculateBounds();
            return result;
        }
    }
}
