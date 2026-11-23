using System.Collections;
using UnityEngine;
using UnityEngine.Playables;
using Snowrail.Player;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 最簡版的「按 E 播一段 Timeline」。
    ///
    /// 用法（三步）：
    ///   ① 物件加 Collider、Tag = Interactable
    ///   ② 同一個物件（或子物件）上要有一個 <see cref="PlayableDirector"/>，裡面已經指好 Timeline
    ///   ③ 掛這個腳本就好，**不用拖任何欄位**
    ///
    /// 想「演完自動切到沙盤／切回車內」就把 <see cref="switchViewOnFinish"/> 勾起來，
    /// 再選 <see cref="switchToSandbox"/>。
    ///
    /// 為什麼還是需要 PlayableDirector：
    ///   Timeline 資產（`.playable`）只是一份「樂譜」，Unity 沒有「樂譜自己會演奏」的機制，
    ///   一定要有一個播放器元件（PlayableDirector）在場景裡把它播出來、
    ///   而且**軌道要綁到物件**這件事是存在那個 director 上的（存在 `.playable` 裡的不是綁定）。
    ///   你 FYP 那支 `InteractToPlayStory` 之所以看起來只要給一個 `TimelineAsset`，
    ///   是因為 `StoryLineManager` 內部幫你保管了 director 與綁定。
    /// </summary>
    [AddComponentMenu("Snowrail/互動/按 E 播 Timeline（最簡版）")]
    public sealed class InteractablePlayTimeline : InteractableBase
    {
        [Header("播放")]
        [Tooltip("留空 = 自動抓自己（含子物件）身上的 PlayableDirector。")]
        public PlayableDirector director;

        [Tooltip("演出期間再按 E 不理。")]
        public bool blockWhilePlaying = true;

        [Header("提示")]
        public string prompt = "按 E";

        [Header("演完切換視角（可選）")]
        [Tooltip("勾 = 演出播完自動切車內／沙盤。")]
        public bool switchViewOnFinish;

        [Tooltip("勾 = 切到沙盤（車外）；不勾 = 切回車內第一人稱。")]
        public bool switchToSandbox;

        [Tooltip("演出長度之外再多等幾秒才切視角（通常 0）。")]
        public float extraDelay;

        bool playing;

        protected override string DefaultMassage { get { return prompt; } }

        public override string IsHasCondition()
        {
            if (Resolve() == null) return "這個物件沒有 PlayableDirector";
            if (playing && blockWhilePlaying) return "演出中";
            return null;
        }

        PlayableDirector Resolve()
        {
            if (director != null) return director;
            director = GetComponent<PlayableDirector>();
            if (director == null) director = GetComponentInChildren<PlayableDirector>(true);
            return director;
        }

        protected override void OnInteract(GameObject interactor)
        {
            PlayableDirector d = Resolve();
            if (d == null || d.playableAsset == null) return;

            // ★ 一律 Restart（Stop → time=0 → Evaluate → Play）
            //   直接 Play() 是「續播」：播過一次後時間停在片尾，再按會從片尾播 → 看起來完全沒動。
            d.Stop();
            d.time = 0;
            d.Evaluate();
            d.Play();

            StopAllCoroutines();
            StartCoroutine(WaitAndSwitch((float)d.playableAsset.duration));
        }

        IEnumerator WaitAndSwitch(float duration)
        {
            playing = true;
            float wait = Mathf.Max(0f, duration + extraDelay);
            yield return new WaitForSeconds(wait);
            playing = false;

            if (!switchViewOnFinish) yield break;

            SandboxTrainBridge bridge = Object.FindObjectOfType<SandboxTrainBridge>();
            if (bridge == null)
            {
                Debug.LogWarning("[互動] 找不到 SandboxTrainBridge，無法切換視角。");
                yield break;
            }
            bridge.ApplyView(!switchToSandbox);
        }

        void OnDisable()
        {
            playing = false;
            StopAllCoroutines();
        }
    }
}
