using UnityEngine;
using Snowrail.Interaction;
using Snowrail.UI;

namespace Snowrail.Facilities
{
    /// <summary>仓库入口：只负责打开仓库窗口。</summary>
    public sealed class WarehouseInteractable : InteractableBase
    {
        [SerializeField] private string facilityId = "train.warehouse";

        void Awake()
        {
            lockWhenInteract = false;
            unlockByTimer = false;
        }

        void OnEnable() { InteractWindowHost.Closed += OnWindowClosed; }
        void OnDisable() { InteractWindowHost.Closed -= OnWindowClosed; UnlockPlayer(); }

        public override string IsHasCondition()
        {
            return InteractWindowHost.Current == null ? "当前场景没有交互窗口" : null;
        }

        protected override void OnInteract(GameObject interactor)
        {
            // ★ 先鎖再開窗（開窗時 host 會關射線，晚鎖會記錯原本狀態）
            LockPlayer(interactor);

            if (!InteractWindowHost.TryOpen(facilityId, interactor))
                UnlockPlayer();
        }

        void OnWindowClosed() { UnlockPlayer(); }
    }
}
