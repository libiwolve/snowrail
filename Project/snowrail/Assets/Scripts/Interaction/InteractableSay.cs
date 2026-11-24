using UnityEngine;
using Snowrail.Dialogue;
using Snowrail.Player;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 互動 → 主角說幾句話（對話框）。
    /// 例：看到花盆按 E → 「這朵花很漂亮。」
    ///
    /// 用法：
    ///   ① 物件加 Collider、Tag = Interactable
    ///   ② 掛這個腳本，`Lines` 填台詞（可以多句，一句一句按鍵推進）
    ///   ③ 完成（對話框會自動建立簡易版；你自己做面板時掛 `DialogueUI` 就會優先用你的）
    /// </summary>
    [AddComponentMenu("Snowrail/互動/互動說幾句話")]
    public sealed class InteractableSay : InteractableBase
    {
        [Header("台詞")]
        [Tooltip("一句一行；按鍵一句一句推進，最後一句按鍵後關閉。")]
        public string[] lines = { "這朵花很漂亮。" };

        [Tooltip("說話的人（可留空；留空就不顯示名字）。")]
        public string speakerName = "";

        [Header("提示")]
        public string prompt = "按 E 查看";

        [Tooltip("講過一次後換成這個提示（留空＝不變）。")]
        public string promptAfter = "";

        [Header("行為")]
        [Tooltip("對話期間關掉玩家移動／視角。")]
        public bool lockPlayer = true;

        [Tooltip("對話期間也關掉互動射線（避免按到別的物件）。")]
        public bool lockInteractor = true;

        bool said;
        bool wasFpEnabled = true;
        bool wasInteractorEnabled = true;
        PlayerFirstPerson _fp;
        PlayerInteractor _interactor;

        protected override string DefaultMassage
        {
            get { return said && !string.IsNullOrEmpty(promptAfter) ? promptAfter : prompt; }
        }

        public override string IsHasCondition()
        {
            return DialogueUI.Ensure().IsShowing ? "對話中" : null;
        }

        protected override void OnInteract(GameObject interactor)
        {
            if (lines == null || lines.Length == 0) return;

            DialogueUI ui = DialogueUI.Ensure();
            if (ui.IsShowing) return;

            said = true;
            LockPlayer(interactor);
            ui.Show(speakerName, lines);

            StopAllCoroutines();
            StartCoroutine(WatchDialogueEnd());
        }

        System.Collections.IEnumerator WatchDialogueEnd()
        {
            // 對話一結束就解鎖（不依賴事件，避免面板被別的系統關掉時卡死）
            while (DialogueUI.Ensure().IsShowing) yield return null;
            UnlockPlayer();
        }

        void LockPlayer(GameObject interactor)
        {
            if (!lockPlayer && !lockInteractor) return;

            GameObject source = interactor != null ? interactor : null;
            if (source == null)
            {
                PlayerFirstPerson any = Object.FindObjectOfType<PlayerFirstPerson>();
                if (any != null) source = any.gameObject;
            }
            if (source == null) return;

            if (lockPlayer)
            {
                _fp = source.GetComponent<PlayerFirstPerson>();
                if (_fp == null) _fp = source.GetComponentInChildren<PlayerFirstPerson>(true);
                if (_fp != null) { wasFpEnabled = _fp.inputEnabled; _fp.SetInputEnabled(false); }
            }

            if (lockInteractor)
            {
                _interactor = source.GetComponent<PlayerInteractor>();
                if (_interactor == null) _interactor = source.GetComponentInChildren<PlayerInteractor>(true);
                if (_interactor != null) { wasInteractorEnabled = _interactor.inputEnabled; _interactor.inputEnabled = false; }
            }
        }

        void UnlockPlayer()
        {
            if (_fp != null) _fp.SetInputEnabled(wasFpEnabled);
            if (_interactor != null) _interactor.inputEnabled = wasInteractorEnabled;
            _fp = null;
            _interactor = null;
        }

        void OnDisable()
        {
            StopAllCoroutines();
            UnlockPlayer();
        }
    }
}
