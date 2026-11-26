using System;
using UnityEngine;
using Snowrail.Audio;
using Snowrail.Core;
using Snowrail.Map.Regions;

namespace Snowrail.Events
{
    /// <summary>
    /// 事件系统资源唯一入口：牌池、卡牌索引、剧情、音效、沙盘规则。
    /// 游戏开始时调用一次 Load；之后 EventSystem / SandboxDiscoveries / EventSfx 共享同一份。
    /// </summary>
    public sealed class EventContentLoader
    {
        public const string DeckResourcePath = "EventData/EventDeck";
        public const string CardsResourcePath = "EventData/CardCatalog";
        public const string AudioResourcePath = "EventData/AudioCueCatalog";
        public const string RulesResourcePath = "AtlasEvents/SandboxEventRules";

        public bool IsLoaded { get; private set; }

        public EventDeckConfig Deck { get; private set; }
        public CardCatalog Cards { get; private set; }
        public StoryLibrary Stories { get; private set; }
        public AudioCueCatalog Audio { get; private set; }
        public AtlasEventRules Rules { get; private set; }

        public EventContentReport Report { get; private set; }

        public bool Load()
        {
            if (IsLoaded) return true;

            Report = new EventContentReport();

            Deck = Resources.Load<EventDeckConfig>(DeckResourcePath);
            Cards = Resources.Load<CardCatalog>(CardsResourcePath);

            if (Deck == null)
                Report.Error($"找不到 Assets/Resources/{DeckResourcePath}.asset（事件牌池）。");
            else
            {
                Report.DeckCards = Deck.EventCards.Count;
                Report.StopActionCards = Deck.StopActionCards.Count;
                Report.RewardCards = Deck.RewardCards.Count;
            }

            if (Cards == null)
                Report.Error($"找不到 Assets/Resources/{CardsResourcePath}.asset（卡牌索引）。");
            else
                Report.CardCatalogCount = Cards.Count;

            Stories = StoryLibrary.LoadAll(Cards);
            Report.StoryFolderCount = 4;
            Report.StoryCount = Stories.Count;
            for (int i = 0; i < Stories.Errors.Count; i++) Report.Error(Stories.Errors[i]);
            for (int i = 0; i < Stories.Warnings.Count; i++) Report.Warning(Stories.Warnings[i]);

            Audio = Resources.Load<AudioCueCatalog>(AudioResourcePath);
            if (Audio == null)
                Report.Error($"找不到 Assets/Resources/{AudioResourcePath}.asset（事件音效 catalog）。");
            else
                Report.AudioCueCount = Audio.Entries.Count;

            try
            {
                Rules = AtlasEventRules.Load();
                Report.AtlasRuleCount = Rules != null && Rules.rules != null ? Rules.rules.Length : 0;
            }
            catch (Exception ex)
            {
                Report.Error("沙盘事件规则加载失败：" + ex.Message);
            }

            if (Rules == null)
                Report.Error($"找不到 Assets/Resources/{RulesResourcePath}.json（沙盘规则）。");

            ValidateCrossReferences();

            IsLoaded = Deck != null && Cards != null && Stories != null && Audio != null && Rules != null;
            return IsLoaded;
        }

        private void ValidateCrossReferences()
        {
            if (Rules != null && Rules.rules != null)
            {
                for (int i = 0; i < Rules.rules.Length; i++)
                {
                    AtlasEventRule rule = Rules.rules[i];
                    if (rule == null) continue;

                    EventStory story = Stories != null ? Stories.FindStory(rule.storyId) : null;
                    if (story == null)
                    {
                        Report.Error($"AtlasEventRules：storyId「{rule.storyId}」在 StoryLibrary 里不存在。");
                        continue;
                    }

                    // rule.entryModuleId 是历史展示字段，实际启动使用 EventStory.EntryModuleId；
                    // 旧规则里它可能还是 wreck01 / grave01，不能当成启动错误。
                    if (rule.requiresRevisedStory && !string.IsNullOrEmpty(rule.limitation))
                        Report.Warning($"AtlasEventRules：「{rule.storyId}」仍标记为需要修订。");
                }
            }

            if (Audio == null || Stories == null) return;

            for (int i = 0; i < Stories.Stories.Count; i++)
            {
                EventStory story = Stories.Stories[i];
                if (story == null) continue;
                if (story.Modules != null)
                    foreach (EventModule module in story.Modules)
                        if (module is EventNode node && !string.IsNullOrWhiteSpace(node.VoiceCue) &&
                            Audio.Find(node.VoiceCue) == null)
                            Report.Error($"剧情「{story.StoryId}」节点「{node.Id}」的 voiceCue「{node.VoiceCue}」不在 AudioCueCatalog 或未挂录音。");

                if (story.Sfx == null) continue;

                for (int s = 0; s < story.Sfx.Count; s++)
                {
                    string cue = story.Sfx[s];
                    if (string.IsNullOrWhiteSpace(cue)) continue;
                    if (Audio.Find(cue) == null)
                        Report.Error($"剧情「{story.StoryId}」的 sfx[{s}]「{cue}」不在 AudioCueCatalog。");
                }
            }
        }
    }
}
