using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 群落的设置资产：点一下菜单就新建/定位 `Assets/Settings/PcgBiome.asset`，
    /// 并自动挂到 `PcgSettings.asset` 的 biome 字段上。之后 10 条群落的门槛、地面色、树参数
    /// 全在那个资产的 Inspector 里改（改完点「地图 PCG ▸ 生成地图」重新生成看效果）。
    /// </summary>
    public static class PcgBiomeTool
    {
        private const string SettingsDir = "Assets/Settings";
        private const string BiomePath = "Assets/Settings/PcgSettings/PcgBiome.asset";
        private const string SettingsPath = "Assets/Settings/PcgSettings/PcgSettings.asset";

        [MenuItem("Tools/Snowrail/地图 PCG/群落：新建或定位 PcgBiome.asset", false, 61)]
        public static void CreateOrSelect()
        {
            PcgBiomeSettings biome = AssetDatabase.LoadAssetAtPath<PcgBiomeSettings>(BiomePath);
            if (biome == null)
            {
                if (!AssetDatabase.IsValidFolder(SettingsDir)) AssetDatabase.CreateFolder("Assets", "Settings");
                biome = PcgBiomeSettings.CreateDefault();
                AssetDatabase.CreateAsset(biome, BiomePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已新建群落设置：" + BiomePath + "（10 条默认群落）");
            }

            PcgSettings settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(SettingsPath);
            if (settings != null && settings.biome != biome)
            {
                settings.biome = biome;
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已把群落设置挂到 " + SettingsPath + " 的 biome 字段");
            }
            else if (settings == null)
            {
                Debug.LogWarning("[PCG] 没找到 " + SettingsPath + "，请先跑「地图 PCG ▸ 生成地图」生成一次参数资产");
            }

            Selection.activeObject = biome;
            EditorGUIUtility.PingObject(biome);
        }

        /// <summary>
        /// 把已经存在的 PcgBiome.asset 刷成代码里的默认值。
        /// 改了 `PcgBiomeSettings.CreateDefault()` 里的默认参数（比如落叶松的温度带、minBlobCells）之后，
        /// 已经建好的资产**不会自动跟着变** —— 资产是快照。点这个菜单同步一次，或在 Inspector 里手改。
        /// </summary>
        [MenuItem("Tools/Snowrail/地图 PCG/群落：重置成代码默认值（覆盖手改）", false, 62)]
        public static void ResetToDefault()
        {
            PcgBiomeSettings current = AssetDatabase.LoadAssetAtPath<PcgBiomeSettings>(BiomePath);
            if (current == null)
            {
                Debug.LogWarning("[PCG] 还没有 " + BiomePath + "，先点「群落：新建或定位 PcgBiome.asset」");
                return;
            }

            if (!EditorUtility.DisplayDialog("重置群落设置",
                    "会用代码里的 CreateDefault() 覆盖 " + BiomePath + " 的全部 10 条规则。\n" +
                    "你在 Inspector 里手改过的门槛 / 地面色 / 树参数都会丢。继续吗？", "重置", "取消"))
            {
                return;
            }

            bool keepApply = current.applyOnLoad;
            string keepName = current.name;
            PcgBiomeSettings fresh = PcgBiomeSettings.CreateDefault();
            EditorUtility.CopySerialized(fresh, current);
            current.name = keepName;   // CopySerialized 会连 m_Name 一起覆盖成空
            current.applyOnLoad = keepApply;
            UnityEngine.Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(current);
            AssetDatabase.SaveAssets();

            Selection.activeObject = current;
            EditorGUIUtility.PingObject(current);
            Debug.Log("[PCG] 群落设置已重置成代码默认值（10 条规则）。接着点「生成地图」看效果");
        }
    }
}
