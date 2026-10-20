// =============================================================================
//  EventUIPrefabBuilder.cs —— 生成事件 UI 预制体（Editor only）
//  归属：UI/Editor（和 InteriorHudBuilder / EventCardPopupBuilder 一个套路）。
//
//  ★ 生成什么：Assets/Prefabs/UI/EventUI.prefab
//      根节点「EventUI」= Canvas(ScreenSpaceOverlay, sortingOrder 110)
//			     + GraphicRaycaster + CanvasScaler(Constant Pixel Size)
//			     + EventPileView
//    牌堆容器 [Pile] 和牌桌窗口 [EventTableWindow] 由 EventPileView 在**运行时**自己建，
//    所以预制体里只有一层 —— 和 InteriorUI 那种"手摆进去"不同，但用法完全一样：
//    场景里的 EventUIHost 拖这个预制体 → `Services.UI.LoadUIPrefab(prefab)`。
//
//  ★ Canvas 用 Constant Pixel Size（和 InteriorUI 一致）：
//    这样字号就是真实像素，不会因为 Game 视图分辨率小而整体缩小（"字太小看不清"的元凶）。
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    public static class EventUIPrefabBuilder
    {
        private const string Folder = "Assets/Prefabs/UI";
        public const string PrefabPath = Folder + "/EventUI.prefab";

        [MenuItem("Tools/Snowrail/生成 EventUI 预制体（UI/EventUI.prefab）", false, 58)]
        public static void Build()
        {
            var prefab = BuildPrefab();
            if (prefab != null) Selection.activeObject = prefab;
        }

        /// <summary>预制体存在就返回现有的（不覆盖手改过的）；不存在就建一个。</summary>
        public static GameObject EnsurePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            return existing != null ? existing : BuildPrefab();
        }

        private static GameObject BuildPrefab()
        {
            var go = new GameObject("EventUI", typeof(RectTransform));

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;              // 高于 [UILayer](100)、低于转场黑幕(32767)

            go.AddComponent<GraphicRaycaster>();    // 有它才收得到点击

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;   // ★ 和 InteriorUI 一致
            scaler.scaleFactor = 1f;

            go.AddComponent<EventPileView>();       // 牌堆 / 牌桌窗口都由它在运行时建

            if (!AssetDatabase.IsValidFolder(Folder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
                    AssetDatabase.CreateFolder("Assets", "Prefabs");
                AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);

            if (prefab == null)
            {
                Debug.LogError($"[UI] 生成事件 UI 预制体失败：{PrefabPath}");
                return null;
            }

            Debug.Log($"[UI] 已生成事件 UI 预制体：{PrefabPath}" +
                      "（Canvas 110 / Constant Pixel Size / EventPileView）。" +
                      "用菜单 Tools/Snowrail/给当前场景加「事件 UI」把它挂进场景。");
            return prefab;
        }
    }
}
