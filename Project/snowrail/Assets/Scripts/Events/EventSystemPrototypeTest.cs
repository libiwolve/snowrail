using System;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>
    /// T10 原型验收用测试入口。只通过 IEventSystem 和 Services 调用，不参与正式玩法。
    /// 挂到 SampleScene 的 Events 物体后，在 Play Mode 的组件菜单中执行测试。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EventSystemPrototypeTest : MonoBehaviour
    {
        [Header("Chain test")]
        [Tooltip("拖入一张 Kind = Event 的测试事件牌。")]
        [SerializeField] private CardData _triggerEvent;

        [Tooltip("可选：拖入一张 Kind = Action 的回应牌，并同时配置到 EventSystem 的 Response Action Cards。")]
        [SerializeField] private CardData _responseCard;

        [ContextMenu("Test Event Pool Filtering")]
        private void TestEventPoolFiltering()
        {
            var events = Services.Events;
            if (events == null)
            {
                Debug.LogError("[Events Test] IEventSystem 尚未注册。");
                return;
            }

            TestPool(events, RegionType.Mine, TerrainType.Snowfield);
            TestPool(events, RegionType.Geothermal, TerrainType.Ice);
            TestPool(events, RegionType.Greenhouse, TerrainType.Forest);
            TestPool(events, RegionType.OldIndustrial, TerrainType.Ruins);
            TestPool(events, RegionType.Wilderness, TerrainType.Mountain);
        }

        [ContextMenu("Test Stop Actions")]
        private void TestStopActions()
        {
            var events = Services.Events;
            if (events == null)
            {
                Debug.LogError("[Events Test] IEventSystem 尚未注册。");
                return;
            }

            var actions = events.RequestStopActions(HexCoord.Zero);
            Debug.Log($"[Events Test] Stop actions: {actions.Count} card(s)。");
            for (int i = 0; i < actions.Count; i++)
                Debug.Log($"[Events Test]   [{i}] {actions[i].Id}, Kind: {actions[i].Kind}");
        }

        [ContextMenu("Test Event Chain Flow")]
        private void TestEventChainFlow()
        {
            var events = Services.Events;
            if (events == null)
            {
                Debug.LogError("[Events Test] IEventSystem 尚未注册。");
                return;
            }

            if (_triggerEvent == null || _triggerEvent.Kind != CardKind.Event)
            {
                Debug.LogError("[Events Test] 请配置一张 Kind = Event 的触发牌。");
                return;
            }

            var chainId = events.StartChain("prototype_test_node", _triggerEvent);
            Debug.Log($"[Events Test] StartChain: {chainId}, InChain: {events.InChain}。");

            var duplicateChainId = events.StartChain("duplicate_test_node", _triggerEvent);
            Debug.Log($"[Events Test] Duplicate StartChain: {duplicateChainId ?? "rejected"}。");

            if (chainId == null) return;

            var playedCardIds = _responseCard != null
                ? new[] { _responseCard.Id }
                : Array.Empty<string>();
            events.Respond(playedCardIds);
            Debug.Log($"[Events Test] Respond complete, rewards: {events.OfferedRewards.Count}。");

            if (events.OfferedRewards.Count > 0)
            {
                var reward = events.OfferedRewards[0];
                events.ClaimReward(reward.Id);
                Debug.Log($"[Events Test] Claimed reward: {reward.Id}。");
            }

            events.FinishChain();
            Debug.Log($"[Events Test] FinishChain complete, InChain: {events.InChain}。");
        }

        private static void TestPool(IEventSystem events, RegionType region, TerrainType terrain)
        {
            var pool = events.GetEventPool(region, terrain);
            Debug.Log($"[Events Test] Pool {region} + {terrain}: {pool.Count} card(s)。");
            for (int i = 0; i < pool.Count; i++)
                Debug.Log($"[Events Test]   [{i}] {pool[i].Id}");
        }
    }
}