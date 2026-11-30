using System;
using UnityEngine;

namespace Snowrail.UI
{
    /// <summary>单条指引的运行期句柄。逻辑归 Director，表现交给 GuideView。</summary>
    public sealed class GuideRuntime
    {
        private Action<GuideRuntime> show;
        private Action<GuideRuntime> close;
        private Func<bool> canShow;
        private Action unsubscribe;

        public event Action<GuideRuntime> Closed;

        public GuideEntry Entry { get; }
        public string Id => Entry != null ? Entry.id : string.Empty;
        public RectTransform Target { get; set; }
        public Transform WorldTarget { get; set; }
        public bool HasTriggered { get; private set; }
        public bool IsOpen { get; private set; }

        public GuideRuntime(GuideEntry entry, Action<GuideRuntime> show,
            Action<GuideRuntime> close, Func<bool> canShow)
        {
            Entry = entry;
            this.show = show;
            this.close = close;
            this.canShow = canShow;
        }

        public void Trigger()
        {
            if (HasTriggered) return;
            if (canShow != null && !canShow()) return;
            HasTriggered = true;
            IsOpen = true;
            show?.Invoke(this);
        }

        public void CompleteSilently()
        {
            if (HasTriggered) return;
            HasTriggered = true;
        }

        public void Listen<T>(Action<Action<T>> subscribe,
            Action<Action<T>> unsubscribe, Func<T, bool> filter = null)
        {
            this.unsubscribe?.Invoke();
            this.unsubscribe = null;

            Action<T> handler = value =>
            {
                if (filter == null || filter(value)) Trigger();
            };
            subscribe?.Invoke(handler);
            this.unsubscribe = () => unsubscribe?.Invoke(handler);
        }

        public void Close()
        {
            unsubscribe?.Invoke();
            unsubscribe = null;
            if (!IsOpen) return;
            IsOpen = false;
            close?.Invoke(this);
            Closed?.Invoke(this);
        }

        internal void MarkTriggered() => HasTriggered = true;

        internal void Rebind(Action<GuideRuntime> show, Action<GuideRuntime> close, Func<bool> canShow)
        {
            this.show = show;
            this.close = close;
            this.canShow = canShow;
        }

        internal void Reset()
        {
            Close();
            HasTriggered = false;
            Target = null;
            WorldTarget = null;
        }
    }
}
