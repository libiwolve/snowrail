// =============================================================================
// HandScrollZone.cs —— 手牌堆叠区的 hover 感应区（左 / 右各一个）
//
// 只做一件事：指针进出时告诉 HUD "开始 / 停止朝某个方向卷动"。
// ★ 不碰卡牌、不碰窗口状态：卷动由 HandLayoutController 负责。
// ★ 感应区必须放在显示区外侧、不与卡牌重叠（设计 §7.1），否则会抢卡牌的事件。
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class HandScrollZone : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("卷动方向：-1 = 往左（露出前面的牌），+1 = 往右。")]
        [SerializeField] private int _direction = -1;

        /// <summary>(zone, hovered)。HUD 订阅后设置卷动方向。</summary>
        public event Action<HandScrollZone, bool> HoverChanged;

        public int Direction { get { return _direction; } }
        public bool Hovered { get; private set; }

        private void Awake()
        {
            // 只负责接射线：Image 全透明，看得见的是露出来的牌
            var image = GetComponent<Image>();
            if (image == null) image = gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;
        }

        /// <summary>代码里现场建感应区时用；场景里摆好的直接改 Inspector。</summary>
        public void Configure(int direction)
        {
            _direction = Mathf.Clamp(direction, -1, 1);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Hovered) return;
            Hovered = true;
            HoverChanged?.Invoke(this, true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!Hovered) return;
            Hovered = false;
            HoverChanged?.Invoke(this, false);
        }

        private void OnDisable()
        {
            // 面板收起时不要把"正在卷动"留在控制器里
            if (!Hovered) return;
            Hovered = false;
            HoverChanged?.Invoke(this, false);
        }
    }
}
