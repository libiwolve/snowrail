using System;
using System.Collections.Generic;

namespace Snowrail.UI
{
    /// <summary>运行期全局指引表。不写入存档，新开一局时 Reset。</summary>
    public sealed class GuideRegistry
    {
        private readonly Dictionary<string, GuideRuntime> byId =
            new Dictionary<string, GuideRuntime>(StringComparer.Ordinal);

        public GuideRuntime GetOrCreate(GuideEntry entry,
            Action<GuideRuntime> show, Action<GuideRuntime> close, Func<bool> canShow)
        {
            if (entry == null || string.IsNullOrEmpty(entry.id)) return null;
            if (byId.TryGetValue(entry.id, out var existing))
            {
                existing.Rebind(show, close, canShow);
                return existing;
            }
            var runtime = new GuideRuntime(entry, show, close, canShow);
            byId.Add(entry.id, runtime);
            return runtime;
        }

        public GuideRuntime Get(string id) =>
            !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out var guide) ? guide : null;

        public void Reset()
        {
            foreach (var guide in byId.Values) guide.Reset();
        }
    }
}
