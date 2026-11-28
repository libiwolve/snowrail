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
            if (view != null) view.Show(guide);
        }

        private void Close(GuideRuntime guide)
        {
            if (view != null) view.Hide();
        }

        public void MarkAllTriggered() => group?.MarkAllTriggered();

        private void OnDestroy()
        {
            if (group == null)
            {
                view = null;
                return;
            }
            foreach (var guide in group.Guides) guide?.Close();
            if (view != null) view.Hide();
            view = null;
        }
    }
}
