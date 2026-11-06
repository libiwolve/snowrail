// =============================================================================
//  CardStageSmokeTest.cs —— 渲染层自检（Editor only，Play 模式下用）
//  归属：Cards/Editor
//  设计文档：Assets/Scripts/UI/Plan/2026-11-06-手牌3D化设计.md（阶段 3 的验收）
//
//  ★ 干什么
//    不碰手牌代码，只在屏幕右下角摆一个 150×210 的透明代理 + 一张真 3D 卡，
//    用来确认四件事：
//      1. 卡是彩色的（说明 URP 材质重建成功，不是粉紫）
//      2. 正面朝你（说明 Euler(-90,0,180) 对了）
//      3. 卡片清晰（说明 RT 分辨率与 1 像素 = 0.001 单位的换算对）
//      4. 位置跟代理对齐（说明 TransformPoint → ScreenToStage 这条路对）
//
//  ★ 怎么用
//    Play → 菜单「Tools/Snowrail/卡牌 3D：③ 渲染层自检」。再点一次会清掉。
// =============================================================================
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Cards.EditorTools
{
    public static class CardStageSmokeTest
    {
        private const string PrefabFolder = "Assets/Prefabs/Cards";

        private static CardStageRenderer _stage;
        private static Transform _card;
        private static RectTransform _proxy;
        private static GameObject _holder;

        [MenuItem("Tools/Snowrail/卡牌 3D：③ 渲染层自检（右下角一张 3D 卡）", false, 62)]
        public static void Toggle()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[CardStage] 先进入 Play 模式再点这个菜单。");
                return;
            }

            if (_stage != null)
            {
                Cleanup();
                return;
            }

            var canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("[CardStage] 场景里没有 Canvas。");
                return;
            }

            var canvasRect = canvas.transform as RectTransform;
            if (canvasRect == null)
            {
                Debug.LogError("[CardStage] 这个 Canvas 不是 Screen Space-Overlay（根节点没有 RectTransform）。");
                return;
            }

            var prefab = AnyCardPrefab();
            if (prefab == null)
            {
                Debug.LogError($"[CardStage] {PrefabFolder} 里没有 Card_*.prefab。先跑「① 生成 8 张原型的 Prefab」。");
                return;
            }

            // 代理：右下角 150×210 的透明矩形（正式用法里这个代理是 HandCardView 所在的节点）
            _holder = new GameObject("SmokeProxy", typeof(RectTransform));
            _proxy = (RectTransform)_holder.transform;
            _proxy.SetParent(canvasRect, false);
            _proxy.anchorMin = _proxy.anchorMax = new Vector2(1f, 0f);
            _proxy.pivot = new Vector2(1f, 0f);
            _proxy.anchoredPosition = new Vector2(-40f, 40f);
            _proxy.sizeDelta = new Vector2(150f, 210f);

            // 渲染层：全屏 RT（和手牌正式用法一致）
            _stage = CardStageRenderer.Create("[CardStage-SmokeTest]", canvasRect, fullscreen: true);

            // 一张 3D 卡
            var instance = Object.Instantiate(prefab, _stage.StageRoot, false);
            instance.name = "SmokeCard";
            _card = instance.transform;
            _stage.Track(_card);   // Track 会顺带把整个子树改成 CardLayer

            EditorApplication.update += Tick;
            Debug.Log($"[CardStage] 自检开始：{prefab.name} 挂在右下角。再点一次菜单可清除。");
        }

        private static void Tick()
        {
            if (!Application.isPlaying)
            {
                Cleanup();
                return;
            }
            if (_stage == null || _card == null || _proxy == null) return;

            _stage.Place(_card, _proxy, 0);
            _stage.SetDirty();
        }

        private static void Cleanup()
        {
            EditorApplication.update -= Tick;

            if (_stage != null) Object.Destroy(_stage.gameObject);
            if (_holder != null) Object.Destroy(_holder);

            _stage = null;
            _card = null;
            _proxy = null;
            _holder = null;
        }

        private static GameObject AnyCardPrefab()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) return null;

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var fileName = Path.GetFileNameWithoutExtension(path);
                if (fileName.StartsWith("Card_") && fileName != "Card_Placeholder")
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }
    }
}
