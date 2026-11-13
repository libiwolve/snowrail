using System.Collections.Generic;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 资源分布资产的入口：新建 / 定位 / 重置 / 重扫。
    /// 每种资源自己的东西都在 `Assets/Settings/Resources/*.asset`，这里只负责把总表维护好。
    /// </summary>
    public static class PcgResourceTool
    {
        private const string SettingsDir = "Assets/Settings";
        private const string DefDir = "Assets/Settings/Resources";
        private const string ResourcePath = "Assets/Settings/PcgSettings/PcgResource.asset";
        private const string SettingsPath = "Assets/Settings/PcgSettings/PcgSettings.asset";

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
                asset.resources = CollectDefs();
                AssetDatabase.CreateAsset(asset, ResourcePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[PCG] 已新建 " + ResourcePath + "，自动收了 " + asset.resources.Length +
                          " 个资源定义（来自 " + DefDir + "）。");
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

        [MenuItem("Tools/Snowrail/地图 PCG/资源：重扫 Resources 文件夹（收进总表）", false, 47)]
        public static void RescanDefs()
        {
            PcgResourceSettings current = AssetDatabase.LoadAssetAtPath<PcgResourceSettings>(ResourcePath);
            if (current == null)
            {
                CreateOrSelect();
                return;
            }

            ResourceDef[] found = CollectDefs();
            current.resources = found;
            EditorUtility.SetDirty(current);
            AssetDatabase.SaveAssets();
            Debug.Log("[PCG] 已把 " + found.Length + " 个资源定义收进 PcgResource.resources（按 id 排序）。");
            Selection.activeObject = current;
            EditorGUIUtility.PingObject(current);
        }

        [MenuItem("Tools/Snowrail/地图 PCG/资源：重置成代码默认值（只重置两个全局旋钮）", false, 48)]
        public static void ResetToDefault()
        {
            PcgResourceSettings current = AssetDatabase.LoadAssetAtPath<PcgResourceSettings>(ResourcePath);
            if (current == null)
            {
                CreateOrSelect();
                return;
            }

            if (!EditorUtility.DisplayDialog("重置资源分布",
                "会把 " + ResourcePath + " 的 clumpScale / clump 恢复成代码默认值。\n" +
                "resources 列表和各资源自己的参数（在 " + DefDir + " 里）不受影响。", "重置", "取消"))
            {
                return;
            }

            PcgResourceSettings fresh = PcgResourceSettings.CreateDefault();
            bool keepApply = current.applyOnLoad;
            ResourceDef[] keepResources = current.resources;
            string keepName = current.name;
            EditorUtility.CopySerialized(fresh, current);
            // CopySerialized 会把 m_Name 一起覆盖成 fresh 的空名字 ⇒ 必须写回来，
            // 否则 Unity 报 "Main Object Name '' does not match filename 'PcgResource'"
            current.name = keepName;
            current.applyOnLoad = keepApply;
            current.resources = keepResources;
            Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(current);
            AssetDatabase.SaveAssets();
            Debug.Log("[PCG] 资源分布的全局旋钮已重置（资源列表保留 " + keepResources.Length + " 个）");
        }

        /// <summary>扫 `Assets/Settings/Resources` 下所有 ResourceDef，按 id 排序返回。</summary>
        private static ResourceDef[] CollectDefs()
        {
            if (!AssetDatabase.IsValidFolder(DefDir)) return new ResourceDef[0];

            string[] guids = AssetDatabase.FindAssets("t:ResourceDef", new[] { DefDir });
            List<ResourceDef> list = new List<ResourceDef>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                ResourceDef def = AssetDatabase.LoadAssetAtPath<ResourceDef>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (def != null) list.Add(def);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            return list.ToArray();
        }
    }
}
