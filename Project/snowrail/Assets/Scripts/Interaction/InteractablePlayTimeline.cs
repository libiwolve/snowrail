using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Snowrail.Cinematics;
using Snowrail.Player;
using Snowrail.CameraSystem;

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
    [AddComponentMenu("Snowrail/互動/按 E 播 Timeline (InteractablePlayTimeline)")]
    public sealed class InteractablePlayTimeline : InteractableBase
    {
        [Tooltip("要播的 Timeline（把 .playable 拖進來）。")]
        public TimelineAsset timeline;

        [Tooltip("演出期間再按 E 不理。")]
        public bool blockWhilePlaying = true;

        [Tooltip("提示文字。")]
        public string prompt = "按 E";

        [Header("運鏡（可選：Timeline 有相機動畫時才要填）")]
        [Tooltip("演出期間相機要貼的空節點（例如 CabinShake/ShotCamera）。\n"
                 + "留空 = 不接管相機。Timeline 的相機軌要綁這個節點，不是綁真的 Camera。")]
        public Transform cameraAnchor;

        [Tooltip("演完把相機還給玩家。")]
        public bool restoreCameraOnFinish = true;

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

            BeginCameraOverride();

            bool ok = TimelinePlayer.Play(timeline);
            if (!ok) { EndCameraOverride(); return; }

            waiting = true;
            CancelInvoke(nameof(Finish));
            Invoke(nameof(Finish), (float)timeline.duration);
        }

        void Finish()
        {
            waiting = false;
            EndCameraOverride();
            if (!switchViewOnFinish) return;

            SandboxTrainBridge bridge = Object.FindObjectOfType<SandboxTrainBridge>();
            if (bridge != null) bridge.ApplyView(!switchToSandbox);
        }

        void BeginCameraOverride()
        {
            if (cameraAnchor == null) return;
            CameraModeSwitcher switcher = CameraModeSwitcher.EnsureInScene();
            if (switcher != null) switcher.BeginOverride(cameraAnchor);
        }

        void EndCameraOverride()
        {
            if (cameraAnchor == null || !restoreCameraOnFinish) return;
            CameraModeSwitcher switcher = CameraModeSwitcher.EnsureInScene();
            if (switcher != null && switcher.HasOverride) switcher.EndOverride();
        }

        void OnDisable()
        {
            waiting = false;
            CancelInvoke(nameof(Finish));
            EndCameraOverride();
        }
    }
}
