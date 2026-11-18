using UnityEngine;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 範例 1：拉桿／開關 —— 切換一個目標物件的啟用狀態（測試互動用）。
    /// 照 FYP 的做法：互動結果寫在物件自己身上，玩家完全不知道它做了什麼。
    /// </summary>
    public sealed class InteractableToggle : InteractableBase
    {
        [Header("切換目標")]
        [Tooltip("要開／關的物件（留空 = 切換自己底下的第一個子物件）。")]
        public GameObject target;

        [Tooltip("勾 = 用反轉；不勾 = 每次互動設成下面那個狀態。")]
        public bool toggle = true;

        [Tooltip("toggle 取消勾選時，互動後要設定的狀態。")]
        public bool setActiveTo = true;

        [Header("提示")]
        [Tooltip("互動前的提示。")]
        public string promptOn = "按 E 打開";

        [Tooltip("互動後的提示（會隨狀態換）。")]
        public string promptOff = "按 E 關上";

        [Tooltip("開著的時候不能互動（例如已經打開的門）。")]
        public bool blockWhenActive;

        GameObject Target
        {
            get
            {
                if (target != null) return target;
                return transform.childCount > 0 ? transform.GetChild(0).gameObject : null;
            }
        }

        protected override string DefaultMassage
        {
            get
            {
                GameObject t = Target;
                bool active = t != null && t.activeSelf;
                return active ? promptOff : promptOn;
            }
        }

        public override string IsHasCondition()
        {
            if (blockWhenActive)
            {
                GameObject t = Target;
                if (t != null && t.activeSelf) return "已經打開了";
            }
            return null;
        }

        protected override void OnInteract(GameObject interactor)
        {
            GameObject t = Target;
            if (t == null)
            {
                Debug.LogWarning("[互動] 「" + name + "」沒有設定 Target（也沒有子物件）→ 按了不會有任何變化。"
                    + "請把要開／關的物件拖到 Target。");
                return;
            }

            bool before = t.activeSelf;
            t.SetActive(toggle ? !before : setActiveTo);

            if (logInteractions)
                Debug.Log("[互動] 「" + name + "」把「" + t.name + "」從 " + (before ? "開" : "關")
                    + " 變成 " + (t.activeSelf ? "開" : "關"));
        }
    }
}
