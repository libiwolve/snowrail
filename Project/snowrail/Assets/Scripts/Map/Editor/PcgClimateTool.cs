using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 气候与冰的设置资产：点一下菜单就新建/定位 `Assets/Settings/PcgClimate.asset`，
    /// 并自动挂到 `PcgSettings.asset` 的 climate 字段上。之后所有温度/冰参数都在那个资产的 Inspector 里改。
    /// </summary>
    public static class PcgClimateTool
    {
        private const string SettingsDir = "Assets/Settings";
        private const string ClimatePath = "Assets/Settings/PcgSettings/PcgClimate.asset";
        private const string SettingsPath = "Assets/Settings/PcgSettings/PcgSettings.asset";

        [MenuItem("Tools/Snowrail/地图 PCG/气候与冰：新建或定位 PcgClimate.asset", false, 60)]
        public static void CreateOrSelect()
        {
            PcgClimateSettings climate = AssetDatabase.LoadAssetAtPath<PcgClimateSettings>(ClimatePath);
            if (climate == null)
            {
                if (!AssetDatabase.IsValidFolder(SettingsDir)) AssetDatabase.CreateFolder("Assets", "Settings");
                climate = PcgClimateSettings.CreateDefault();
                AssetDatabase.CreateAsset(climate, ClimatePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已新建气候与冰设置：" + ClimatePath);
            }

            PcgSettings settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(SettingsPath);
            if (settings != null && settings.climate != climate)
            {
                settings.climate = climate;
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已把气候设置挂到 " + SettingsPath + " 的 climate 字段");
            }
            else if (settings == null)
            {
                Debug.LogWarning("[PCG] 没找到 " + SettingsPath + "，请先跑「地图 PCG ▸ 生成地图」生成一次参数资产");
            }

            Selection.activeObject = climate;
            EditorGUIUtility.PingObject(climate);
        }
    }
}
