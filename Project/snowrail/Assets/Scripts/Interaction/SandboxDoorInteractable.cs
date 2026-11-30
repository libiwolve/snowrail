using Snowrail.Map.Regions;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 车门专用 Timeline 交互：先检查本次能否下车，通过后才走通用的 Play()。
    /// 继承 InteractableTimeline，复用相机接管、锁玩家、恢复和 finished。
    /// </summary>
    public sealed class SandboxDoorInteractable : InteractableTimeline
    {
        private SandboxSceneEntry _entry;
        private UiPromptWindowView _promptWindow;
        public event System.Action Interacted;

        public void Bind(SandboxSceneEntry entry)
        {
            _entry = entry;
        }

        protected override string DefaultMassage =>
            _entry != null ? "按 E 下车" : base.DefaultMassage;

        protected override void OnInteract(GameObject interactor)
        {
            if (IsPlaying) return;
            if (_entry == null)
            {
                // 同一列车 prefab 也用于 intro-cabin：没有沙盘入口时保持原 Timeline 行为。
                if (FindObjectOfType<SandboxSceneEntry>() == null)
                {
                    base.OnInteract(interactor);
                    return;
                }

                ShowPrompt("车门没有绑定沙盘入口。");
                return;
            }

            if (!_entry.TryBeginDisembark(out string reason))
            {
                ShowPrompt(reason);
                return;
            }

            base.OnInteract(interactor);

            // Play() 没有返回值；没真正开播就回滚，避免 prepared 卡住。
            if (!IsPlaying)
            {
                _entry.CancelDisembark();
                ShowPrompt("下车动画没有开始。");
                return;
            }
            Interacted?.Invoke();
        }

        void ShowPrompt(string message)
        {
            if (_entry != null)
            {
                _entry.ShowDisembarkPrompt(message);
                return;
            }

            if (_promptWindow == null) _promptWindow = FindObjectOfType<UiPromptWindowView>(true);
            if (_promptWindow != null) _promptWindow.Show("无法下车", message);
            else Debug.LogWarning("[下车] " + message, this);
        }
    }
}
