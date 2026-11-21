using UnityEngine;
using Snowrail.Interaction;
using Snowrail.UI;

namespace Snowrail.Facilities
{
    /// <summary>火炉入口：只负责打开火炉窗口。</summary>
    public sealed class StoveInteractable : InteractableBase
    {
        [SerializeField] private string facilityId = "train.stove";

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
