using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Snowrail.Core;

namespace Snowrail.Cards
{
    /// <summary>
    /// 仅供拖入场景测试的卡牌 Prefab 使用。通过公开接口发牌，再由现有 HUD 展示和交互。
    /// 不替换 HUD、不改全局状态定义，也不在运行时修改 CardData 图纸。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HandCardView), typeof(CanvasGroup))]
    public sealed class HandCardPrefabTester : MonoBehaviour
    {
        [Tooltip("测试时发放的卡牌图纸；默认是 Warm Drink，可替换为其他 CardData。")]
        [SerializeField] private CardData _cardData;
        [Tooltip("进入 Play 时发放一张。关闭后可用组件菜单 Add Test Card 手动发放。")]
        [SerializeField] private bool _addOnStart = true;
        [SerializeField] private string _ownerId;

        // 显式序列化引用：改子节点名称也不会丢失卡面绑定。
        [SerializeField] private Image _background;
        [SerializeField] private Text _title;
        [SerializeField] private Text _kindLabel;
        [SerializeField] private Image _icon;
        [SerializeField] private Text _description;
        [SerializeField] private Text _stats;

        private IEnumerator Start()
        {
            RefreshPreview();
            if (!_addOnStart) yield break;

            // 自动启动的 GameManager/HandCardSystem 可能尚未完成服务注册。
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Services.Hand == null && Time.realtimeSinceStartup < deadline)
                yield return null;

            AddTestCard();
        }

        [ContextMenu("Add Test Card")]
        public void AddTestCard()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Card Prefab] 请先进入 Play，再添加测试卡牌。", this);
                return;
            }
            if (_cardData == null || !_cardData.IsValid)
            {
                Debug.LogWarning("[Card Prefab] 请指定有效的 Card Data，且填写非空 Id。", this);
                return;
            }
            var hand = Services.Hand;
            if (hand == null)
            {
                Debug.LogWarning("[Card Prefab] 手牌服务尚未就绪；就绪后可再次执行 Add Test Card。", this);
                return;
            }

            var card = hand.Add(_cardData, CardZone.Hand, _ownerId);
            if (card == null)
            {
                string reason = HandCardSystem.Instance != null
                    ? HandCardSystem.Instance.LastFailure : "请检查卡牌类型和当前游戏状态。";
                Debug.LogWarning("[Card Prefab] 发牌失败：" + reason, this);
                return;
            }

            // HUD 管理运行时视图；保留本对象供 Inspector 继续发牌，但隐藏未绑定的预览，
            // 避免把同一张牌显示两次或让空预览拦截鼠标。
            var group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            GetComponent<HandCardView>().enabled = false;
            var layout = GetComponent<LayoutElement>();
            if (layout != null) layout.ignoreLayout = true;
            Debug.Log($"[Card Prefab] 已添加 {card.DisplayName}，请在手牌栏点击或拖拽测试。", this);
        }

        [ContextMenu("Refresh Card Preview")]
        public void RefreshPreview()
        {
            if (_title != null) _title.text = _cardData != null ? _cardData.DisplayName : "Card Name";
            if (_kindLabel != null) _kindLabel.text = _cardData != null ? _cardData.Kind.ToString().ToUpperInvariant() : "CARD";
            if (_description != null) _description.text = _cardData != null ? _cardData.Description : "Assign a Card Data asset.";
            if (_stats != null) _stats.text = _cardData != null ? $"Cost {_cardData.Cost}    Value {_cardData.Value}" : "";
            if (_icon != null)
            {
                _icon.sprite = _cardData != null ? _cardData.Icon : null;
                _icon.gameObject.SetActive(_icon.sprite != null);
            }
            if (_background == null || _cardData == null) return;
            switch (_cardData.Kind)
            {
                case CardKind.Action: _background.color = new Color(0.15f, 0.28f, 0.48f, 0.98f); break;
                case CardKind.Equipment: _background.color = new Color(0.34f, 0.3f, 0.12f, 0.98f); break;
                case CardKind.Combat: _background.color = new Color(0.46f, 0.18f, 0.18f, 0.98f); break;
                case CardKind.Effect: _background.color = new Color(0.25f, 0.18f, 0.4f, 0.98f); break;
                default: _background.color = new Color(0.14f, 0.35f, 0.28f, 0.98f); break;
            }
        }
    }
}
