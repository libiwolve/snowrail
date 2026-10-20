// =============================================================================
//  EventUIPrefabBuilder.cs —— 生成事件 UI 预制体（Editor only）
//  归属：UI/Editor（和 InteriorHudBuilder / EventCardPopupBuilder 一个套路）。
//
//  ★ 生成什么：Assets/Prefabs/UI/EventUI.prefab
//      根节点「EventUI」= Canvas(ScreenSpaceOverlay, sortingOrder 110)
//			     + GraphicRaycaster + CanvasScaler(Constant Pixel Size)
//			     + EventPileView
//			     ├─ [Pile]             ← 右上角事件牌堆（卡片运行时生成）
//			     └─ [EventTableWindow] ← 牌桌窗口（Panel / TitleBar / Viewport / Table / Footer）
//
//  ★ 2026-10-21：结构从“纯运行时 new”改成**一起进预制体**——
//    这样编辑模式在 Hierarchy 里看得见、能在 Inspector 里摆（当初的诉求）。
//    EventPileView / EventTableWindowView 两端都是幂等的（有就用、没有才建），
//    所以旧预制体（只有一层）照样能跑，不会重复生成。
//
//  ★ Canvas 用 Constant Pixel Size（和 InteriorUI 一致）：
//    这样字号就是真实像素，不会因为 Game 视图分辨率小而整体缩小（"字太小看不清"的元凶）。
// =============================================================================
using Snowrail.Core;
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
            canvas.sortingOrder = UISortingOrder.EventUI;   // 高于 [UILayer]、低于转场黑幕

            go.AddComponent<GraphicRaycaster>();    // 有它才收得到点击

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;   // ★ 和 InteriorUI 一致
            scaler.scaleFactor = 1f;

            var pile = go.AddComponent<EventPileView>();

            // ★ 把 [Pile] / [EventTableWindow] 及其子结构**真的建进预制体**。
            //   编辑模式下 AddComponent 不会跑 Awake，所以这里显式调一次（两端都是幂等的）。
            pile.EnsureStructure();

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
                      "（Canvas 110 / Constant Pixel Size / EventPileView + [Pile] + [EventTableWindow]）。" +
                      "用菜单 Tools/Snowrail/给当前场景加「事件 UI」把它挂进场景。");
            return prefab;
        }
    }
}
