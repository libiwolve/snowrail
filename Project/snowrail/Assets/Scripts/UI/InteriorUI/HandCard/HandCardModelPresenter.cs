// =============================================================================
// HandCardModelPresenter.cs —— 手牌 3D 卡的运行时表现层
//
// 职责：建一块手牌专属的渲染层（正交相机 → RT → 透明 RawImage）、
//       给每张透明代理配一个 3D 卡实例、每帧把代理位置写给模型。
// 不碰布局、不碰手牌数据、不碰拖拽；这些由 HandCardHud / HandCardLayoutView 负责。
//
// ★ 纯 C# 类（不是 MonoBehaviour）：Stage 与 HUD 同生共死，由 HUD 显式 Dispose。
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Cards;

namespace Snowrail.UI
{
    /// <summary>手牌 3D 卡的创建 / 摆放 / 销毁。</summary>
    public sealed class HandCardModelPresenter
    {
        private CardStageRenderer _stage;
        private readonly Dictionary<HandCardView, Transform> _models = new Dictionary<HandCardView, Transform>();
        private static GameObject _placeholderPrefab;

        /// <summary>诊断用：当前手牌的渲染层。</summary>
        public CardStageRenderer Stage { get { return _stage; } }

        /// <summary>当前跟踪的模型数量（诊断用）。</summary>
        public int ModelCount { get { return _models.Count; } }

        /// <summary>建渲染层（只在第一次调用时真正创建）。</summary>
        public void EnsureStage(RectTransform surfaceParent)
        {
            if (_stage != null) return;
            _stage = CardStageRenderer.Create("[CardStage-Hand]", surfaceParent, fullscreen: true);
        }

        /// <summary>给代理配一个 3D 卡；没配模型就用占位卡（不能什么都不画，等于牌消失）。</summary>
        public void Spawn(HandCardView view)
        {
            if (_stage == null || view == null || view.Card == null || view.Card.Data == null) return;

            var prefab = view.Card.Data.ModelPrefab != null ? view.Card.Data.ModelPrefab : Placeholder;
            if (prefab == null)
            {
                Debug.LogWarning($"[Cards] 卡「{view.Card.Id}」没有 ModelPrefab，也没有占位卡资源" +
                                 "（Assets/Resources/Cards/Card_Placeholder.prefab）。这张牌会看不见。");
                return;
            }

            var model = UnityEngine.Object.Instantiate(prefab, _stage.StageRoot, false);
            model.name = "Model_" + view.Card.Id;
            _stage.Track(model.transform);      // Track 会量基准高度 + 设 CardLayer
            _models[view] = model.transform;
        }

        /// <summary>代理被销毁时，连带销毁它的 3D 卡。</summary>
        public void Forget(HandCardView view)
        {
            if (view == null) return;
            if (!_models.TryGetValue(view, out var model)) return;

            _models.Remove(view);
            if (_stage != null) _stage.Untrack(model);
            if (model != null) UnityEngine.Object.Destroy(model.gameObject);
        }

        /// <summary>整批清掉（手牌清空 / HUD 销毁时）。</summary>
        public void Clear()
        {
            foreach (var pair in _models)
            {
                if (_stage != null && pair.Value != null) _stage.Untrack(pair.Value);
                if (pair.Value != null) UnityEngine.Object.Destroy(pair.Value.gameObject);
            }
            _models.Clear();
        }

        /// <summary>每帧把代理的位置/尺寸写给 3D 卡。</summary>
        public void PlaceAll(Func<HandCardView, int> orderOf)
        {
            if (_stage == null || _models.Count == 0 || orderOf == null) return;

            foreach (var pair in _models)
            {
                var view = pair.Key;
                if (view == null || pair.Value == null) continue;
                _stage.Place(pair.Value, view.Rect, orderOf(view));
            }
        }

        /// <summary>拖拽时把整块 RT 抬到所有 UI 之上。</summary>
        public void SetElevated(bool elevated)
        {
            if (_stage != null) _stage.SetElevated(elevated);
        }

        /// <summary>与 HUD 同生共死：销毁模型和渲染层。</summary>
        public void Dispose()
        {
            Clear();
            if (_stage != null)
            {
                UnityEngine.Object.Destroy(_stage.gameObject);
                _stage = null;
            }
        }

        /// <summary>占位卡放在 Resources 下才能被运行时加载。跑一次「① 生成 Prefab」就会生成。</summary>
        private static GameObject Placeholder
        {
            get
            {
                if (_placeholderPrefab == null)
                    _placeholderPrefab = Resources.Load<GameObject>("Cards/Card_Placeholder");
                return _placeholderPrefab;
            }
        }
    }
}
