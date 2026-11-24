using System.Collections;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Exploration
{
    // In-scene room-to-map reveal. The scene director still owns actual scene changes.
    public sealed class RepairOpeningTransition : MonoBehaviour
    {
        CanvasGroup mask;
        public float Opacity => mask ? mask.alpha : 0;

        public IEnumerator Fade(float target, float seconds)
        {
            if (!mask)
            {
                var go = new GameObject("修车棚出门过渡", typeof(RectTransform), typeof(Canvas),
                    typeof(CanvasGroup), typeof(GraphicRaycaster));
                go.transform.SetParent(transform, false);
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = UISortingOrder.FadeOverlay - 1;
                mask = go.GetComponent<CanvasGroup>(); mask.alpha = 0;
                var panel = new GameObject("黑幕", typeof(RectTransform), typeof(Image));
                panel.transform.SetParent(go.transform, false);
                var rt = (RectTransform)panel.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                panel.GetComponent<Image>().color = Color.black;
            }
            float start = mask.alpha;
            for (float elapsed = 0; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                mask.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0, 1, elapsed / seconds));
                yield return null;
            }
            mask.alpha = target;
        }

        public void Release()
        {
            if (!mask) return;
            mask.gameObject.SetActive(false);
            Destroy(mask.gameObject); mask = null;
        }
        void OnDestroy() => Release();
    }
}
