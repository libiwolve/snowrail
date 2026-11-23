// =============================================================================
// StoryLibrary.cs - 全部剧情的集合（替代旧的 EventCatalog）
//
// 【是什么】从 Resources 里的 JSON 载入全部 EventStory，按 StoryId 建索引。
//   · 旧 EventCatalog 是"一张大图装所有节点"，节点之间可以互相指；
//   · 新模型是"一份剧情一个 JSON"，剧情之间**不互相指**，模块也不跨剧情复用。
//   所以这个类只负责：装起来、按 id 查、按区域/地形筛。
//
// 【★ 不做任何自动兜底】
//   旧代码里 EventCatalog 为空时会 BuildAutoCatalog 临时造一张"一张牌一个入口"的假图，
//   结果是"我明明没配却跑起来了"，排查时根本不知道数据从哪来。
//   这里改成：载入不到就 ReportError，由调用方决定要不要报警/中断。
//
// 【数据位置】Assets/Resources/EventData/*.json
//   注意同目录下还有 EventDeck.asset（牌池配置，新模型下三个池子已清空）——
//   Resources.LoadAll<TextAsset> 只返回文本资产（.json 默认导入成 TextAsset），不会把它们带出来。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Events
{
    /// <summary>全部剧情的集合。★ 只读：载入完成后不要再往里加。</summary>
    public sealed class StoryLibrary
    {
        /// <summary>剧情 JSON 的默认 Resources 目录。</summary>
        public const string DefaultResourceFolder = "EventData/Common";

        private readonly List<EventStory> _stories = new List<EventStory>();
        private readonly Dictionary<string, EventStory> _byId = new Dictionary<string, EventStory>();
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _warnings = new List<string>();

        /// <summary>全部剧情（按 StoryId 排序，保证稳定）。</summary>
        public IReadOnlyList<EventStory> Stories => _stories;

        /// <summary>载入期的所有问题（人话）。空表 = 全部正常。</summary>
        public IReadOnlyList<string> Errors => _errors;

        /// <summary>载入期的所有提醒（不影响载入，但多半是配错了）。</summary>
        public IReadOnlyList<string> Warnings => _warnings;

        public int Count => _stories.Count;

        /// <summary>按 StoryId 找剧情。找不到返回 null（★ 不兜底成"第一条"）。</summary>
        public EventStory FindStory(string storyId)
        {
            if (string.IsNullOrEmpty(storyId)) return null;
            return _byId.TryGetValue(storyId, out EventStory story) ? story : null;
        }

        /// <summary>
        /// 加一份剧情。StoryId 为空或重复时拒绝并返回 false（错误记进 <see cref="Errors"/>）。
        /// </summary>
        public bool Add(EventStory story)
        {
            if (story == null) return false;

            if (string.IsNullOrEmpty(story.StoryId))
            {
                _errors.Add("有一份剧情没有 StoryId，已跳过。");
                return false;
            }

            if (_byId.ContainsKey(story.StoryId))
            {
                _errors.Add($"剧情 id「{story.StoryId}」重复（后载入的已跳过）。");
                return false;
            }

            _byId.Add(story.StoryId, story);
            _stories.Add(story);
            return true;
        }

        /// <summary>记一条载入/校验问题（供 LoadFromResources 汇总）。</summary>
        public void ReportError(string message)
        {
            if (!string.IsNullOrEmpty(message)) _errors.Add(message);
        }

        /// <summary>记一条提醒（不影响载入）。</summary>
        public void ReportWarning(string message)
        {
            if (!string.IsNullOrEmpty(message)) _warnings.Add(message);
        }

        /// <summary>
        /// 从 Resources 里载入全部剧情 JSON 并解析。
        /// ★ 无论成功失败都返回一个可用对象，问题都记在 <see cref="Errors"/> / <see cref="Warnings"/> 里，调用方自己决定怎么处理。
        /// </summary>
        /// <param name="folder">Resources 下的目录。</param>
        /// <param name="cards">
        /// 卡牌索引。传了就额外跑 <see cref="EventStoryValidator"/>（卡牌 id 存在性、出口目标、变量声明……）；
        /// **校验有错的剧情整份丢弃**，不进入库（配错的剧情不该“能跑但行为诡异”）。
        /// </param>
        public void Merge(StoryLibrary other)
        {
            if (other == null) return;
            for (int i = 0; i < other._errors.Count; i++) ReportError(other._errors[i]);
            for (int i = 0; i < other._warnings.Count; i++) ReportWarning(other._warnings[i]);
            for (int i = 0; i < other._stories.Count; i++) Add(other._stories[i]);
            _stories.Sort((a, b) => string.CompareOrdinal(a.StoryId, b.StoryId));
        }

        public static StoryLibrary LoadAll(CardCatalog cards)
        {
            var library = new StoryLibrary();
            library.Merge(LoadFromResources(DefaultResourceFolder, cards, EventStorySource.Common, true));
            library.Merge(LoadFromResources("EventData/Exploration", cards, EventStorySource.Exploration, false));
            library.Merge(LoadFromResources("EventData/Sandbox", cards, EventStorySource.Sandbox, false));
            library.Merge(LoadFromResources("EventData/Tutorial", cards, EventStorySource.Tutorial, false));
            library._stories.Sort((a, b) => string.CompareOrdinal(a.StoryId, b.StoryId));
            return library;
        }

        public static StoryLibrary LoadFromResources(string folder = DefaultResourceFolder, CardCatalog cards = null, EventStorySource source = EventStorySource.Common, bool required = true)
        {
            var library = new StoryLibrary();

            TextAsset[] assets = Resources.LoadAll<TextAsset>(folder);
            if (assets == null || assets.Length == 0)
            {
                if (required) library.ReportError($"Resources/{folder} 下没有找到任何剧情 JSON（.json 会被导入成 TextAsset）。");
                return library;
            }

            for (int i = 0; i < assets.Length; i++)
            {
                TextAsset asset = assets[i];
                if (asset == null) continue;

                // ★ Resources 目錄裡的 .md／.txt 也會被 LoadAll 當成 TextAsset 一起載進來
                //   （例如 EventData/README.md 是寫事件的人要看的文件）。
                //   只有 JSON 才交給 EventStoryLoader，其他一律跳過並記一條提示，
                //   否則會出現「README：JSON 语法错误 —— Unexpected character: #」這種假錯誤。
                if (!LooksLikeJson(asset.text))
                {
                    library.ReportWarning($"跳过非 JSON 文件（Resources/{folder}/{asset.name}）：不当作剧情载入。");
                    continue;
                }

                if (!EventStoryLoader.TryLoad(asset.text, asset.name, out EventStory story, out List<string> errors))
                {
                    for (int e = 0; e < errors.Count; e++) library.ReportError(errors[e]);
                    continue;
                }

                story.Source = source;

                if (cards != null)
                {
                    ValidationReport report = EventStoryValidator.Validate(story, cards);

                    for (int w = 0; w < report.Warnings.Count; w++)
                        library.ReportWarning($"[提示] {report.Warnings[w]}");

                    if (!report.IsValid)
                    {
                        for (int e = 0; e < report.Errors.Count; e++)
                            library.ReportError($"{asset.name}：{report.Errors[e]}");
                        continue;
                    }
                }

                library.Add(story);
            }

            // 顺序稳定：按 StoryId 排序（Resources.LoadAll 的返回顺序不保证）
            library._stories.Sort((a, b) => string.CompareOrdinal(a.StoryId, b.StoryId));

            return library;
        }

        /// <summary>
        /// 內容看起來像不像 JSON（跳過 BOM 與前置空白後，第一個字元是 `{` 或 `[`）。
        /// 用來把 Resources 目錄裡順手放的說明文件（.md／.txt）排除在劇情載入之外。
        /// </summary>
        static bool LooksLikeJson(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;

            int i = 0;
            if (text[0] == '\uFEFF') i = 1;
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;

            if (i >= text.Length) return false;
            return text[i] == '{' || text[i] == '[';
        }
    }
}
