// =============================================================================
//  UiHoverFocus.cs —— HUD 按钮的悬停反馈（focus：以按钮中心放大贴图）
//  归属：UI（跨模块共用）。
//
//  ★ 2026-11-27 第三版：放弃"描边 / 白色蒙版"，改成**放大**。
//    原因：
//      · 描边：可交互节点自己的 Image 是透明点击区（sprite=null、alpha=0），描了个看不见的方块；
//      · 白色蒙版：展开态图标本身偏亮，叠白没对比；而且蒙版要缓存 sprite，
//        手牌按钮展开/收起换图时会亮错图标。
//      · 放大不依赖 sprite 内容、也不缓存任何图，天然没有上面两个问题。
//
//  做法：收集本节点下"有 sprite 的 Image"（跳过 Filled 的数值条），
//        悬停时把它们按各自中心放大到 _scale，移开缩回 1。
//
//  ★ 文件名 / 类名保持不变，是为了不破坏已挂在按钮上的组件引用（GUID 不变）。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class UiHoverFocus : MonoBehaviour
    {
        [Tooltip("悬停时放大到多少。1.08 ~ 1.15 比较自然。")]
        [SerializeField] private float _scale = 1.1f;

        [Tooltip("每秒靠近目标缩放的速度（越大越快）。")]
        [SerializeField] private float _speed = 10f;

        private HudInteractView _interact;
        private readonly List<Transform> _targets = new List<Transform>();
        private readonly List<Vector3> _baseScales = new List<Vector3>();
        private float _current = 1f;
        private bool _hovered;

        private void Awake()
        {
            _interact = GetComponent<HudInteractView>();
            CollectTargets();
        }

        /// <summary>
        /// 收集要放大的图：有 sprite 的 Image（跳过 Filled 的数值条，它一变形状就对不上）。
        /// 只认 Image，不碰文字（文字放大不好看，也没必要）。
        /// </summary>
        private void CollectTargets()
        {
            var images = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                var image = images[i];
                if (image == null || image.sprite == null) continue;
                if (image.type == Image.Type.Filled) continue;
                if (image.transform == transform) continue;      // 本节点是透明点击区，跳过

                _targets.Add(image.transform);
                _baseScales.Add(image.transform.localScale);
            }

            if (_targets.Count == 0)
                Debug.LogWarning($"[UI] '{name}' 下没找到可放大的图案（有 sprite 的子 Image），悬停不会有变化。");
        }

        private void OnEnable()
        {
            if (_interact == null) return;
            _interact.HoverEnter += OnHoverEnter;
            _interact.HoverExit += OnHoverExit;
        }

        private void OnDisable()
        {
            if (_interact != null)
            {
                _interact.HoverEnter -= OnHoverEnter;
                _interact.HoverExit -= OnHoverExit;
            }

            _hovered = false;
            _current = 1f;
            ApplyScale(1f);
        }

        private void OnHoverEnter(HudInteractView view)
        {
            _hovered = true;
        }

        private void OnHoverExit(HudInteractView view) => _hovered = false;

        private void Update()
        {
            float target = _hovered ? _scale : 1f;
            if (Mathf.Approximately(_current, target)) return;

            _current = Mathf.MoveTowards(_current, target, Mathf.Abs(_scale - 1f) * _speed * Time.unscaledDeltaTime);
            if (_current <= 0f) _current = 1f;
            ApplyScale(_current);
        }

        private void ApplyScale(float factor)
        {
            for (int i = 0; i < _targets.Count; i++)
            {
                var t = _targets[i];
                if (t == null) continue;
                t.localScale = _baseScales[i] * factor;
            }
        }
    }
}
