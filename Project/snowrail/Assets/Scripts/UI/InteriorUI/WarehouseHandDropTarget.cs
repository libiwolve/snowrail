using UnityEngine;
using UnityEngine.EventSystems;

namespace Snowrail.UI
{
    /// <summary>手牌区上的仓库回拖落点；只接 WarehouseCardView。</summary>
    [DisallowMultipleComponent]
    public sealed class WarehouseHandDropTarget : MonoBehaviour, IDropHandler
    {
        private WarehouseWindowView _warehouse;
        private StoveWindowView _stove;

        public void Bind(WarehouseWindowView warehouse)
        {
            _warehouse = warehouse;
        }

        public void BindStove(StoveWindowView stove)
        {
            _stove = stove;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerDrag == null) return;
            var warehouseCard = eventData.pointerDrag.GetComponent<WarehouseCardView>();
            if (warehouseCard != null)
            {
                Accept(warehouseCard);
                return;
            }
            var stoveCard = eventData.pointerDrag.GetComponent<StoveFuelCardView>();
            if (stoveCard != null) AcceptStove(stoveCard);
        }

        public void Accept(WarehouseCardView card)
        {
            if (_warehouse != null && card != null) _warehouse.TryTakeFromWarehouse(card);
        }

        public void AcceptStove(StoveFuelCardView card)
        {
            if (_stove != null && card != null) _stove.TryTakeFuelCard(card);
        }
    }
}
