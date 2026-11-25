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
            if (InteractWindowHost.TryOpen(facilityId, interactor))
                LockPlayer(interactor);
        }

        void OnWindowClosed() { UnlockPlayer(); }
    }
}
