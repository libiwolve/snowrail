using UnityEngine;

namespace Snowrail.UI
{
    /// <summary>
    /// 手牌拖拽层的通用挂点。放在 UiRoot 的 DragLayer 节点上，
    /// HandCardHud 会从父级找到它，不再依赖 InteriorUI 根节点的私有引用。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CardDragLayer : MonoBehaviour
    {
        [SerializeField] private RectTransform _layer;

        public RectTransform Layer
        {
            get
            {
                if (_layer != null) return _layer;
                _layer = GetComponent<RectTransform>();
                return _layer;
            }
        }
    }
}
