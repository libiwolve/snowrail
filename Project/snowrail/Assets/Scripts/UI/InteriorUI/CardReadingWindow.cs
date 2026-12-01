using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>Read-only modal on the existing scene canvas; no inventory or map-knowledge mutation.</summary>
    public sealed class CardReadingWindow : MonoBehaviour
    {
        static CardReadingWindow current;
        const string PauseReason = "card-reading";
        CardInstance card;
        string owner;
        int openedFrame;
        public static bool IsOpen => current != null && current.isActiveAndEnabled;
        public static CardInstance OpenCard => current ? current.card : null;
        public static void CloseCurrent() { if (current) current.Close(); }

        public static bool Show(CardInstance instance, Canvas canvas)
        {
            var profile = instance?.Data?.Reading;
            if (!profile || !profile.Page || !canvas || instance.IsFaceDown) return false;
            return Open(profile, canvas, instance);
        }

        // A mounted train chart reads the same authored page without creating an inventory card.
        public static bool Show(CardReadingProfile profile, Canvas canvas)
        {
            if (!profile || !profile.Page || !canvas) return false;
            return Open(profile, canvas, null);
        }

        static bool Open(CardReadingProfile profile, Canvas canvas, CardInstance instance)
        {
            CloseCurrent();
            var root = Rect("卡牌阅读", canvas.rootCanvas.transform);
            Stretch(root);
            var layer = root.gameObject.AddComponent<Canvas>();
            layer.overrideSorting = true; layer.sortingOrder = UISortingOrder.CardReading;
            root.gameObject.AddComponent<GraphicRaycaster>();
            current = root.gameObject.AddComponent<CardReadingWindow>();
            current.card = instance;
            current.openedFrame = Time.frameCount;
            current.owner = GameManager.Instance?.State?.ControlledCharacterId;
            current.Build(profile);
            GameManager.Instance?.SetTimePause(true, PauseReason);
            CursorController.RequestFree(current);
            return true;
        }

        void Build(CardReadingProfile profile)
        {
            var shade = Rect("半透明黑幕", transform); Stretch(shade);
            shade.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .72f);
            shade.gameObject.AddComponent<Button>().onClick.AddListener(Close);

            var panel = Rect("阅读面板", transform);
            panel.anchorMin = new Vector2(.10f, .06f); panel.anchorMax = new Vector2(.90f, .94f);
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            panel.gameObject.AddComponent<Image>().color = new Color(.12f, .16f, .16f, .98f);
            var title = Label("标题", panel, 26);
            title.rectTransform.anchorMin = new Vector2(0, 1); title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(22, -54); title.rectTransform.offsetMax = new Vector2(-200, -8);
            title.text = string.IsNullOrEmpty(profile.Title) ? card?.DisplayName ?? "线路图" : profile.Title;

            var close = Rect("关闭", panel);
            close.anchorMin = close.anchorMax = close.pivot = Vector2.one;
            close.sizeDelta = new Vector2(150, 40); close.anchoredPosition = new Vector2(-12, -10);
            close.gameObject.AddComponent<Image>().color = new Color(.29f, .34f, .33f);
            close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            var closeText = Label("文字", close, 20); Stretch(closeText.rectTransform);
            closeText.alignment = TextAnchor.MiddleCenter; closeText.text = "收起 · Esc";

            var viewport = Rect("阅读区域", panel); Stretch(viewport);
            viewport.offsetMin = new Vector2(18, 76); viewport.offsetMax = new Vector2(-18, -62);
            viewport.gameObject.AddComponent<Image>().color = new Color(.075f, .10f, .10f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var page = Rect("页面", viewport);
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(.5f, .5f);
            var image = page.gameObject.AddComponent<RawImage>(); image.texture = profile.Page; image.raycastTarget = false;
            var pan = viewport.gameObject.AddComponent<CardReadingPanZoom>();
            pan.Configure(page, profile.Page.width / (float)profile.Page.height, profile.MaximumZoom, profile.FitWidthOnOpen);

            var footer = Label("阅读提示", panel, 18);
            footer.rectTransform.anchorMin = Vector2.zero; footer.rectTransform.anchorMax = new Vector2(1, 0);
            footer.rectTransform.offsetMin = new Vector2(22, 8); footer.rectTransform.offsetMax = new Vector2(-22, 68);
            footer.text = profile.Caption + "\n滚轮放大 · 按住左键拖动 · 右键或点击黑幕收起";
        }

        void Update()
        {
            if (Time.frameCount == openedFrame) return;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonUp(1) || Services.Director?.IsTransitioning == true)
                Close();
            else if (card != null && Services.Hand != null && !string.IsNullOrEmpty(owner) &&
                Services.Hand.GetHandList(owner)?.Contains(card) != true) Close();
        }
        public void Close()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
        void OnDisable()
        {
            if (current != this) return;
            GameManager.Instance?.SetTimePause(false, PauseReason);
            CursorController.ReleaseFree(this);
            current = null;
        }
        static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); return rect;
        }
        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        static Text Label(string name, Transform parent, int size)
        {
            var label = Rect(name, parent).gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize = size;
            label.color = new Color(.94f, .91f, .81f); label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false; return label;
        }
    }
}
