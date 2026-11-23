using System.Collections.Generic;
using System.Text;

namespace Snowrail.Events
{
    /// <summary>一次事件内容载入的结果与问题汇总。</summary>
    public sealed class EventContentReport
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();

        public int DeckCards;
        public int StopActionCards;
        public int RewardCards;
        public int CardCatalogCount;
        public int StoryFolderCount;
        public int StoryCount;
        public int AudioCueCount;
        public int AtlasRuleCount;

        public bool HasErrors => Errors.Count > 0;

        public void Error(string message)
        {
            if (!string.IsNullOrEmpty(message)) Errors.Add(message);
        }

        public void Warning(string message)
        {
            if (!string.IsNullOrEmpty(message)) Warnings.Add(message);
        }

        public string Summary()
        {
            var sb = new StringBuilder();
            sb.Append($"[Events] 载入：剧情 {StoryCount} 份 / {StoryFolderCount} 个目录，");
            sb.Append($"卡牌索引 {CardCatalogCount} 张，事件牌 {DeckCards} / 停车 {StopActionCards} / 奖励 {RewardCards}，");
            sb.Append($"音效 {AudioCueCount} 个，沙盘规则 {AtlasRuleCount} 条。");
            if (Errors.Count > 0) sb.Append($" 错误 {Errors.Count} 条。");
            if (Warnings.Count > 0) sb.Append($" 提示 {Warnings.Count} 条。");
            return sb.ToString();
        }
    }
}
