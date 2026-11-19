// =============================================================================
//  EventUiScalerTool.cs —— 把 EventUI.prefab 的 CanvasScaler 改成 ScaleWithScreenSize
//  归属：UI/Editor（临时工具，改动落在 Events 组的资源上，用完可删）
//
//  ⚠️ 这是一次**跨组改动**：EventUI.prefab 属 Events 组（另有 V-02 沙盘事件联调线程在改它）。
//     这里只碰 CanvasScaler 的 5 个字段，不动任何节点/脚本/尺寸，便于冲突时合并。
//     用户 2026-11-17 明确要求：让事件卡和手牌区用同一套缩放口径。
//
//  用法：菜单 Tools/Snowrail/UI/把 EventUI 改成 ScaleWithScreenSize
//  前置：别在 EventUI 的 Prefab Mode 里跑（会被拒绝），否则会覆盖未保存的手工改动。
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    public static class EventUiScalerTool
    {
        public const string PrefabPath = "Assets/Prefabs/UI/EventUI.prefab";

        /// <summary>与 InteriorUI 完全一致的口径。</summary>
        public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
        public const float MatchWidthOrHeight = 0.5f;
        public const float ReferencePixelsPerUnit = 100f;

        /// <summary>
        /// 事件卡尺寸，**必须与 HandCardHud.CardWidth / CardHeight 一致**
        /// （`Assets/Scripts/UI/InteriorUI/HandCard/HandCardHud.cs`，目前 224 × 300）。
        /// 两个 Canvas 现在都是 ScaleWithScreenSize 1920×1080 ⇒ 同样的 UI 单位就是同样的屏幕尺寸。
        /// </summary>
        public static readonly Vector2 HandCardSize = new Vector2(224f, 300f);

        [MenuItem("Tools/Snowrail/UI/把 EventUI 改成 ScaleWithScreenSize")]
        public static void Run()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == PrefabPath)
            {
                Debug.LogError("[EventUI] 请先关掉 EventUI 的 Prefab Mode，避免覆盖你未保存的改动。");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
            {
                Debug.LogError("[EventUI] 读不到预制体：" + PrefabPath);
                return;
            }

            try
            {
                var scaler = root.GetComponent<CanvasScaler>();
                if (scaler == null)
                {
                    Debug.LogError("[EventUI] 根节点上没有 CanvasScaler。");
                    return;
                }

                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = ReferenceResolution;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = MatchWidthOrHeight;
                scaler.referencePixelsPerUnit = ReferencePixelsPerUnit;

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[EventUI] CanvasScaler 已改为 ScaleWithScreenSize {ReferenceResolution.x:0}×{ReferenceResolution.y:0}、" +
                      $"match {MatchWidthOrHeight}、RefPPU {ReferencePixelsPerUnit:0}（与 InteriorUI 一致）。" +
                      "注意：EventUI 属 Events 组，这个改动要通知对应线程，避免和 V-02 联调冲突。");
        }

        /// <summary>
        /// 把右上角事件卡的显示尺寸对齐到手牌（224 × 300）。
        /// 只改 EventPileView.CardSize 一个字段：卡面是 3D 模型渲染到 RT 再贴到 RawImage 上，
        /// 改这个值等于整张卡等比缩放，不会出现卡内文字溢出（文字会同比变小，嫌小要去调卡面字号）。
        /// </summary>
        [MenuItem("Tools/Snowrail/UI/把 EventUI 事件卡对齐到手牌尺寸（224×300）")]
        public static void AlignEventCardToHand()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == PrefabPath)
            {
                Debug.LogError("[EventUI] 请先关掉 EventUI 的 Prefab Mode，避免覆盖你未保存的改动。");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
            {
                Debug.LogError("[EventUI] 读不到预制体：" + PrefabPath);
                return;
            }

            int changed = 0;
            try
            {
                var scaler = root.GetComponent<CanvasScaler>();
                if (scaler != null && scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
                {
                    Debug.LogWarning("[EventUI] 这个预制体还不是 ScaleWithScreenSize，" +
                                     "先跑「把 EventUI 改成 ScaleWithScreenSize」，否则两个单位对不上、改了也对不齐。");
                }

                var piles = root.GetComponentsInChildren<Snowrail.UI.EventPileView>(true);
                if (piles.Length == 0)
                {
                    Debug.LogWarning("[EventUI] 没找到 EventPileView，CardSize 没得改。");
                }

                foreach (var pile in piles)
                {
                    var so = new SerializedObject(pile);
                    var size = so.FindProperty("CardSize");
                    if (size == null)
                    {
                        Debug.LogWarning("[EventUI] EventPileView 上没有 CardSize 字段。");
                        continue;
                    }
                    size.vector2Value = HandCardSize;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed++;
                }

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[EventUI] 事件卡尺寸已改为 {HandCardSize.x:0}×{HandCardSize.y:0}（{changed} 个 EventPileView），" +
                      "与手牌一致。EventUI 属 Events 组，记得通知对应线程。");
        }
    }
}
