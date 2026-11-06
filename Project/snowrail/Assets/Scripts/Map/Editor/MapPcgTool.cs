using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 程序化地图的菜单入口。这里**只做三件事**：找参数资产、找数据、调 PcgMapGenerator。
    /// 想改效果请去改对应的 Layer（Layers/ 目录）或参数资产，不要改这个文件。
    /// </summary>
    public static class MapPcgTool
    {
        private const string SettingsPath = "Assets/Settings/PcgSettings.asset";
        private const string TreeMatPath = "Assets/Materials/PCG/TreePine.mat";

        [MenuItem("Tools/Snowrail/地图 PCG/生成地图（读 StreamingAssets）", false, 40)]
        public static void Generate()
        {
            MapData data = MapDataLoader.LoadFromStreamingAssets();
            if (data == null) return;

            PcgSettings settings = LoadOrCreateSettings();
            PcgMaterials mats = new PcgMaterials().EnsureAll(false);   // 不覆盖你手改的颜色
            EnsureTreeMaterial(settings);
            EnsureSteamMaterial(settings, mats);

            GameObject old = GameObject.Find(PcgMapGenerator.RootName);
            if (old != null)
            {
                Undo.RegisterFullObjectHierarchyUndo(old, "重建 PCG 地图");
                Object.DestroyImmediate(old);
            }

            var generator = new PcgMapGenerator();
            GameObject root = generator.Generate(data, settings, mats.TerrainMats, mats.WaterKinds);
            if (root != null)
            {
                Undo.RegisterCreatedObjectUndo(root, "生成 PCG 地图");
                Selection.activeGameObject = root;
            }
        }

        [MenuItem("Tools/Snowrail/地图 PCG/清除", false, 41)]
        public static void Clear()
        {
            GameObject old = GameObject.Find(PcgMapGenerator.RootName);
            if (old == null)
            {
                Debug.Log("[PCG] 场景里没有 " + PcgMapGenerator.RootName);
                return;
            }
            Undo.RegisterFullObjectHierarchyUndo(old, "删除 PCG 地图");
            Object.DestroyImmediate(old);
            Debug.Log("[PCG] 已删除 " + PcgMapGenerator.RootName);
        }

        [MenuItem("Tools/Snowrail/地图 PCG/重置材质颜色（覆盖手改）", false, 42)]
        public static void RebuildMaterials()
        {
            new PcgMaterials().EnsureAll(true);
            Debug.Log("[PCG] 材质颜色已重置回代码默认值：" + PcgMaterials.Dir);
        }

        /// <summary>
        /// 诊断：把「材质现在是什么色 + 场景光照/雾/环境光是什么」全部打到 Console。
        /// 用来分辨「颜色没生效」到底卡在材质、光照、还是全屏后期。
        /// </summary>
        [MenuItem("Tools/Snowrail/地图 PCG/诊断：打印材质与光照", false, 43)]
        public static void Diagnose()
        {
            Debug.Log("========== [PCG 诊断] 材质 ==========");
            string[] dirs = { PcgMaterials.Dir, "Assets/Materials/PCG" };
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int d = 0; d < dirs.Length; d++)
            {
                string[] guids = AssetDatabase.FindAssets("t:Material", new[] { dirs[d] });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (!seen.Add(path)) continue;
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null) continue;
                    Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.magenta;
                    Debug.Log(string.Format("  {0}  shader={1}  _BaseColor=({2:F3},{3:F3},{4:F3},{5:F2})",
                        path, m.shader != null ? m.shader.name : "<null>", c.r, c.g, c.b, c.a));
                }
            }

            Debug.Log("========== [PCG 诊断] 光照 / 雾 / 天空 ==========");
            Debug.Log(string.Format("  ambientMode={0}  ambientLight=({1:F3},{2:F3},{3:F3})  ambientIntensity={4:F2}",
                RenderSettings.ambientMode, RenderSettings.ambientLight.r, RenderSettings.ambientLight.g,
                RenderSettings.ambientLight.b, RenderSettings.ambientIntensity));
            Debug.Log(string.Format("  fog={0}  fogMode={1}  fogColor=({2:F3},{3:F3},{4:F3})  fogDensity={5:F4}",
                RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor.r, RenderSettings.fogColor.g,
                RenderSettings.fogColor.b, RenderSettings.fogDensity));
            Debug.Log(string.Format("  skybox={0}  sun={1}",
                RenderSettings.skybox != null ? RenderSettings.skybox.name : "<null>",
                RenderSettings.sun != null ? RenderSettings.sun.name : "<null>"));
            if (RenderSettings.sun != null)
            {
                Light L = RenderSettings.sun;
                Debug.Log(string.Format("  sun.color=({0:F3},{1:F3},{2:F3})  sun.intensity={3:F2}  sun.rot=({4:F1},{5:F1},{6:F1})",
                    L.color.r, L.color.g, L.color.b, L.intensity,
                    L.transform.eulerAngles.x, L.transform.eulerAngles.y, L.transform.eulerAngles.z));
            }
        }

        /// <summary>树材质：没有就建一张（优先用 TerrainFlat，它吃顶点色 ⇒ 每棵树明暗不同）</summary>
        private static void EnsureTreeMaterial(PcgSettings settings)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(TreeMatPath);
            if (m == null)
            {
                Shader sh = Shader.Find("Snowrail/TerrainFlat");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(sh);
                m.name = "TreePine";
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                if (!AssetDatabase.IsValidFolder("Assets/Materials/PCG"))
                    AssetDatabase.CreateFolder("Assets/Materials", "PCG");
                AssetDatabase.CreateAsset(m, TreeMatPath);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已创建树材质：" + TreeMatPath);
            }
            if (settings.treeMaterial == null)
            {
                settings.treeMaterial = m;
                EditorUtility.SetDirty(settings);
            }
        }

        /// <summary>蒸汽粒子材质：没有就建一张，并挂到 settings.steamMaterial（留空 = 地热层不冒气）</summary>
        private static void EnsureSteamMaterial(PcgSettings settings, PcgMaterials mats)
        {
            Material m = mats.EnsureSteam();
            if (m == null) return;
            if (settings.steamMaterial == null)
            {
                settings.steamMaterial = m;
                EditorUtility.SetDirty(settings);
                Debug.Log("[PCG] 已把蒸汽材质挂到 PcgSettings.steamMaterial");
            }
        }

        [MenuItem("Tools/Snowrail/地图 PCG/选中参数资产", false, 43)]
        public static void SelectSettings()
        {
            Selection.activeObject = LoadOrCreateSettings();
        }

        /// <summary>参数资产：没有就建一个，之后所有可调数值都在 Inspector 里改</summary>
        private static PcgSettings LoadOrCreateSettings()
        {
            PcgSettings settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(SettingsPath);
            if (settings != null) return settings;

            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
                AssetDatabase.CreateFolder("Assets", "Settings");

            settings = PcgSettings.CreateDefault();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[PCG] 已创建参数资产：" + SettingsPath);
            return settings;
        }
    }
}
