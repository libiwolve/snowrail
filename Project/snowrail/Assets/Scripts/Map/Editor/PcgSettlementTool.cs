using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 聚落的设置资产：点一下菜单就新建/定位 `Assets/Settings/PcgSettlement.asset`，
    /// 旧宜居算法参数仅供历史实验；现役占地由 PcgSettings.layoutSource 决定。
    /// 并自动挂到 `PcgSettings.asset` 的 settlement 字段上。之后四要素权重、人气尺度、
    /// 阈值分位、村/镇/城的面积门槛全在那个资产的 Inspector 里改
    /// （改完点「地图 PCG ▸ 生成地图」重新生成看 Console 那行 `[PCG] 聚落：`）。
    /// </summary>
    public static class PcgSettlementTool
    {
        private const string SettingsDir = "Assets/Settings";
        private const string SettlementPath = "Assets/Settings/PcgSettings/PcgSettlement.asset";
        private const string SettingsPath = "Assets/Settings/PcgSettings/PcgSettings.asset";

        [MenuItem("Tools/Snowrail/地图 PCG/聚落：新建或定位 PcgSettlement.asset", false, 63)]
        public static void CreateOrSelect()
        {
            PcgSettlementSettings town =
                AssetDatabase.LoadAssetAtPath<PcgSettlementSettings>(SettlementPath);
            if (town == null)
            {
                if (!AssetDatabase.IsValidFolder(SettingsDir)) AssetDatabase.CreateFolder("Assets", "Settings");
                town = PcgSettlementSettings.CreateDefault();
                AssetDatabase.CreateAsset(town, SettlementPath);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已新建聚落设置：" + SettlementPath +
                          "（宜居分 水0.32 / 平0.38 / 木0.30 / 风0，人气 9 格，阈值 90% 分位，最多 5 个聚落）");
            }

            PcgSettings settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(SettingsPath);
            if (settings != null && settings.settlement != town)
            {
                settings.settlement = town;
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已把聚落设置挂到 " + SettingsPath + " 的 settlement 字段");
            }
            else if (settings == null)
            {
                Debug.LogWarning("[PCG] 没找到 " + SettingsPath + "，请先跑「地图 PCG ▸ 生成地图」生成一次参数资产");
            }

            Selection.activeObject = town;
            EditorGUIUtility.PingObject(town);
        }

        /// <summary>
        /// 把已经存在的 PcgSettlement.asset 刷成代码里的默认值。
        /// 资产是快照 —— 改了 `PcgSettlementSettings` 里的字段默认值之后，已建好的资产不会自动跟着变。
        /// </summary>
        [MenuItem("Tools/Snowrail/地图 PCG/聚落：重置成代码默认值（覆盖手改）", false, 64)]
        public static void ResetToDefault()
        {
            PcgSettlementSettings current =
                AssetDatabase.LoadAssetAtPath<PcgSettlementSettings>(SettlementPath);
            if (current == null)
            {
                // 还没有资产时别只丢一句警告：直接按默认值建出来，用户点哪个菜单都能用。
                CreateOrSelect();
                Debug.Log("[PCG] 原来没有 " + SettlementPath + "，已按代码默认值新建（不需要再重置一次）");
                return;
            }

            if (!EditorUtility.DisplayDialog("重置聚落设置",
                    "会用代码里的默认值覆盖 " + SettlementPath + " 的全部参数。\n" +
                    "你在 Inspector 里手改过的权重 / 阈值 / 面积门槛都会丢。继续吗？", "重置", "取消"))
            {
                return;
            }

            bool keepApply = current.applyOnLoad;
            string keepName = current.name;
            PcgSettlementSettings fresh = PcgSettlementSettings.CreateDefault();
            EditorUtility.CopySerialized(fresh, current);
            current.name = keepName;   // CopySerialized 会连 m_Name 一起覆盖成空
            current.applyOnLoad = keepApply;
            UnityEngine.Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(current);
            AssetDatabase.SaveAssets();

            Selection.activeObject = current;
            EditorGUIUtility.PingObject(current);
            Debug.Log("[PCG] 聚落设置已重置成代码默认值。接着点「生成地图」看效果");
        }
    }
}
