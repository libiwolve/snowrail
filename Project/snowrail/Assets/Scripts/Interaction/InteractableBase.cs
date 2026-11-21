using UnityEngine;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 互動物件的共用基底。照 FYP 的做法：**每一種可互動的東西各自一個腳本**，
    /// 繼承這個類別並覆寫 <see cref="OnInteract"/>（＝FYP 的 active 函式內容）。
    ///
    /// 最小用法：
    /// <code>
    /// public class InteractableLever : InteractableBase
    /// {
    ///     public GameObject door;
    ///     protected override string DefaultMassage { get { return "按 E 拉桿"; } }
    ///     protected override void OnInteract(GameObject interactor)
    ///     {
    ///         door.SetActive(!door.activeSelf);
    ///     }
    /// }
    /// </code>
    ///
    /// ⚠ 這個腳本**不假設任何 tag**：玩家靠 `IInteractable` 介面偵測（比 tag 可靠）。
    ///   若你仍想用 FYP 的 `Interactable` tag，見 <see cref="PlayerInteractor.requireInteractableTag"/>。
    /// </summary>
    public abstract class InteractableBase : MonoBehaviour, IInteractable
    {
        [Header("識別")]
        [Tooltip("同一物件可以有多個互動點；留空就用 GameObject 名稱。")]
        public string id;

        [Header("提示")]
        [Tooltip("玩家看向它時顯示的字。留空 = 用子類別的 DefaultMassage。")]
        public string massage;

        [Tooltip("勾 = 不做提示（背景裝飾、只給程式呼叫的互動點）。")]
        public bool notShowOutline;

        [Header("除錯")]
        [Tooltip("每次互動都印一行 Log。")]
        public bool logInteractions = true;

        /// <summary>子類別可以覆寫成固定提示字（例如「按 E 開門」）。</summary>
        protected virtual string DefaultMassage { get { return "按 E 互動"; } }

        public string ID
        {
            get { return string.IsNullOrEmpty(id) ? name : id; }
        }

        public string Massage()
        {
            if (!string.IsNullOrEmpty(massage)) return massage;
            return DefaultMassage;
        }

        /// <summary>預設可以互動；子類別可覆寫成有條件的版本。</summary>
        public virtual string IsHasCondition()
        {
            return null;
        }

        public virtual bool IsNotShowOutline()
        {
            return notShowOutline;
        }

        public void TriggerAction(GameObject interactor)
        {
            if (!enabled) return;

            string blocked = IsHasCondition();
            if (!string.IsNullOrEmpty(blocked))
            {
                if (logInteractions)
                    Debug.Log("[互動] " + ID + "：現在不能互動（" + blocked + "）");
                return;
            }

            if (logInteractions)
                Debug.Log("[互動] " + ID + " ← " + (interactor != null ? interactor.name : "?"));

            OnInteract(interactor);
        }

        /// <summary>互動內容。**這裡就是你要改的地方**（FYP 的 active 函式）。</summary>
        protected abstract void OnInteract(GameObject interactor);
    }
}
