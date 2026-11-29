using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>无目标的纯文本指引。</summary>
    public sealed class GuideTextView : MonoBehaviour
    {
        private RectTransform root, bubble;
        private Text body;
        private GuideRuntime guide;

        public void Configure(RectTransform root, RectTransform bubble, Text body)
        {
            this.root = root;
            this.bubble = bubble;
            this.body = body;
        }

        public void Bind(GuideRuntime runtime)
        {
            Unbind();
            guide = runtime;
            if (guide == null || guide.Entry == null) return;
            if (body != null) body.text = guide.Entry.body;
            if (bubble != null)
            {
                bubble.gameObject.SetActive(true);
                bubble.anchoredPosition = new Vector2(0f, -220f);
            }
        }

        public void Unbind()
        {
            guide = null;
            if (bubble != null) bubble.gameObject.SetActive(false);
        }
    }
}
