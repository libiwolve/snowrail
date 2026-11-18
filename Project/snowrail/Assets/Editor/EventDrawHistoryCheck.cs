using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Events;

namespace Snowrail.EditorTools
{
    /// <summary>同一张地图不重复摇事件的过滤自检（不依赖运行场景）。</summary>
    public static class EventDrawHistoryCheck
    {
        [MenuItem("Snowrail/事件/自检：同图不重复抽取")]
        public static void Run()
        {
            var stories = new List<EventStory>
            {
                new EventStory { StoryId = "EVS-a" },
                new EventStory { StoryId = "EVS-b" },
                new EventStory { StoryId = "EVS-c" },
            };
            var drawn = new HashSet<string> { "EVS-b" };

            var first = EventSystem.ExcludeDrawn(stories, drawn);
            bool ok1 = first.Count == 2 && first.TrueForAll(s => s.StoryId != "EVS-b");

            var all = new HashSet<string> { "EVS-a", "EVS-b", "EVS-c" };
            var exhausted = EventSystem.ExcludeDrawn(stories, all);
            bool ok2 = exhausted.Count == 0;

            var none = EventSystem.ExcludeDrawn(stories, new HashSet<string>());
            bool ok3 = none.Count == 3;

            bool ok4 = EventSystem.ExcludeDrawn(null, drawn).Count == 0;

            Debug.Log($"[事件自检] 排除已摇：{ok1}（剩 {first.Count}）；抽完：{ok2}；空历史：{ok3}；空输入：{ok4}");
            if (!(ok1 && ok2 && ok3 && ok4)) Debug.LogError("[事件自检] 失败");
        }
    }
}
