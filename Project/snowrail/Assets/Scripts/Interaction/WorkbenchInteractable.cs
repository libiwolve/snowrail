using UnityEngine;
using Snowrail.Interaction;
using Snowrail.UI;

namespace Snowrail.Facilities
{
    /// <summary>工作台入口：只负责打开工作台窗口。</summary>
    public sealed class WorkbenchInteractable : InteractableBase
    {
        [SerializeField] private string facilityId = "train.workbench";

        public override string IsHasCondition()
        {
            return InteractWindowHost.Current == null ? "当前场景没有交互窗口" : null;
        }

        protected override void OnInteract(GameObject interactor)
        {
            InteractWindowHost.TryOpen(facilityId, interactor);
        }
    }
}
