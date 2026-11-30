using System.Collections.Generic;
using System.Linq;

namespace Snowrail.UI
{
    /// <summary>一个场景的一列指引。整列是否完成直接由每条 guide 的 HasTriggered 推导。</summary>
    public sealed class GuideGroup
    {
        public IReadOnlyList<GuideRuntime> Guides { get; }

        public GuideGroup(IReadOnlyList<GuideRuntime> guides)
        {
            Guides = guides ?? new List<GuideRuntime>();
        }

        public bool AllTriggered =>
            Guides.Count > 0 && Guides.All(g => g != null && g.HasTriggered);

        public void MarkAllTriggered()
        {
            foreach (var guide in Guides)
                guide?.MarkTriggered();
        }
    }
}
