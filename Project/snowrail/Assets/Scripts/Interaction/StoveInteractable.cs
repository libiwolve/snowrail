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
            // ★ 一定要「先鎖再開窗」：
            //   開窗時 InteractWindowHost 自己會把射線關掉，若晚一步鎖，
            //   我們記到的「射線原本是開的」就會變成 false，關窗時反而把射線鎖死。
            LockPlayer(interactor);

            if (!InteractWindowHost.TryOpen(facilityId, interactor))
            {
                UnlockPlayer();   // 開窗失敗就立刻還原，不要鎖著玩家
            }
        }

        /// <summary>窗口關掉（關閉鈕／Esc／程式關）→ 解鎖。</summary>
        void OnWindowClosed() { UnlockPlayer(); }
    }
}
