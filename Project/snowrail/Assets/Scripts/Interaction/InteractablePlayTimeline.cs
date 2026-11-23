using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Snowrail.Cinematics;
using Snowrail.Player;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 最簡單的「按 E → 播一段動畫」。
    ///
    /// 用法：
    ///   ① 物件加 Collider、Tag = Interactable
    ///   ② 這個腳本只有一個欄位：`Timeline` —— 把 `.playable` 拖進來
    ///   ③ 完成
    ///
    /// 需要「演完自動切車內／沙盤」時，才勾下面的 `Switch View On Finish`。
    /// 播放細節（綁定、鎖玩家）都交給 <see cref="TimelinePlayer"/>。
    /// </summary>
    [AddComponentMenu("Snowrail/互動/按 E 播 Timeline")]
    public sealed class InteractablePlayTimeline : InteractableBase
    {
        [Tooltip("要播的 Timeline（把 .playable 拖進來）。")]
        public TimelineAsset timeline;

        [Tooltip("演出期間再按 E 不理。")]
        public bool blockWhilePlaying = true;

        [Tooltip("提示文字。")]
        public string prompt = "按 E";

        [Header("演完切換視角（可選）")]
        [Tooltip("勾 = 播完自動切車內／沙盤。")]
        public bool switchViewOnFinish;

        [Tooltip("勾 = 切到沙盤（車外）；不勾 = 切回車內。")]
        public bool switchToSandbox;

        bool waiting;

        protected override string DefaultMassage { get { return prompt; } }

        public override string IsHasCondition()
        {
            if (timeline == null) return "沒有指定 Timeline";
            if (waiting && blockWhilePlaying) return "演出中";
            return null;
        }

        protected override void OnInteract(GameObject interactor)
        {
            if (timeline == null) return;

            bool ok = TimelinePlayer.Play(timeline);
            if (!ok) return;

            waiting = true;
            CancelInvoke(nameof(Finish));
            Invoke(nameof(Finish), (float)timeline.duration);
        }

        void Finish()
        {
            waiting = false;
            if (!switchViewOnFinish) return;

            SandboxTrainBridge bridge = Object.FindObjectOfType<SandboxTrainBridge>();
            if (bridge != null) bridge.ApplyView(!switchToSandbox);
        }

        void OnDisable()
        {
            waiting = false;
            CancelInvoke(nameof(Finish));
        }
    }
}
