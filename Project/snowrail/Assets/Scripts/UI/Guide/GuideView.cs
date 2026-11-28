using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>纯表现壳：拖动教学用的黄色方框、箭头和气泡。</summary>
    public sealed class GuideView : MonoBehaviour
    {
        private RectTransform dragRoot, startFrame, endFrame, bubble;
        private GuideArrowGraphic arrow;
        private Text bodyLabel;
        private GuideDragView dragView;
        private GuideClickView clickView;
        private GuideMapMarkerView mapView;
        private Image maskTop, maskBottom, maskLeft, maskRight;
        private bool built;

        public event System.Action Closed;

        public void Show(GuideRuntime guide)
        {
            if (this == null || gameObject == null || guide == null) return;
            EnsureUI();
            gameObject.SetActive(true);
            if (guide.Entry != null && guide.Entry.presentation == GuidePresentation.Click)
            {
                dragView?.Unbind();
                mapView?.Unbind();
                clickView?.Bind(guide);
            }
            else if (guide.Entry != null && guide.Entry.presentation == GuidePresentation.MapMarker)
            {
                dragView?.Unbind();
                clickView?.Unbind();
                mapView?.Bind(guide);
            }
            else
            {
                clickView?.Unbind();
                mapView?.Unbind();
                if (bodyLabel != null) bodyLabel.text = guide.Entry != null ? guide.Entry.body : "";
                dragView?.Bind(guide);
            }
        }

        public void Hide()
        {
            if (this == null || gameObject == null) return;
            if (!gameObject.activeSelf) return;
            dragView?.Unbind();
            clickView?.Unbind();
            mapView?.Unbind();
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void EnsureUI()
        {
            if (built) return;
            built = true;

            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = UISortingOrder.FadeOverlay;

            // Guide 不挂在 UiRoot/EventUI 的 Canvas 下，避免被任何父 Canvas 的嵌套排序压住。
            var root = (RectTransform)transform;
            if (root.parent != null) transform.SetParent(null, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            var maskRoot = Child("Mask", root);
            maskRoot.anchorMin = Vector2.zero;
            maskRoot.anchorMax = Vector2.one;
            maskRoot.offsetMin = maskRoot.offsetMax = Vector2.zero;
            maskTop = Mask("Top", maskRoot);
            maskBottom = Mask("Bottom", maskRoot);
            maskLeft = Mask("Left", maskRoot);
            maskRight = Mask("Right", maskRoot);

            dragRoot = Child("GuideDragView", root);
            dragRoot.anchorMin = Vector2.zero;
            dragRoot.anchorMax = Vector2.one;
            dragRoot.offsetMin = dragRoot.offsetMax = Vector2.zero;

            startFrame = BorderFrame("StartZoneFrame", dragRoot);
            endFrame = BorderFrame("EndZoneFrame", dragRoot);

            var arrowGo = Child("Arrow", dragRoot);
            arrowGo.gameObject.AddComponent<CanvasRenderer>();
            arrow = arrowGo.gameObject.AddComponent<GuideArrowGraphic>();
            arrow.color = new Color(.98f, .82f, .35f, 1f);
            arrow.raycastTarget = false;
            arrowGo.gameObject.SetActive(false);

            bubble = Child("Bubble", dragRoot);
            var bubbleBg = bubble.gameObject.AddComponent<Image>();
            bubbleBg.color = new Color(.08f, .12f, .15f, .94f);
            bubbleBg.raycastTarget = false;
            bubble.sizeDelta = new Vector2(640, 96);

            var bodyGo = Child("Body", bubble);
            bodyLabel = bodyGo.gameObject.AddComponent<Text>();
            bodyLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bodyLabel.fontSize = 30;
            bodyLabel.fontStyle = FontStyle.Bold;
            bodyLabel.alignment = TextAnchor.MiddleCenter;
            bodyLabel.color = new Color(1f, .84f, .28f, 1f);
            bodyLabel.raycastTarget = false;
            var bodyRt = (RectTransform)bodyGo;
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(12, 8);
            bodyRt.offsetMax = new Vector2(-12, -8);

            dragView = dragRoot.gameObject.AddComponent<GuideDragView>();
            dragView.Configure(dragRoot, startFrame, endFrame, arrow, bubble,
                maskTop, maskBottom, maskLeft, maskRight);
            bubble.gameObject.SetActive(false);
            startFrame.gameObject.SetActive(false);
            endFrame.gameObject.SetActive(false);

            var clickRoot = Child("ClickGuideView", root);
            clickRoot.anchorMin = Vector2.zero;
            clickRoot.anchorMax = Vector2.one;
            clickRoot.offsetMin = clickRoot.offsetMax = Vector2.zero;
            var clickFrame = BorderFrame("ClickFrame", clickRoot);
            var clickBubble = Child("ClickBubble", clickRoot);
            var clickBg = clickBubble.gameObject.AddComponent<Image>();
            clickBg.color = new Color(.08f, .12f, .15f, .94f);
            clickBg.raycastTarget = false;
            clickBubble.sizeDelta = new Vector2(620, 96);
            var clickBodyGo = Child("Body", clickBubble);
            var clickBody = clickBodyGo.gameObject.AddComponent<Text>();
            clickBody.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            clickBody.fontSize = 30;
            clickBody.fontStyle = FontStyle.Bold;
            clickBody.alignment = TextAnchor.MiddleCenter;
            clickBody.color = new Color(1f, .84f, .28f, 1f);
            clickBody.raycastTarget = false;
            var clickBodyRt = (RectTransform)clickBodyGo;
            clickBodyRt.anchorMin = Vector2.zero;
            clickBodyRt.anchorMax = Vector2.one;
            clickBodyRt.offsetMin = new Vector2(12, 8);
            clickBodyRt.offsetMax = new Vector2(-12, -8);
            clickView = clickRoot.gameObject.AddComponent<GuideClickView>();
            clickView.Configure(clickRoot, clickFrame, clickBubble, clickBody);
            clickFrame.gameObject.SetActive(false);
            clickBubble.gameObject.SetActive(false);

            var mapRoot = Child("MapGuideView", root);
            mapRoot.anchorMin = Vector2.zero;
            mapRoot.anchorMax = Vector2.one;
            mapRoot.offsetMin = mapRoot.offsetMax = Vector2.zero;
            var mapBubble = Child("MapBubble", mapRoot);
            var mapBg = mapBubble.gameObject.AddComponent<Image>();
            mapBg.color = new Color(.08f, .12f, .15f, .94f);
            mapBg.raycastTarget = false;
            mapBubble.sizeDelta = new Vector2(620, 96);
            var mapBodyGo = Child("Body", mapBubble);
            var mapBody = mapBodyGo.gameObject.AddComponent<Text>();
            mapBody.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mapBody.fontSize = 30;
            mapBody.fontStyle = FontStyle.Bold;
            mapBody.alignment = TextAnchor.MiddleCenter;
            mapBody.color = new Color(1f, .84f, .28f, 1f);
            mapBody.raycastTarget = false;
            var mapBodyRt = (RectTransform)mapBodyGo;
            mapBodyRt.anchorMin = Vector2.zero;
            mapBodyRt.anchorMax = Vector2.one;
            mapBodyRt.offsetMin = new Vector2(12, 8);
            mapBodyRt.offsetMax = new Vector2(-12, -8);

            var mapArrowGo = Child("MapEdgeArrow", mapRoot);
            mapArrowGo.gameObject.AddComponent<CanvasRenderer>();
            var mapArrow = mapArrowGo.gameObject.AddComponent<GuideArrowGraphic>();
            mapArrow.color = new Color(1f, .84f, .28f, 1f);
            mapArrow.Segments = 2;
            mapArrow.ChevronWidth = 52f;
            mapArrow.ChevronHeight = 42f;
            mapArrow.Thickness = 16f;
            mapArrow.raycastTarget = false;
            mapArrowGo.sizeDelta = new Vector2(148, 48);
            mapArrowGo.gameObject.SetActive(false);

            mapView = mapRoot.gameObject.AddComponent<GuideMapMarkerView>();
            mapView.Configure(mapRoot, mapBubble, mapBody, mapArrow);
            mapBubble.gameObject.SetActive(false);
        }

        private RectTransform BorderFrame(string name, Transform parent)
        {
            var go = Child(name, parent);
            var border = DashedRectGraphic.Attach(go, new Color(1f, .78f, .2f, .95f));
            border.Dash = 10000f;
            border.Gap = 0f;
            border.Thickness = 9f;
            border.raycastTarget = false;
            go.gameObject.SetActive(false);
            return go;
        }

        private static Image Mask(string name, Transform parent)
        {
            var go = Child(name, parent);
            var image = go.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, .58f);
            image.raycastTarget = false;
            go.gameObject.SetActive(false);
            return image;
        }

        private static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
    }
}
