using System;
using System.Linq;
using System.Reflection;
using Snowrail.Cards;
using Snowrail.Core;
using Snowrail.Events;
using Snowrail.UI;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class A4NewspaperRackCheck
    {
        static void Require(bool value, string message) { if (!value) throw new Exception(message); }

        [MenuItem("Snowrail/事件/自检：A4报刊架")]
        public static void Run()
        {
            Require(!EditorApplication.isPlaying, "请退出 Play 后检查。");
            var catalog = Resources.Load<CardCatalog>(CardCatalog.DefaultResourcePath);
            var library = StoryLibrary.LoadAll(catalog);
            Require(library.Errors.Count == 0, string.Join("\n", library.Errors));
            var story = library.FindStory("EVS-a4-halt");
            var engine = new StoryEngine();
            var runtime = new StoryRuntime("a4-check", story, "a4");
            Require(engine.Start(runtime, 4, out var error), error);
            foreach (var id in new[] { "sign", "prints", "clock", "store", "route", "rack" })
            {
                Require(runtime.EnterModule("NOD-a4-" + id, 4), id);
                var view = engine.BuildView(runtime, catalog.Find);
                var data = catalog.Find(view.CardId);
                Require(data && data.ModelPrefab, id + "结果牌缺失");
                Require(view.Kind == ModuleKind.Node && ((EventNode)runtime.CurrentModule).WaitForContinue, id + "不能停留阅读");
                Require(engine.Respond(runtime, null, catalog.Find, out error) == StoryRespondResult.Accepted, error);
                Require(engine.Advance(runtime, 0, 4, out _, out error) == StoryAdvanceResult.Moved, error);
                Require(runtime.CurrentModuleId.StartsWith("DMD-a4-"), "结果离开了A4");
            }
            var profile = catalog.Find("EVT-a4-rack").Container;
            Require(profile && profile.IsStationary && profile.TableColumns == 3 && profile.InitialItems.Length == 6, "报刊架不是两行三槽");
            Require(profile.InitialItems.Distinct().Count() == 6, "刊物重复");
            Require(profile.InitialItems.All(c => c && c.ModelPrefab && catalog.Find(c.Id) == c), "刊物未完整接入索引");

            // Isolated state: no scene load, no existing game state is modified.
            var go = new GameObject("A4 isolated check");
            go.SetActive(false);
            var manager = go.AddComponent<GameManager>();
            var state = new GameState();
            typeof(GameManager).GetProperty("State").SetValue(manager, state);
            var hand = go.AddComponent<HandCardSystem>();
            var oldHand = Services.Hand;
            try
            {
                hand.OnRegister(manager);
                string owner = state.ControlledCharacterId;
                var storage = StoryCardContainer.Get(state.Facilities, profile);
                var first = storage.Cards[0];
                Require(storage.Cards.Count == 6, "初始数量错误");
                var held = hand.GetHandList(owner);
                held.Clear();
                state.ControlledCharacter.HandCapacity = 1;
                Require(CardContainerTransfer.Take(storage, null, owner, first) == null, "拿取失败");
                Require(held.Contains(first) && storage.Cards.Count == 5, "没有移动实物");
                var second = storage.Cards[0];
                Require(CardContainerTransfer.Take(storage, null, owner, second) != null, "满手牌仍能拿取");
                Require(storage.Cards.Contains(second) && held.Count == 1, "满手牌丢物品");
                Require(ReferenceEquals(storage, StoryCardContainer.Get(state.Facilities, profile)) && storage.Cards.Count == 5, "重开补货");
                Require(StoryCardContainer.Return(storage, profile, owner, first) == null, "放回失败");
                Require(storage.Cards.Count == 6 && held.Count == 0, "放回数量错误");
                Require(CardContainerTransfer.Take(storage, null, owner, first) == null, "重复拿取失败");
                Require(StoryCardContainer.Return(storage, profile, owner, first) == null, "重复放回失败");
                var wrong = CardInstance.From(catalog.Find("ITM-water"), CardZone.Hand, owner);
                Require(StoryCardContainer.Return(storage, profile, owner, wrong) != null, "报刊架接受了无关物品");
            }
            finally
            {
                if (oldHand != null) Services.Register<IHandCardSystem>(oldHand);
                else Services.Unregister<IHandCardSystem>();
                UnityEngine.Object.DestroyImmediate(go);
            }
            Debug.Log("[A4RackCheck] PASS: 全部结果牌停留与返回、六份独立刊物、拿取、满手牌不丢失、重开不补货、反复放回、拒绝无关物品。");
        }
    }
}
