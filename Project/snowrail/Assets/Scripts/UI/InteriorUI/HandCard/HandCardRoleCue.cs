using Snowrail.Core;
using Snowrail.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    // A label on the existing hit proxy, never a second card or input target.
    [DisallowMultipleComponent]
    public sealed class HandCardRoleCue : MonoBehaviour
    {
        HandCardView view;
        Canvas layer;
        Image ribbon;
        Text label;
        Image[] edges;
        bool? temporary;
        string interactionHint;
        public void SetInteractionHint(string text)
        {
            if (interactionHint == text) return;
            interactionHint = text;
            temporary = null;
            LateUpdate();
        }

        public string Caption => label ? label.text : "";

        public void Bind(HandCardView cardView)
        {
            view = cardView;
            var root = new GameObject("手牌用途", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(transform, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            layer = root.GetComponent<Canvas>(); layer.overrideSorting = true;
            edges = new Image[4];
            edges[0] = Bar(rect, new Vector2(0,0), new Vector2(0,1), new Vector2(4,0));
            edges[1] = Bar(rect, new Vector2(1,0), new Vector2(1,1), new Vector2(4,0));
            edges[2] = Bar(rect, new Vector2(0,0), new Vector2(1,0), new Vector2(0,4));
            edges[3] = Bar(rect, new Vector2(0,1), new Vector2(1,1), new Vector2(0,4));
            ribbon = Bar(rect, new Vector2(0,1), new Vector2(1,1), new Vector2(0,34));
            ribbon.rectTransform.anchoredPosition = new Vector2(0,22);
            var go = new GameObject("用途文字", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(ribbon.transform, false);
            var textRect = (RectTransform)go.transform;
            textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            label = go.GetComponent<Text>(); label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 19; label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
            LateUpdate();
        }

        static Image Bar(RectTransform parent, Vector2 min, Vector2 max, Vector2 size)
        {
            var go = new GameObject("用途边饰", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min; rect.anchorMax = max; rect.sizeDelta = size;
            var image = go.GetComponent<Image>(); image.raycastTarget = false;
            return image;
        }

        void LateUpdate()
        {
            if (!view || !layer) return;
            bool show = view.Card != null && (view.IsDragging || !view.Background || view.Background.raycastTarget);
            layer.gameObject.SetActive(show);
            if (!show) return;
            layer.sortingOrder = view.IsDragging ? CardStageRenderer.ElevatedOrder + 1 : UISortingOrder.UILayer + 1;
            bool isTemporary = view.Card.Zone == CardZone.Temporary;
            if (temporary == isTemporary) return;
            temporary = isTemporary;
            label.text = !string.IsNullOrEmpty(interactionHint) ? interactionHint : isTemporary ? "临时行动 · 本次使用" :
                view.Card.Contents != null ? "右键打开 · 随身容器" :
                view.Card.Data?.Reading != null ? "右键阅读" : "持有手牌";
            label.color = isTemporary ? new Color(.16f,.12f,.06f) : new Color(.86f,.9f,.92f);
            ribbon.color = isTemporary ? new Color(.95f,.73f,.29f,.98f) : new Color(.16f,.23f,.27f,.95f);
            foreach (var edge in edges)
                edge.color = isTemporary ? new Color(1,.78f,.34f,.9f) : new Color(.57f,.67f,.71f,.35f);
        }
    }
}
