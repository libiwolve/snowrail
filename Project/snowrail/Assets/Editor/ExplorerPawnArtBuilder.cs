using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>把 hy3d 棋子模型写回 ExplorerToken.prefab，保持 prefab GUID 不变。</summary>
    public static class ExplorerPawnArtBuilder
    {
        const string FbxPath = "Assets/Models/HY3D/ExplorerPawnBustV2/ExplorerPawnBustV2.fbx";
        const string PrefabPath = "Assets/Resources/Expedition/ExplorerToken.prefab";

        [MenuItem("Snowrail/探险/应用 hy3d 棋子模型")]
        public static void Build()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbx == null) { Debug.LogError("[棋子] 找不到 " + FbxPath); return; }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            go.name = "ExplorerToken";
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log("[棋子] 已写回 " + PrefabPath);
        }
    }
}
