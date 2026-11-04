using Snowrail.Map.PCG;
using UnityEditor;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 资源分布资产的入口。和聚落那套一样：
    /// 新建 / 定位 / 重置成代码默认值。参数全在 Inspector 里改，代码里不留魔法数字。
    /// </summary>
    public static class PcgResourceTool
    {
        private const string SettingsDir = "Assets/Settings";
        private const string ResourcePath = "Assets/Settings/PcgResource.asset";
        private const string SettingsPath = "Assets/Settings/PcgSettings.asset";

        [MenuItem("Tools/Snowrail/地图 PCG/资源：新建或定位 PcgResource.asset", false, 46)]
        public static void CreateOrSelect()
        {
            PcgResourceSettings asset = AssetDatabase.LoadAssetAtPath<PcgResourceSettings>(ResourcePath);
            if (asset == null)
            {
                if (!AssetDatabase.IsValidFolder(SettingsDir))
                {
                    AssetDatabase.CreateFolder("Assets", "Settings");
                }
                asset = PcgResourceSettings.CreateDefault();
                AssetDatabase.CreateAsset(asset, ResourcePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已新建 " + ResourcePath + "（六种资源的默认表）。" +
                          "下面是把它挂到 PcgSettings 上。");
            }

            PcgSettings settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(SettingsPath);
            if (settings != null && settings.resource != asset)
            {
                settings.resource = asset;
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已把 " + ResourcePath + " 挂到 PcgSettings.resource");
            }

            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        [MenuItem("Tools/Snowrail/地图 PCG/资源：重置成代码默认值（覆盖手改）", false, 47)]
        public static void ResetToDefault()
        {
            PcgResourceSettings current = AssetDatabase.LoadAssetAtPath<PcgResourceSettings>(ResourcePath);
            if (current == null)
            {
                CreateOrSelect();
                return;
            }

            if (!EditorUtility.DisplayDialog("重置资源分布",
                "会把 " + ResourcePath + " 里的全部规则和数值覆盖成代码默认值。\n手改会丢，确定吗？", "覆盖", "取消"))
            {
                return;
            }

            bool keepApply = current.applyOnLoad;
            PcgResourceSettings fresh = PcgResourceSettings.CreateDefault();
            EditorUtility.CopySerialized(fresh, current);
            current.applyOnLoad = keepApply;
            Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(current);
            AssetDatabase.SaveAssets();
            Debug.Log("[PCG] 资源分布已重置成代码默认值");
        }
    }
}
