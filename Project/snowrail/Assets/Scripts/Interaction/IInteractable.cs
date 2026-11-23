using UnityEngine;

namespace Snowrail.Interaction
{
    /// <summary>
    /// 「可以互動的東西」的統一介面 —— 照 FYP 的 `IInteractable` 精神：
    /// **互動的結果由物件自己決定**，玩家只負責「發現 + 提示 + 按下確認」。
    ///
    /// 沿用 FYP 的命名：
    ///   - `TriggerAction()` 就是 FYP 的 active 函式（互動真正發生時呼叫）
    ///   - `Massage()` 是給玩家看的提示字（FYP 拼字是 Massage，這裡保留，方便你對照）
    ///   - `IsHasCondition()` 回傳「現在不能互動」的理由（null = 可以）
    ///
    /// 任何物件只要實作這個介面（通常繼承 <see cref="InteractableBase"/>），
    /// 就會被玩家的射線偵測到。
    /// </summary>
    public interface IInteractable
    {
        /// <summary>給程式用的識別（同一物件可以有多個互動點）。</summary>
        string ID { get; }

        /// <summary>玩家看向它時顯示的字（例如「按 E 開門」）。</summary>
        string Massage();

        /// <summary>能不能互動。不能時回傳原因（會顯示在提示裡），可以時回傳 null。</summary>
        string IsHasCondition();

        /// <summary>互動真正發生時呼叫。實作放在物件身上，不在玩家身上。</summary>
        void TriggerAction(GameObject interactor);

        /// <summary>不做提示（例如背景裝飾）。</summary>
        bool IsNotShowOutline();
    }
}
