using UnityEngine;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 範例 2：一次性互動 —— 只能按一次，之後自動失效（撿東西、看告示牌、觸發劇情）。
    /// </summary>
    public sealed class InteractableOnce : InteractableBase
    {
        [Header("提示")]
        public string prompt = "按 E 查看";

        [Tooltip("互動後換成的提示（例如「已讀」）。")]
        public string promptAfter = "已讀";

        [Header("效果")]
        [Tooltip("互動後要啟用的物件（例如燈、道具）。")]
        public GameObject[] enableOnInteract = new GameObject[0];

        [Tooltip("互動後要停用的物件（例如標記、提示箭頭）。")]
        public GameObject[] disableOnInteract = new GameObject[0];

        [Tooltip("互動後把這個元件的互動關掉（不能再按）。")]
        public bool disableAfterUse = true;

        bool used;

        protected override string DefaultMassage
        {
            get { return used ? promptAfter : prompt; }
        }

        public override string IsHasCondition()
        {
            return used && disableAfterUse ? "已經用過了" : null;
        }

        protected override void OnInteract(GameObject interactor)
        {
            if (used && disableAfterUse) return;
            used = true;

            for (int i = 0; i < enableOnInteract.Length; i++)
                if (enableOnInteract[i] != null) enableOnInteract[i].SetActive(true);

            for (int i = 0; i < disableOnInteract.Length; i++)
                if (disableOnInteract[i] != null) disableOnInteract[i].SetActive(false);

            if (disableAfterUse) enabled = false;
        }

        /// <summary>給劇情／除錯用：把「用過了」清掉。</summary>
        public void ResetUsed()
        {
            used = false;
            enabled = true;
        }
    }
}
