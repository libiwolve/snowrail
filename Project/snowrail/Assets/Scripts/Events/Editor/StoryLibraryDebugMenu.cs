// =============================================================================
// StoryLibraryDebugMenu.cs - 「载入并校验全部剧情」菜单（Editor only）
//
// 【为什么需要】新的剧情管线（JSON → EventStory → 校验）在接进 EventSystem 之前，
//   在 Unity 里没有任何入口能验证它。这个菜单就是那条"看得见的入口"：
//   载入 Resources/EventData 下全部 .json，跑一遍校验，把结果打到 Console。
//
// 【用法】顶部菜单 Snowrail → 载入并校验全部剧情
//   期望：打出「N 份剧情 / 0 个错误」，以及每份剧情的模块清单。
//
// 【不做任何兜底】CardCatalog 找不到就直接报错返回 —— 没有索引就没法校验卡牌 id，
//   硬着头皮跑只会给出"看起来通过"的假结果。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Events.Model;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Events.EditorTools
{
    /// <summary>剧情管线的自检菜单。</summary>
    public static class StoryLibraryDebugMenu
    {
        [MenuItem("Snowrail/载入并校验全部剧情", false, 31)]
        private static void LoadAndValidate()
        {
            CardCatalog cards = Resources.Load<CardCatalog>(CardCatalog.DefaultResourcePath);
            if (cards == null)
            {
                Debug.LogError(
                    "[StoryLibrary] 找不到 CardCatalog：" +
                    $"Resources/{CardCatalog.DefaultResourcePath}\n" +
                    "先手动创建 Assets/Resources/EventData/CardCatalog.asset 并跑一次「重建卡牌索引」。");
                return;
            }

            StoryLibrary library = StoryLibrary.LoadFromResources(StoryLibrary.DefaultResourceFolder, cards);

            // ── 错误 / 提醒 ──────────────────────────────────────────────
            for (int i = 0; i < library.Warnings.Count; i++)
                Debug.LogWarning("[StoryLibrary][提示] " + library.Warnings[i]);

            for (int i = 0; i < library.Errors.Count; i++)
                Debug.LogError("[StoryLibrary][错误] " + library.Errors[i]);

            // ── 摘要 ────────────────────────────────────────────────────
            Debug.Log($"[StoryLibrary] 卡牌索引 {cards.Count} 张；剧情 {library.Count} 份；" +
                      $"错误 {library.Errors.Count} 条，提醒 {library.Warnings.Count} 条。");

            for (int i = 0; i < library.Stories.Count; i++)
            {
                EventStory story = library.Stories[i];
                var lines = new List<string>
                {
                    $"[StoryLibrary] 《{story.DisplayNameOrId}》 storyId={story.StoryId} 入口={story.EntryModuleId} " +
                    $"模块 {story.Modules.Count} 个" +
                    (MaxStepsText(story))
                };

                for (int m = 0; m < story.Modules.Count; m++)
                {
                    EventModule module = story.Modules[m];
                    if (module == null) continue;

                    string extra = module.Kind switch
                    {
                        ModuleKind.Node => $"card={(module as Snowrail.Events.Model.EventNode)?.Card ?? "-"}",
                        ModuleKind.Demand => $"slots={(module as ResponseDemand)?.Slots.Count ?? 0}",
                        ModuleKind.Settlement => $"offers={(module as Settlement)?.Offers.Count ?? 0}",
                        _ => string.Empty,
                    };

                    int exits = module.Exits != null ? module.Exits.Count : 0;
                    lines.Add($"    #{module.Id} [{module.Kind}] {module.DisplayName}  {extra}  exits={exits}");
                }

                // 每份剧情打成一条，避免刷屏
                Debug.Log(string.Join("\n", lines));
            }

            if (library.Count == 0)
            {
                Debug.LogWarning($"[StoryLibrary] Resources/{StoryLibrary.DefaultResourceFolder} 下没有任何可用剧情。" +
                                 "放一个 example_boar.json 那样的文件进去再试。");
            }
        }

        private static string MaxStepsText(EventStory story)
        {
            return story.Vars.TryGetInt("maxSteps", out int maxSteps) && maxSteps > 0
                ? $"，maxSteps={maxSteps}"
                : "，maxSteps 未设置（回退引擎默认）";
        }
    }
}
