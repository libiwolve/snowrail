using System.Collections.Generic;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.UI
{
    /// <summary>站点上的指引逻辑入口。它不是 UI，也不放在 UiRoot 下。</summary>
    public sealed class GameGuideDirector : MonoBehaviour
    {
        private GuideGroup group;
        private GuideView view;
        private GuideRuntime active;
        private readonly List<GuideRuntime> pending = new List<GuideRuntime>();
        private readonly Dictionary<GuideRuntime, int> pendingOrder = new Dictionary<GuideRuntime, int>();
        private int nextOrder;
        private bool destroying;

        public GuideGroup Group => group;

        public void Bind(GuideSetDefinition definition, GuideView guideView)
        {
            view = guideView;
            var registry = GameManager.Instance != null ? GameManager.Instance.Guides : null;
            var guides = new List<GuideRuntime>();
            if (definition != null && registry != null)
            {
                foreach (var entry in definition.guides)
                {
                    var runtime = registry.GetOrCreate(entry, Show, Close, CanShow);
                    if (runtime != null) guides.Add(runtime);
                }
            }
            group = new GuideGroup(guides);
            if (view != null) view.Hide();
        }

        public GuideRuntime Get(string id) => group == null ? null : Find(id);

        private GuideRuntime Find(string id)
        {
            foreach (var guide in group.Guides)
                if (guide != null && guide.Id == id) return guide;
            return null;
        }

        private bool CanShow() => view != null;

        private void Show(GuideRuntime guide)
        {
            if (view == null || guide == null || active == guide) return;
            if (active == null)
            {
                active = guide;
                view.Show(guide);
                return;
            }
            if (!pending.Contains(guide))
            {
                pending.Add(guide);
                pendingOrder[guide] = nextOrder++;
                pending.Sort((a, b) =>
                {
                    int byPriority = b.Entry.priority.CompareTo(a.Entry.priority);
                    return byPriority != 0
                        ? byPriority
                        : pendingOrder[a].CompareTo(pendingOrder[b]);
                });
            }
        }

        private void Close(GuideRuntime guide)
        {
            if (guide == null) return;
            if (guide != active)
            {
                pending.Remove(guide);
                pendingOrder.Remove(guide);
                return;
            }

            active = null;
            if (view != null) view.Hide();
            ShowNext();
        }

        private void ShowNext()
        {
            if (destroying || active != null || pending.Count == 0 || view == null) return;
            active = pending[0];
            pending.RemoveAt(0);
            pendingOrder.Remove(active);
            view.Show(active);
        }

        public void MarkAllTriggered() => group?.MarkAllTriggered();

        private void OnDestroy()
        {
            destroying = true;
            pending.Clear();
            pendingOrder.Clear();
            if (group != null)
            {
                foreach (var guide in group.Guides) guide?.Close();
            }
            active = null;
            if (view != null) view.Hide();
            view = null;
        }
    }
}
