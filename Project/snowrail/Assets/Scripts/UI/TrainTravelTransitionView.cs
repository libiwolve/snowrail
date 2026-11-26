using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    // Only draws the shared scene director's cover amount; never loads scenes or changes gameplay.
    public sealed class TrainTravelTransitionView
    {
        readonly GameObject root;
        readonly TrainTravelTransitionSettings settings;
        readonly bool boarding;
        readonly RectTransform left, right;
        readonly RawImage[] flakes;
        readonly Vector2[] positions;
        readonly float[] sizes, rotations;
        public float CoverSeconds => boarding ? settings.doorCloseSeconds : settings.snowCoverSeconds;
        public float ClearSeconds => boarding ? settings.doorOpenSeconds : settings.snowClearSeconds;
        public Color MaskColor => settings.snowColor;

        public TrainTravelTransitionView(Transform parent, TrainTravelTransitionSettings config, bool isBoarding)
        {
            settings = config;
            boarding = isBoarding;
            root = new GameObject(boarding ? "登车门幕" : "下车迎面雪", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (boarding)
            {
                left = Door("左车门", 0);
                right = Door("右车门", .5f);
            }
            else
            {
                int count = Mathf.Clamp(settings.snowFlakes, 8, 96);
                flakes = new RawImage[count]; positions = new Vector2[count];
                sizes = new float[count]; rotations = new float[count];
                var random = new System.Random(741);
                for (int i = 0; i < count; i++)
                {
                    var go = new GameObject("迎面雪片", typeof(RectTransform), typeof(RawImage));
                    go.transform.SetParent(root.transform, false);
                    flakes[i] = go.GetComponent<RawImage>();
                    flakes[i].texture = settings.snowTexture;
                    flakes[i].raycastTarget = false;
                    positions[i] = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
                    sizes[i] = Mathf.Lerp(50, 230, (float)random.NextDouble());
                    rotations[i] = (float)random.NextDouble() * 360;
                }
            }
            Show(0);
        }

        RectTransform Door(string name, float x)
        {
            var panel = Panel(root.transform, name, new Vector2(x, 0), new Vector2(x + .5f, 1), settings.doorColor);
            Panel(panel, "内衬", new Vector2(.035f, .04f), new Vector2(.965f, .96f), settings.trimColor);
            Panel(panel, "门板", new Vector2(.045f, .05f), new Vector2(.955f, .95f), settings.doorColor);
            Panel(panel, "窗框", new Vector2(.17f, .49f), new Vector2(.83f, .86f), settings.trimColor);
            Panel(panel, "暗窗", new Vector2(.185f, .505f), new Vector2(.815f, .845f), new Color(.045f, .075f, .09f));
            Panel(panel, "腰线", new Vector2(.05f, .37f), new Vector2(.95f, .38f), new Color(.53f, .44f, .28f));
            float handleX = x == 0 ? .88f : .08f;
            Panel(panel, "把手", new Vector2(handleX, .4f), new Vector2(handleX + .035f, .48f), settings.trimColor);
            return panel;
        }

        static RectTransform Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>(); image.color = color; image.raycastTarget = false;
            return rect;
        }

        public void Show(float cover)
        {
            cover = Mathf.Clamp01(cover);
            float eased = Mathf.SmoothStep(0, 1, cover);
            if (boarding)
            {
                // Anchor movement covers any aspect ratio, without a fixed-pixel seam.
                float offset = (1 - eased) * .5f;
                left.anchorMin = new Vector2(-offset, 0); left.anchorMax = new Vector2(.5f - offset, 1);
                right.anchorMin = new Vector2(.5f + offset, 0); right.anchorMax = new Vector2(1 + offset, 1);
                return;
            }
            for (int i = 0; i < flakes.Length; i++)
            {
                float progress = Mathf.Clamp01((cover - (i % 8) * .045f) / .64f);
                var rect = flakes[i].rectTransform;
                var position = Vector2.Lerp(new Vector2(.5f, .5f), positions[i], .55f + .45f * progress);
                rect.anchorMin = rect.anchorMax = position;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = Vector2.one * sizes[i] * (.35f + progress);
                rect.localRotation = Quaternion.Euler(0, 0, rotations[i] + progress * 30);
                var color = settings.snowColor; color.a = progress * .85f;
                flakes[i].color = color;
            }
        }

        public float MaskAlpha(float cover) => boarding ? 0 : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, 1, cover));
        public void Release() { if (root) Object.Destroy(root); }
    }
}
