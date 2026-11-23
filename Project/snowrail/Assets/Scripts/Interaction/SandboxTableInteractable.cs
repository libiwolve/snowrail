using Snowrail.Interaction;
using Snowrail.Player;
using UnityEngine;

namespace Snowrail.Facilities
{
    /// <summary>车厢内的沙盘桌：按 E 从车内视角切到沙盘视角。</summary>
    public sealed class SandboxTableInteractable : InteractableBase
    {
        private SandboxTrainBridge _bridge;

        protected override string DefaultMassage => "按 E 查看沙盘";

        public override string IsHasCondition()
        {
            var bridge = ResolveBridge();
            if (bridge == null) return "当前不是沙盘场景";
            if (!bridge.IsFirstPerson) return "已经在沙盘视角";
            return null;
        }

        protected override void OnInteract(GameObject interactor)
        {
            var bridge = ResolveBridge();
            if (bridge != null) bridge.SetFirstPerson(false);
        }

        private SandboxTrainBridge ResolveBridge()
        {
            if (_bridge != null) return _bridge;
            _bridge = FindObjectOfType<SandboxTrainBridge>();
            return _bridge;
        }
    }
}
