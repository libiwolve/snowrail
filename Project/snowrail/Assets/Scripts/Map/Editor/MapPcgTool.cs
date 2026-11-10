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
        private const string SettingsPath = "Assets/Settings/PcgSettings/PcgSettings.asset";
        private const string TreeMatPath = "Assets/Materials/PCG/TreePine.mat";

        [MenuItem("Tools/Snowrail/地图 PCG/生成地图（读 StreamingAssets）", false, 40)]
        public static void Generate()
        {
            var managed = GameObject.Find(PcgMapGenerator.RootName);
            if (managed && managed.GetComponent<PcgSceneBootstrap>())
                throw new System.InvalidOperationException("此场景由轻量配方管理，请使用 Snowrail/沙盘交付/生成当前场景预览（不写入场景）。");
            MapData data = MapDataLoader.LoadFromStreamingAssets();
            if (data == null) return;

            PcgSettings settings = LoadOrCreateSettings();
            FillMissingSubAssets(settings);                            // ★ 老 asset 里空着的子资产先补上，否则下面全是 NRE
            PcgMaterials mats = new PcgMaterials().EnsureAll(false);   // 不覆盖你手改的颜色
            EnsureTreeMaterial(settings);
            EnsureSteamMaterial(settings, mats);

            // Validate the new layout before touching an existing scene root.
            PcgLayoutPreparation.Apply(data, settings);
            if (settings.railwayAppearance is PcgBakedRailAppearance baked &&
                baked.sourceSignature != PcgBakedRailAppearance.Signature(data))
                throw new System.InvalidOperationException("铁路外观与地图不匹配，原场景未改动。");

            GameObject old = GameObject.Find(PcgMapGenerator.RootName);
            Vector3 previousPosition = old ? old.transform.position : Vector3.zero;
            Quaternion previousRotation = old ? old.transform.rotation : Quaternion.identity;
            Vector3 previousScale = old ? old.transform.localScale : Vector3.one;
            var generator = new PcgMapGenerator();
            GameObject root = generator.Generate(data, settings, mats.TerrainMats, mats.WaterKinds);
            if (root != null)
            {
                if (old) Undo.DestroyObjectImmediate(old);
                root.transform.SetPositionAndRotation(previousPosition, previousRotation);
                root.transform.localScale = previousScale;
                var system = root.AddComponent<PcgMapSystem>();
                system.generationSettings = settings;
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
            if (old.GetComponent<PcgSceneBootstrap>())
                throw new System.InvalidOperationException("轻量沙盘根被相机/地图系统引用，请使用 Snowrail/沙盘交付/清除当前场景预览。");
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
            if (settings.tree.treeMaterial == null)
            {
                settings.tree.treeMaterial = m;
                EditorUtility.SetDirty(settings.tree);
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>Repair missing references with persistent, independently editable assets.</summary>
        private static void FillMissingSubAssets(PcgSettings s)
        {
            s.climate = EnsureAsset(s.climate, "PcgClimate", PcgClimateSettings.CreateDefault);
            s.biome = EnsureAsset(s.biome, "PcgBiome", PcgBiomeSettings.CreateDefault);
            s.settlement = EnsureAsset(s.settlement, "PcgSettlement", PcgSettlementSettings.CreateDefault);
            s.resource = EnsureAsset(s.resource, "PcgResource", PcgResourceSettings.CreateDefault);
            s.terrain = EnsureAsset(s.terrain, "PcgTerrain", PcgTerrainSettings.CreateDefault);
            s.snow = EnsureAsset(s.snow, "PcgSnow", PcgSnowSettings.CreateDefault);
            s.steam = EnsureAsset(s.steam, "PcgSteam", PcgSteamSettings.CreateDefault);
            s.water = EnsureAsset(s.water, "PcgWater", PcgWaterSettings.CreateDefault);
            s.tree = EnsureAsset(s.tree, "PcgTree", PcgTreeSettings.CreateDefault);
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
        }

        private static T EnsureAsset<T>(T current, string name, System.Func<T> create) where T : ScriptableObject
        {
            if (current && AssetDatabase.Contains(current)) return current;
            string path = "Assets/Settings/PcgSettings/" + name + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<T>(path);
            if (saved) return saved;
            var asset = current ? current : create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>蒸汽粒子材质：没有就建一张，并挂到 settings.steamMaterial（留空 = 地热层不冒气）</summary>
        private static void EnsureSteamMaterial(PcgSettings settings, PcgMaterials mats)
        {
            Material m = mats.EnsureSteam();
            if (m == null) return;
            if (settings.steam.steamMaterial == null)
            {
                settings.steam.steamMaterial = m;
                EditorUtility.SetDirty(settings.steam);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已把蒸汽材质挂到 PcgSettings.steam.steamMaterial");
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

            if (!AssetDatabase.IsValidFolder("Assets/Settings/PcgSettings"))
                AssetDatabase.CreateFolder("Assets/Settings", "PcgSettings");
            settings = ScriptableObject.CreateInstance<PcgSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[PCG] 已创建参数资产：" + SettingsPath);
            return settings;
        }
    }
}
