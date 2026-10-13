using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Snowrail.Cards
{
    public enum HandCardDropAction
    {
        Play,
        Discard,
        Equip,

        /// <summary>
        /// 交给订阅者自己处理，HUD 不认。
        /// ★ 用途：事件链看板把「拖进看板 = 回应这条事件」这件事接在自己的投放区上。
        ///   看板订阅 DropRequested 后按自己的逻辑办，<see cref="HandCardHud.HandleDrop"/>
        ///   的 switch 里没有这个分支 —— 所以走这条路的投放区**不该**连到 HUD 的 _dropZones。
        /// </summary>
        Custom
    }

    /// <summary>
    /// 手牌拖拽目标：只发布投放事件，不直接依赖 HUD。
    /// ★ 2026-09-29：投放区改成**在场景里摆好**，所以颜色字段也序列化了 ——
    ///   以前只在 Configure() 里赋值，现在没人调 Configure 的话，两个颜色是透明的，一 hover 就像“投放区消失了”。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HandCardDropZone : MonoBehaviour, IDropHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        public event Action<HandCardView, HandCardDropAction, PointerEventData> DropRequested;

        [Tooltip("投放后做什么：Play = 打出 / Discard = 弃掉 / Equip = 装备进背包。")]
        [SerializeField] private HandCardDropAction _action;
        [Tooltip("常态底色。")]
        [SerializeField] private Color _normalColor = new Color(0.12f, 0.34f, 0.55f, 0.95f);
        [Tooltip("拖拽悬停时的底色。")]
        [SerializeField] private Color _hoverColor = new Color(0.22f, 0.56f, 0.84f, 1f);

        private Image _image;

        public HandCardDropAction Action => _action;

        private void Awake()
        {
            // 场景里摆好的投放区：开局就把 Inspector 配的颜色刷到 Image 上
            EnsureImage();
            _image.color = _normalColor;
        }

        /// <summary>代码里现场造投放区时用；场景里摆好的直接改 Inspector 即可。</summary>
        public void Configure(HandCardDropAction action, Color normalColor, Color hoverColor)
        {
            _action = action;
            _normalColor = normalColor;
            _hoverColor = hoverColor;
            EnsureImage();
            _image.color = _normalColor;
        }

        public void OnDrop(PointerEventData eventData)
        {
            var card = eventData != null && eventData.pointerDrag != null
                ? eventData.pointerDrag.GetComponent<HandCardView>()
                : null;
            if (card == null) return;
            DropRequested?.Invoke(card, _action, eventData);
            SetHovered(false);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData != null && eventData.pointerDrag != null) SetHovered(true);
        }

        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        public void SetHovered(bool hovered)
        {
            EnsureImage();
            _image.color = hovered ? _hoverColor : _normalColor;
        }

        private void EnsureImage()
        {
            if (_image != null) return;
            _image = GetComponent<Image>();
            if (_image == null) _image = gameObject.AddComponent<Image>();
            _image.raycastTarget = true;
        }
    }
}
