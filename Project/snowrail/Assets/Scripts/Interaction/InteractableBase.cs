using System.Collections;
using UnityEngine;
using Snowrail.Player;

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
    ///
    /// ── 鎖玩家（互動時自動鎖，兩種解鎖方式）──────────────────────────
    /// 勾 `Lock When Interact` 之後，互動當下就會鎖住玩家的移動／視角（並可選關掉互動射線）：
    ///   - `Unlock By Timer` 打勾 → 幾秒後自動解鎖（`Unlock After Seconds`）
    ///   - `Unlock By Timer` 取消 → **等子類別呼叫 <see cref="UnlockPlayer"/>**
    /// 子類別要「達到某條件才解禁」就自己存一個 interactor，之後呼叫 `UnlockPlayer()`。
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

        [Tooltip("描邊模型；留空會找此物件與子物件的 Mesh/SkinnedMeshRenderer，不包含其他互動物件。")]
        public Renderer[] outlineRenderers;

        /// <summary>只記本次場景實例；不序列化、不寫存檔。停用再啟用不會重置。</summary>
        public bool HasInteracted { get; private set; }


        [Header("除錯")]
        [Tooltip("每次互動都印一行 Log。")]
        public bool logInteractions = true;

        [Header("互動時鎖玩家")]
        [Tooltip("勾 = 互動時自動鎖住玩家（移動＋視角）。預設不勾，避免影響既有互動物件。")]
        public bool lockWhenInteract;

        [Tooltip("一起把互動射線關掉（避免互動中被別的物件搶走按鍵）。")]
        public bool lockInteractorToo = true;

        [Header("解鎖方式")]
        [Tooltip("勾 = 倒數解鎖（幾秒後自己解開）。\n"
                 + "不勾 = 等通知解鎖：子類別在條件達成時呼叫 UnlockPlayer()。")]
        public bool unlockByTimer = true;

        [Tooltip("倒數解鎖的秒數（Unlock By Timer 才有用）。")]
        public float unlockAfterSeconds = 2f;

        /// <summary>現在是否鎖著玩家。</summary>
        public bool IsPlayerLocked { get; private set; }

        PlayerFirstPerson _lockedFp;
        PlayerInteractor _lockedInteractor;
        bool _fpWasEnabled;
        bool _interactorWasEnabled;
        Coroutine _unlockCoroutine;
        GameObject _lastInteractor;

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

        /// <summary>开关交互组件，但不关闭模型、碰撞体和 Transform。</summary>
        public void SetInteractionEnabled(bool value)
        {
            if (enabled == value) return;
            enabled = value;
            if (!value) UnlockPlayer();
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

            _lastInteractor = interactor;
            if (lockWhenInteract) LockPlayer(interactor);

            OnInteract(interactor);
            HasInteracted = true;

            // 倒數解鎖：互動結束後才開始計時（子類別可以在 OnInteract 裡改 unlockAfterSeconds）
            if (lockWhenInteract && unlockByTimer && IsPlayerLocked)
                StartUnlockCountdown(unlockAfterSeconds);
        }

        // ────────────────────────────────────────────────────────────
        //  鎖 / 解鎖（公開給子類別呼叫）
        // ────────────────────────────────────────────────────────────

        /// <summary>鎖住玩家（移動＋視角）。重複呼叫安全。</summary>
        public void LockPlayer(GameObject interactor = null)
        {
            if (IsPlayerLocked) return;

            GameObject source = interactor != null ? interactor : _lastInteractor;
            if (source == null)
            {
                PlayerFirstPerson any = Object.FindObjectOfType<PlayerFirstPerson>();
                if (any != null) source = any.gameObject;
            }
            if (source == null)
            {
                Debug.LogWarning("[互動] 「" + ID + "」找不到玩家，無法鎖定。");
                return;
            }

            _lockedFp = source.GetComponent<PlayerFirstPerson>();
            if (_lockedFp == null) _lockedFp = source.GetComponentInChildren<PlayerFirstPerson>(true);
            if (_lockedFp != null)
            {
                _fpWasEnabled = _lockedFp.inputEnabled;
                _lockedFp.SetInputEnabled(false);      // 關移動＋視角＋放開游標
            }

            if (lockInteractorToo)
            {
                _lockedInteractor = source.GetComponent<PlayerInteractor>();
                if (_lockedInteractor == null) _lockedInteractor = source.GetComponentInChildren<PlayerInteractor>(true);
                if (_lockedInteractor != null)
                {
                    _interactorWasEnabled = _lockedInteractor.inputEnabled;
                    _lockedInteractor.inputEnabled = false;
                }
            }

            IsPlayerLocked = true;
            if (logInteractions) Debug.Log("[互動] 「" + ID + "」鎖住玩家。");
        }

        /// <summary>
        /// 解鎖玩家。子類別在「條件達成」時呼叫它（例如動畫播完、對話關閉）。
        /// 重複呼叫安全。
        /// </summary>
        public void UnlockPlayer()
        {
            if (_unlockCoroutine != null)
            {
                StopCoroutine(_unlockCoroutine);
                _unlockCoroutine = null;
            }

            if (!IsPlayerLocked) return;

            if (_lockedFp != null) _lockedFp.SetInputEnabled(_fpWasEnabled);
            if (_lockedInteractor != null) _lockedInteractor.inputEnabled = _interactorWasEnabled;

            bool hadFp = _lockedFp != null;
            bool hadInteractor = _lockedInteractor != null;
            bool fpRestore = _fpWasEnabled;
            bool rayRestore = _interactorWasEnabled;

            _lockedFp = null;
            _lockedInteractor = null;
            IsPlayerLocked = false;

            if (logInteractions)
            {
                Debug.Log("[互動] 「" + ID + "」放開玩家"
                    + "（移動／視角 " + (hadFp ? (fpRestore ? "還原成開" : "還原成關") : "未接管")
                    + "；互動射線 " + (hadInteractor ? (rayRestore ? "還原成開" : "還原成關") : "未接管") + "）。");
            }
        }

        void StartUnlockCountdown(float seconds)
        {
            if (_unlockCoroutine != null) StopCoroutine(_unlockCoroutine);
            _unlockCoroutine = StartCoroutine(UnlockAfter(Mathf.Max(0f, seconds)));
        }

        IEnumerator UnlockAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            _unlockCoroutine = null;
            UnlockPlayer();
        }

        /// <summary>互動內容。**這裡就是你要改的地方**（FYP 的 active 函式）。</summary>
        protected abstract void OnInteract(GameObject interactor);

        /// <summary>
        /// 物件被銷毀時把玩家放開（安全網）。
        /// 注意：子類別若自己寫 `OnDisable`，那個方法會蓋掉 Unity 的訊息呼叫，
        /// 請在子類別的 `OnDisable` 裡也呼叫一次 `UnlockPlayer()`。
        /// </summary>
        void OnDestroy()
        {
            UnlockPlayer();
        }
    }
}
