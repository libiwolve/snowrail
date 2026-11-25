using UnityEngine;
using Snowrail.Interaction;
using Snowrail.UI;

namespace Snowrail.Facilities
{
    /// <summary>火炉入口：只负责打开火炉窗口。</summary>
    public sealed class StoveInteractable : InteractableBase
    {
        [SerializeField] private string facilityId = "train.stove";

        void Awake()
        {
            // 這一類是「開界面」的互動：鎖不鎖由開窗成功決定，不要讓基底在 OnInteract 前就鎖。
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
            // 先開窗；只有真的開成功才鎖玩家（開失敗就不會鎖死）
            if (InteractWindowHost.TryOpen(facilityId, interactor))
                LockPlayer(interactor);
        }

        /// <summary>窗口關掉（關閉鈕／Esc／程式關）→ 解鎖。</summary>
        void OnWindowClosed() { UnlockPlayer(); }
    }
}
