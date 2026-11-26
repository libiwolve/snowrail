using UnityEngine;
using Snowrail.Dialogue;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 互動 → 說一句話。刻意寫到最小：
    ///   `DialogueUI.Say(speaker, lines)` 一行，其他都交給對話框。
    ///
    /// 鎖玩家：**開對話時鎖、對話框關掉時自動解鎖**
    /// （解鎖訊號來自 `DialogueUI.Hidden`，不是倒數 —— 因為對話長度不固定）。
    ///
    /// 用法：物件加 Collider、Tag = Interactable，掛這個腳本，填 `Lines`。
    /// </summary>
    public sealed class InteractableSay : InteractableBase
    {
        [Tooltip("台詞（一句一行，按鍵推進）。")]
        public string[] lines = { "這朵花很漂亮。" };

        [Tooltip("說話的人（可留空）。")]
        public string speakerName = "";

        [Tooltip("提示文字。")]
        public string prompt = "按 E 查看";

        [Tooltip("講過一次後換成這個提示（留空＝不變）。")]
        public string promptAfter = "";

        bool said;

        protected override string DefaultMassage
        {
            get { return said && !string.IsNullOrEmpty(promptAfter) ? promptAfter : prompt; }
        }

        void Awake()
        {
            // 鎖不鎖由「對話框真的開了」決定，不要讓基底在 OnInteract 前先鎖
            lockWhenInteract = false;
            unlockByTimer = false;
        }

        void OnEnable() { DialogueUI.Hidden += OnDialogueHidden; }
        void OnDisable() { DialogueUI.Hidden -= OnDialogueHidden; UnlockPlayer(); }

        protected override void OnInteract(GameObject interactor)
        {
            if (lines == null || lines.Length == 0) return;

            said = true;
            DialogueUI.Say(speakerName, lines);

            // 有開起來才鎖（Say 在沒有台詞／面板異常時可能不會真的開）
            if (DialogueUI.Ensure().IsShowing) LockPlayer(interactor);
        }

        /// <summary>對話框關掉 → 解鎖。</summary>
        void OnDialogueHidden() { UnlockPlayer(); }
    }
}
