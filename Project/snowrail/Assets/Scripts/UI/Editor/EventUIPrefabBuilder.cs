// =============================================================================
//  EventUIPrefabBuilder.cs —— 生成事件 UI 预制体（Editor only）
//  归属：UI/Editor（和 InteriorHudBuilder / EventCardPopupBuilder 一个套路）。
//
//  ★ 生成什么：Assets/Prefabs/UI/EventUI.prefab
//      根节点「EventUI」= Canvas(ScreenSpaceOverlay, sortingOrder 110)
//			     + GraphicRaycaster + CanvasScaler（实际 prefab：ScaleWithScreenSize 1920×1080）
//			     + EventPileView
//			     ├─ [Pile]             ← 右上角事件牌堆（卡片运行时生成）
//			     └─ [EventTableWindow] ← 牌桌窗口（Panel / TitleBar / Viewport / Table / Footer）
//
//  ★ 2026-10-21：结构从“纯运行时 new”改成**一起进预制体**——
//    这样编辑模式在 Hierarchy 里看得见、能在 Inspector 里摆（当初的诉求）。
//    EventPileView / EventTableWindowView 两端都是幂等的（有就用、没有才建），
//    所以旧预制体（只有一层）照样能跑，不会重复生成。
//
//  ★ 实际 EventUI.prefab 使用 ScaleWithScreenSize(1920×1080, match 0.5)（和 InteriorUI 一致）；
//    下面的 builder 仍写 ConstantPixelSize，尚未同步，不能按 builder 当前代码判断 prefab 的实际缩放。
//
//  ★ 怎么用：生成后**直接把 EventUI.prefab 拖进需要的场景**（场景里只多一个 PrefabInstance，
//    是引用不是复制，预制体改了会自动跟）。
//    —— 2026-10-22 删掉了原来的 `EventUIHost` + “给当前场景加事件 UI”菜单：
//    那条路要求场景里放个空节点运行时光加载，反而让编辑模式**看不见**内容。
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
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;   // TODO: prefab 实际是 ScaleWithScreenSize，builder 尚未同步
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
                      "需要事件 UI 的场景，把这个预制体直接拖进去就行。");
            return prefab;
        }
    }
}
