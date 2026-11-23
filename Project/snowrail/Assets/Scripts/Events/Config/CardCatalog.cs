// =============================================================================
// CardCatalog.cs - 卡牌 id → CardData 的索引资产
//
// 【为什么需要它】剧情写在外部 JSON 里，牌只能写 id：
//     { "kind": "node", "card": "card_boar_hunt" }
//   运行时要把这个字符串变成能画出来的 CardData，就必须有一张"id → 引用"的表。
//
//   三条路只有一条能走：
//     · AssetDatabase.FindAssets(...)        → 只在编辑器里能跑，打包后不存在
//     · Resources.LoadAll<CardData>(...)     → 要求牌都在 Resources/ 下，实测不成立
//     · 一份清单资产（本类）                  → ✅ 运行时 Resources.Load 拿到
//
// 【为什么必须是 .asset 而不是 JSON】
//   它装的是**对象引用（GUID）**。Unity 里删掉一张牌，本清单那一项会变成 Missing，
//   编辑器当场看得见；换成字符串 id 就没有任何提示，只有运行时才发现。
//   这是"放弃 GUID 引用"之后唯一还能保住的那点编译期安全。
//
// 【谁来维护】❌ 不手填、❌ 不自动创建。
//   资产由人手动 Create（Assets → 右键 → Create → Snowrail/Card Catalog），
//   内容由菜单「Snowrail / 重建卡牌索引」全量覆盖写入。
//
// 【资产位置】Assets/Resources/EventData/CardCatalog.asset
//   运行时：Resources.Load<CardCatalog>(DefaultResourcePath)
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Events
{
    /// <summary>
    /// 全工程卡牌的清单。只做一件事：按 id 找 <see cref="CardData"/>。
    /// ★ 和 <see cref="EventDeckConfig"/> 的区别：那个是"4 个玩法牌池"，这个是"全量 id 索引"。
    /// </summary>
    [CreateAssetMenu(fileName = "CardCatalog", menuName = "Snowrail/Card Catalog", order = 12)]
    public sealed class CardCatalog : ScriptableObject
    {
        /// <summary>全局默认卡牌索引在 Resources 里的路径（不带扩展名）。</summary>
        public const string DefaultResourcePath = "EventData/CardCatalog";

        [Header("卡牌清单")]
        [Tooltip("由菜单「Snowrail / 重建卡牌索引」全量覆盖写入，不要手填。")]
        [SerializeField] private List<CardData> _cards = new List<CardData>();

        // 索引惰性建；资产被重新导入 / 重建时 OnValidate 会丢掉它。
        [System.NonSerialized] private Dictionary<string, CardData> _byId;

        /// <summary>清单内容（只读）。数量少，直接线性扫也行，但查找请走 <see cref="Find"/>。</summary>
        public IReadOnlyList<CardData> Cards => _cards;

        /// <summary>清单里有几张牌。</summary>
        public int Count => _cards != null ? _cards.Count : 0;

        /// <summary>按卡牌 id 找图纸。找不到返回 null（★ 不兜底成"第一张"）。</summary>
        public CardData Find(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            EnsureIndex();
            return _byId.TryGetValue(cardId, out CardData card) ? card : null;
        }

        /// <summary>这张牌在不在清单里。</summary>
        public bool Contains(string cardId)
        {
            return Find(cardId) != null;
        }

        /// <summary>
        /// 全量替换清单内容。
        /// ★ 只给编辑器菜单「重建卡牌索引」用，**运行期不要调**。
        /// </summary>
        public void SetCards(List<CardData> cards)
        {
            _cards = cards ?? new List<CardData>();
            _byId = null;
        }

        private void EnsureIndex()
        {
            if (_byId != null) return;

            _byId = new Dictionary<string, CardData>(_cards != null ? _cards.Count : 0);
            if (_cards == null) return;

            for (int i = 0; i < _cards.Count; i++)
            {
                CardData card = _cards[i];
                if (card == null || !card.IsValid) continue;

                // 重复 id：先出现的赢。重建菜单会报错，运行时静默容忍（别崩）。
                if (!_byId.ContainsKey(card.Id)) _byId.Add(card.Id, card);
            }
        }

        private void OnValidate()
        {
            // 资产被改（含重建）就丢索引，下次访问重建。
            _byId = null;
        }
    }
}
