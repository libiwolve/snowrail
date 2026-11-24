using UnityEngine;
using Snowrail.Dialogue;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 互動 → 說一句話。刻意寫到最小：
    ///   `DialogueUI.Say(speaker, lines)` 一行，其他都交給對話框。
    ///
    /// 用法：物件加 Collider、Tag = Interactable，掛這個腳本，填 `Lines`。
    /// </summary>
    [AddComponentMenu("Snowrail/互動/互動說一句話 (InteractableSay)")]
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

        protected override void OnInteract(GameObject interactor)
        {
            if (lines == null || lines.Length == 0) return;

            said = true;
            DialogueUI.Say(speakerName, lines);
        }
    }
}
