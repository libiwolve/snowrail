// =============================================================================
//  EventSystemDebugMenu.cs —— 事件系统的 Editor 菜单版调试入口
//
// 【为什么在这里】事件系统本身**没有任何 UI**。这些操作原先挂在场景里的
//   EventSystemBootstrap 组件上（Play 模式点组件右上角 ⋮ → Debug/…），
//   而那个组件在"全局化"之后已经删除——初始化的唯一来源是 Resources 里的
//   Assets/Resources/EventData/EventDeck.asset（2026-10-20 起由 GameManager 在 Awake 里
//   AddComponent<EventSystem> 并读它，见 Core/GameManager.cs）。
//   搬到菜单栏之后：
//     · 不用往任何场景里放东西，任何场景进 Play 都能用；
//     · Editor 脚本不进运行时构建包；
//     · 和「Snowrail / 开场 / 天气调试面板」是同一个套路。
//
// 【用法】Play 模式下点顶部菜单 Snowrail → 事件系统调试 → ……，全部只往 Console 打日志。
//   代码里也可以直接 Services.Get<IEventRegistry>() 读 ActiveEvents / GetView / 订阅 Changed。
//
// ★ 只使用公开接口，不碰 EventSystem 内部；
//   出牌 / 插临时牌 / 发奖励都交给事件系统自己做（和 UI 走的是同一条路）。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Events.EditorTools
{
    /// <summary>事件系统的菜单栏调试入口（Editor only，不进构建包）。</summary>
    public static class EventSystemDebugMenu
    {
        private const string Root = "Snowrail/事件/";

        // ─────────────────────────────────────────────────────────────────────
        //  发布 / 聚焦
        // ─────────────────────────────────────────────────────────────────────

        [MenuItem(Root + "摇 1 条事件（开链并聚焦）", false, 10)]
        private static void PublishOne()
        {
            var id = EventSystem.Instance?.StartChain($"debug_{Random.Range(1000, 9999)}");
            Debug.Log(id == null
                ? "[Events][Debug] 发布失败（看上面的警告：多半是没有可用的剧情）。"
                : $"[Events][Debug] 已发布并聚焦：{id}。用「打印事件列表状态」看列表，或「回应当前事件」推进。");
        }

        [MenuItem(Root + "排队摇 3 条（测试多条事件并存）", false, 11)]
        private static void PublishThree()
        {
            var events = EventSystem.Instance;
            if (events == null) { Debug.LogWarning("[Events][Debug] 事件系统未初始化。"); return; }

            for (int i = 0; i < 3; i++)
                events.RollEvent($"debug_queue_{i + 1}");

            Debug.Log("[Events][Debug] 已摇并排队 3 条事件（都不抢焦点）。用「焦点切到下一条」依次处理。");
        }

        // [MenuItem(Root + "打印摇取候选表（当前世界状态）", false, 12)]   // 2026-11-06 精简：不常用
        private static void PrintRollCandidates()
        {
            var registry = Registry();
            if (registry == null) return;

            EventRollResult roll = registry.PreviewRoll();
            if (roll == null)
            {
                Debug.LogWarning("[Events][Debug] PreviewRoll 返回 null。");
                return;
            }

            if (!roll.HasHit)
            {
                Debug.LogWarning($"[Events][Debug] 摇不到：{roll.Reason}（排除：{roll.DescribeExcluded()}）\n{roll.DescribeCandidates()}");
                return;
            }

            Debug.Log($"[Events][Debug] 候选 {roll.IncludedCount}/{roll.Candidates.Count}，总权重 {roll.TotalWeight:0.###}，" +
                      $"本次会选中「{roll.Story.DisplayNameOrId}」\n{roll.DescribeCandidates()}");
        }

        [MenuItem(Root + "焦点切到下一条", false, 20)]
        private static void FocusNext()
        {
            var registry = Registry();
            if (registry == null) return;

            var events = registry.ActiveEvents;
            if (events.Count == 0)
            {
                Debug.Log("[Events][Debug] 事件列表是空的，先用「发布 1 条随机事件」。");
                return;
            }

            string current = registry.Focused != null ? registry.Focused.InstanceId : null;
            for (int i = 0; i < events.Count; i++)
            {
                var snapshot = events[i];
                if (snapshot.Status == EventStatus.Resolved) continue;
                if (snapshot.InstanceId == current) continue;

                registry.Focus(snapshot.InstanceId);
                Debug.Log($"[Events][Debug] 焦点切到 {snapshot.InstanceId}（{snapshot.Status}）。");
                return;
            }

            Debug.Log("[Events][Debug] 没有别的可聚焦事件了（只剩当前这一条）。");
        }

        // ─────────────────────────────────────────────────────────────────────
        //  回应 / 看图
        // ─────────────────────────────────────────────────────────────────────

        [MenuItem(Root + "回应当前事件（把临时行动牌打出去）", false, 21)]
        private static void Respond()
        {
            var registry = Registry();
            if (registry == null) return;

            var focused = registry.Focused;
            if (focused == null)
            {
                Debug.LogWarning("[Events][Debug] 当前没有聚焦事件，先用「发布 1 条随机事件」。");
                return;
            }

            string characterId = GameManager.Instance != null && GameManager.Instance.State != null
                ? GameManager.Instance.State.ControlledCharacterId
                : null;

            // ★ 先问图：这个节点要不要回应。不要回应（槽位为空）就直接提交"空回应"往前走。
            var view = registry.GetView(focused.InstanceId);
            if (view != null && view.Slots.Count == 0)
            {
                Debug.Log("[Events][Debug] 当前节点没有回应槽位，直接按「空回应」往前走。");
                registry.Respond(focused.InstanceId, characterId, new List<CardInstance>());
                return;
            }

            // 临时行动牌和普通手牌在同一个只读视图里，靠 CardInstance.Zone 区分。
            // ★ 传的是 CardInstance 实物：CardInstance 没有自己的 id，只有图纸 id，认实物才不会打错牌。
            var played = new List<CardInstance>();
            var hand = Services.Hand?.GetHandWithTemporary(characterId);
            if (hand != null)
            {
                for (int i = 0; i < hand.Count; i++)
                {
                    if (hand[i] != null && hand[i].Zone == CardZone.Temporary)
                    {
                        played.Add(hand[i]);
                        break;      // 一次只放一张，日志好读；要多张自己往 played 里加
                    }
                }
            }

            if (played.Count == 0)
            {
                Debug.LogWarning("[Events][Debug] 手牌里没有临时行动牌（手牌系统可能未实现），本次按“空回应”推进。");
            }

            if (!registry.Respond(focused.InstanceId, characterId, played))
            {
                Debug.LogWarning($"[Events][Debug] 回应被拒绝（{focused.InstanceId} 当前 {focused.Status}），原因见上面那条警告。");
            }
        }

        /// <summary>
        /// 把当前事件的**图快照**打出来：槽位要什么牌、有几根箭头、哪根亮着、为什么不亮。
        /// ★ 这就是 T10 交给 T6 的那份数据（<see cref="IEventRegistry.GetView"/>）。
        /// T6 的箭头 UI 还没做之前，用这个菜单肉眼核对图配得对不对。
        /// </summary>
        // [MenuItem(Root + "打印当前节点的槽位与箭头（交给 UI 的图快照）", false, 22)]   // 2026-11-06 精简：不常用
        private static void PrintGraphView()
        {
            var registry = Registry();
            if (registry == null) return;

            var focused = registry.Focused;
            if (focused == null)
            {
                Debug.LogWarning("[Events][Debug] 当前没有聚焦事件，先用「发布 1 条随机事件」。");
                return;
            }

            var view = registry.GetView(focused.InstanceId);
            if (view == null)
            {
                Debug.LogWarning($"[Events][Debug] 取不到 {focused.InstanceId} 的图快照。");
                return;
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[Events][Debug] {focused.InstanceId} 当前模块 «{view.ModuleLabel}»({view.ModuleId}/{view.Kind})，" +
                          $"牌『{view.CardId ?? "(无)"}』");
            sb.AppendLine($"  回应锁定：{(view.ResponseLocked ? "是" : "否")}｜走过的历史 {view.History.Count} 步");

            if (view.Slots.Count == 0)
            {
                sb.AppendLine("  槽位：无（这张牌不需要回应，直接按「空回应」继续）");
            }
            else
            {
                for (int i = 0; i < view.Slots.Count; i++)
                {
                    var slot = view.Slots[i];
                    sb.AppendLine($"  槽位[{slot.Index}]「{slot.Label}」{(slot.Optional ? "可选" : "必填")}" +
                                  $"｜要求：{slot.Requirement}" +
                                  $"｜已放：{(string.IsNullOrEmpty(slot.FilledCardDataId) ? "(空)" : slot.FilledCardDataId)}");
                }
            }

            if (view.Exits.Count == 0)
            {
                sb.AppendLine("  出口：无（走到这里就是剧情末端）");
            }
            else
            {
                for (int i = 0; i < view.Exits.Count; i++)
                {
                    var exit = view.Exits[i];
                    sb.AppendLine($"  出口[{i}]「{exit.Label}」" +
                                  $"→ {exit.ToModuleId}（权重 {exit.Weight}）｜{(exit.Available ? "亮" : $"不亮：{exit.BlockedReason}")}");
                }
            }

            Debug.Log(sb.ToString());
        }

        // ─────────────────────────────────────────────────────────────────────
        //  奖励 / 结算
        // ─────────────────────────────────────────────────────────────────────

        // [MenuItem(Root + "领取奖励 1", false, 30)]   // 2026-11-06 精简：不常用
        private static void ClaimReward1() => ClaimReward(0);

        // [MenuItem(Root + "领取奖励 2", false, 31)]   // 2026-11-06 精简：不常用
        private static void ClaimReward2() => ClaimReward(1);

        // [MenuItem(Root + "领取奖励 3", false, 32)]   // 2026-11-06 精简：不常用
        private static void ClaimReward3() => ClaimReward(2);

        [MenuItem(Root + "结算当前事件", false, 40)]
        private static void Finish()
        {
            var registry = Registry();
            if (registry == null) return;

            var target = registry.Focused ?? FirstSnapshotIn(registry, EventStatus.Responding) ?? FirstSnapshotIn(registry, EventStatus.Published);
            if (target == null)
            {
                Debug.LogWarning("[Events][Debug] 事件列表里没有可结算的事件。");
                return;
            }

            if (!registry.Finish(target.InstanceId))
            {
                Debug.LogWarning($"[Events][Debug] 结算失败：{target.InstanceId}。");
            }
        }

        [MenuItem(Root + "丢弃当前事件", false, 41)]
        private static void Abandon()
        {
            var registry = Registry();
            if (registry == null) return;

            var target = registry.Focused ?? FirstSnapshotIn(registry, EventStatus.Published);
            if (target == null)
            {
                Debug.LogWarning("[Events][Debug] 事件列表里没有可丢弃的事件。");
                return;
            }

            registry.Abandon(target.InstanceId);
        }

        // [MenuItem(Root + "清空已结算", false, 50)]   // 2026-11-06 精简：不常用
        private static void ClearResolved()
        {
            var registry = Registry();
            if (registry == null) return;

            Debug.Log($"[Events][Debug] 清掉 {registry.ClearResolved()} 条已结算事件。");
        }

        [MenuItem(Root + "打印事件列表状态", false, 60)]
        private static void PrintState()
        {
            var system = EventSystem.Instance;
            if (system == null)
            {
                Debug.LogWarning("[Events][Debug] 事件系统未初始化"
                                 + "（Assets/Resources/EventData/EventDeck.asset 是否存在？）。");
                return;
            }

            Debug.Log(system.Describe());
        }

        // ─────────────────────────────────────────────────────────────────────
        //  小工具
        // ─────────────────────────────────────────────────────────────────────

        private static IEventRegistry Registry()
        {
            var registry = Services.Get<IEventRegistry>();
            if (registry == null)
            {
                Debug.LogWarning("[Events][Debug] 事件系统未初始化"
                                 + "（要在 Play 模式下、且 Assets/Resources/EventData/EventDeck.asset 存在）。");
            }

            return registry;
        }

        private static CardData RandomDeckEventCard()
        {
            var deck = EventSystem.Deck;
            if (deck == null)
            {
                Debug.LogWarning("[Events][Debug] 全局默认牌库没加载"
                                 + "（Assets/Resources/EventData/EventDeck.asset）。");
                return null;
            }

            var cards = deck.EventCards;
            var candidates = new List<CardData>();
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card != null && card.IsValid && card.Kind == CardKind.Event) candidates.Add(card);
            }

            if (candidates.Count == 0)
            {
                Debug.LogWarning("[Events][Debug] 牌库里没有 Kind = Event 的牌。");
                return null;
            }

            return candidates[Random.Range(0, candidates.Count)];
        }

        /// <summary>调试：结算模块里领第 index 张（把所有栅的候选摊平后的顺序）。</summary>
        private static void ClaimReward(int index)
        {
            var registry = Registry();
            if (registry == null) return;

            var target = registry.Focused ?? FirstSnapshotIn(registry, EventStatus.Responding);
            if (target == null)
            {
                Debug.LogWarning("[Events][Debug] 没有正在处理的事件（先开一条并推到结算模块）。");
                return;
            }

            var view = registry.GetView(target.InstanceId);
            if (view == null || view.Kind != Snowrail.Events.ModuleKind.Settlement)
            {
                Debug.LogWarning($"[Events][Debug] {target.InstanceId} 当前不是结算模块（{view?.Kind}）。");
                return;
            }

            var ids = new List<string>();
            if (view.Offers != null)
            {
                for (int o = 0; o < view.Offers.Count; o++)
                {
                    var offer = view.Offers[o];
                    if (offer.CardIds == null) continue;
                    for (int c = 0; c < offer.CardIds.Length; c++) ids.Add(offer.CardIds[c]);
                }
            }

            if (index >= ids.Count)
            {
                Debug.LogWarning($"[Events][Debug] {target.InstanceId} 的结算只有 {ids.Count} 张候选，取不到第 {index + 1} 张。");
                return;
            }

            string id = ids[index];
            if (!registry.Settle(target.InstanceId, new[] { id }, out string reason))
            {
                Debug.LogWarning($"[Events][Debug] 结算失败：{id}（{reason}）。");
                return;
            }

            Debug.Log($"[Events][Debug] 已结算领取 {id}（若该栅 MinPick > 1，整单会被拒，看上面的警告）。");
        }

        private static string CardName(CardData card)
        {
            if (card == null) return "(无)";
            return string.IsNullOrEmpty(card.DisplayName) ? card.Id : card.DisplayName;
        }

        private static IEventSnapshot FirstSnapshotIn(IEventRegistry registry, EventStatus status)
        {
            var events = registry.ActiveEvents;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Status == status) return events[i];
            }

            return null;
        }
    }
}
