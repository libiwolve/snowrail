using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Exploration;

namespace Snowrail.EditorTools
{
    /// <summary>
    /// 从 Art/EventLandmarks/Prefabs 生成 Resources/Expedition/EventLandmarks.asset。
    /// 用 AssetDatabase 真引用代替手写 YAML，避免 prefab fileID 猜错。
    /// 菜单：Snowrail/探险/重建事件地标 3D 素材表。
    /// </summary>
    public static class ExpeditionPoiArtBuilder
    {
        private static readonly string[] Names = { "Camp", "Tower", "Ruins", "Chapel", "Depot", "Beacon" };
        private const string PrefabDir = "Assets/Art/EventLandmarks/Prefabs";
        private const string AssetDir = "Assets/Resources/Expedition";
        private const string AssetPath = AssetDir + "/EventLandmarks.asset";

        [MenuItem("Snowrail/探险/重建事件地标 3D 素材表")]
        public static void Build()
        {
            Directory.CreateDirectory(AssetDir);
            var prefabs = new GameObject[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                string path = PrefabDir + "/" + Names[i] + ".prefab";
                prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefabs[i] == null)
                    Debug.LogError("[地标素材] 找不到 prefab：" + path);
            }

            var asset = AssetDatabase.LoadAssetAtPath<ExpeditionPoiArt>(AssetPath);
            bool created = asset == null;
            if (created) asset = ScriptableObject.CreateInstance<ExpeditionPoiArt>();
            asset.prefabs = prefabs;
            if (created) AssetDatabase.CreateAsset(asset, AssetPath);
            else EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int missing = 0;
            for (int i = 0; i < prefabs.Length; i++) if (prefabs[i] == null) missing++;
            Debug.Log("[地标素材] " + (created ? "已创建 " : "已更新 ") + AssetPath +
                      "：" + (prefabs.Length - missing) + "/" + prefabs.Length + " 个 prefab，缺失 " + missing + "。");
        }
    }
}
