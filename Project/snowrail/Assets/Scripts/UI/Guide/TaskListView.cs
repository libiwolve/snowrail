using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>任务清单 View：只显示 Completed / Available，不判断玩法。</summary>
    public sealed class TaskListView : MonoBehaviour
    {
        [SerializeField] private float expandedHeight = 300f;
        [SerializeField] private float collapsedHeight = 36f;
        [SerializeField] private float width = 300f;
        [SerializeField] private Sprite windowSprite;
        [SerializeField] private Sprite titleSprite;
        [SerializeField] private Sprite scrollTrackSprite;
        [SerializeField] private Sprite scrollHandleSprite;

        private TaskListService service;
        private RectTransform panel, scrollRoot, viewport, content, toggle;
        private ScrollRect scrollRect;
        private Scrollbar scrollbar;
        private Text titleLabel, arrowLabel;
        private bool expanded = true;

        public void Bind(TaskListService taskService)
        {
            Unbind();
            service = taskService;
            EnsureUI();
            if (service != null) service.Changed += Refresh;
            SetExpanded(expanded);
            SetVisible(service != null);
            Refresh();
        }

        public void Unbind()
        {
            if (service != null) service.Changed -= Refresh;
            service = null;
            if (content != null)
                for (int i = content.childCount - 1; i >= 0; i--)
                    Destroy(content.GetChild(i).gameObject);
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        public void ToggleExpanded() => SetExpanded(!expanded);

        private void SetExpanded(bool value)
        {
            expanded = value;
            if (scrollRoot != null) scrollRoot.gameObject.SetActive(expanded);
            if (arrowLabel != null) arrowLabel.text = expanded ? "▾" : "▸";
            if (panel != null) panel.sizeDelta = new Vector2(width, expanded ? expandedHeight : collapsedHeight);
        }

        private void Refresh()
        {
            if (content == null || service == null) return;
            for (int i = content.childCount - 1; i >= 0; i--)
                Destroy(content.GetChild(i).gameObject);

            bool firstAvailable = true;
            foreach (var task in service.Tasks)
            {
                if (task.State == TaskState.Locked) continue;
                CreateRow(task, firstAvailable);
                if (task.State == TaskState.Available) firstAvailable = false;
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            UpdateScrollbar();
        }

        private void CreateRow(TaskRuntime task, bool firstAvailable)
        {
            var row = new GameObject("Task_" + task.Definition.id,
                typeof(RectTransform), typeof(LayoutElement), typeof(Image));
            row.transform.SetParent(content, false);
            var rt = (RectTransform)row.transform;
            rt.sizeDelta = new Vector2(0, 30);
            var layout = row.GetComponent<LayoutElement>();
            layout.minHeight = 30;
            layout.preferredHeight = 30;
            var bg = row.GetComponent<Image>();
            bg.color = new Color(.12f, .15f, .17f, .35f);
            bg.raycastTarget = false;

            var check = Text("Check", row.transform, task.State == TaskState.Completed ? "✓" : "");
            check.color = task.State == TaskState.Completed
                ? new Color(.55f, .58f, .56f)
                : new Color(.94f, .9f, .78f);
            check.fontSize = 21;
            var label = Text("Label", row.transform, task.Definition.text);
            label.color = task.State == TaskState.Completed
                ? new Color(.55f, .58f, .56f)
                : firstAvailable ? new Color(1f, .92f, .7f) : new Color(.9f, .88f, .8f);

            var checkRt = (RectTransform)check.transform;
            checkRt.anchorMin = checkRt.anchorMax = new Vector2(0, .5f);
            checkRt.anchoredPosition = new Vector2(14, 0);
            checkRt.sizeDelta = new Vector2(22, 26);
            var labelRt = (RectTransform)label.transform;
            labelRt.anchorMin = new Vector2(0, 0);
            labelRt.anchorMax = new Vector2(1, 1);
            labelRt.offsetMin = new Vector2(task.State == TaskState.Completed ? 36 : 12, 0);
            labelRt.offsetMax = new Vector2(-8, 0);
        }

        private Text Text(string name, Transform parent, string value)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 19;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private void UpdateScrollbar()
        {
            if (scrollbar == null || viewport == null || content == null) return;
            bool overflow = content.rect.height > viewport.rect.height + .5f;
            scrollbar.gameObject.SetActive(overflow);
            if (scrollRect != null) scrollRect.vertical = overflow;
        }

        private void EnsureUI()
        {
            panel = GetComponent<RectTransform>();
            if (panel == null) panel = gameObject.AddComponent<RectTransform>();
            panel.anchorMin = panel.anchorMax = new Vector2(1, 1);
            panel.pivot = new Vector2(1, 1);
            panel.anchoredPosition = new Vector2(-24, -180);
            panel.sizeDelta = new Vector2(width, expanded ? expandedHeight : collapsedHeight);
            var bg = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            bg.sprite = windowSprite;
            bg.type = Image.Type.Sliced;
            bg.color = windowSprite != null ? Color.white : new Color(.1f, .13f, .15f, .96f);
            bg.raycastTarget = true;
            transform.SetAsLastSibling();

            toggle = Child("ToggleTab", panel);
            toggle.anchorMin = new Vector2(0, 1);
            toggle.anchorMax = new Vector2(1, 1);
            toggle.pivot = new Vector2(.5f, 1);
            toggle.anchoredPosition = Vector2.zero;
            toggle.sizeDelta = new Vector2(0, collapsedHeight);
            var toggleBg = toggle.gameObject.AddComponent<Image>();
            toggleBg.sprite = titleSprite;
            toggleBg.type = Image.Type.Sliced;
            toggleBg.color = titleSprite != null ? Color.white : new Color(.18f, .22f, .24f, .98f);
            var button = toggle.gameObject.AddComponent<Button>();
            button.targetGraphic = toggleBg;
            button.onClick.AddListener(ToggleExpanded);

            arrowLabel = Text("Arrow", toggle, "▾");
            arrowLabel.fontSize = 28;
            var arrowRt = (RectTransform)arrowLabel.transform;
            arrowRt.anchorMin = arrowRt.anchorMax = new Vector2(0, .5f);
            arrowRt.anchoredPosition = new Vector2(12, 0);
            arrowRt.sizeDelta = new Vector2(30, 32);
            titleLabel = Text("Title", toggle, "任务");
            titleLabel.fontSize = 20;
            var titleRt = (RectTransform)titleLabel.transform;
            titleRt.anchorMin = new Vector2(0, 0);
            titleRt.anchorMax = new Vector2(1, 1);
            titleRt.offsetMin = new Vector2(42, 0);
            titleRt.offsetMax = new Vector2(-8, 0);

            scrollRoot = Child("ScrollView", panel);
            scrollRoot.anchorMin = new Vector2(0, 0);
            scrollRoot.anchorMax = new Vector2(1, 1);
            scrollRoot.offsetMin = new Vector2(8, 8);
            scrollRoot.offsetMax = new Vector2(-8, -collapsedHeight - 4);

            var viewportGo = Child("Viewport", scrollRoot);
            viewport = viewportGo;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-20, 0);
            viewport.gameObject.AddComponent<RectMask2D>();

            var contentGo = Child("Content", viewport);
            content = contentGo;
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0, 0);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 2;
            layout.padding = new RectOffset(2, 2, 2, 2);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollbarGo = Child("Scrollbar", scrollRoot);
            scrollbar = scrollbarGo.gameObject.AddComponent<Scrollbar>();
            var sbRt = scrollbarGo;
            sbRt.anchorMin = new Vector2(1, 0);
            sbRt.anchorMax = new Vector2(1, 1);
            sbRt.pivot = new Vector2(1, .5f);
            sbRt.anchoredPosition = Vector2.zero;
            sbRt.sizeDelta = new Vector2(16, 0);
            var sbBg = scrollbarGo.gameObject.AddComponent<Image>();
            sbBg.sprite = scrollTrackSprite;
            sbBg.type = Image.Type.Sliced;
            sbBg.color = scrollTrackSprite != null ? Color.white : new Color(.2f, .22f, .24f, .9f);
            var handle = Child("Handle", scrollbarGo);
            handle.anchorMin = new Vector2(0, 0);
            handle.anchorMax = new Vector2(1, 1);
            handle.offsetMin = new Vector2(2, 2);
            handle.offsetMax = new Vector2(-2, -2);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = scrollHandleSprite;
            handleImage.type = Image.Type.Sliced;
            handleImage.color = scrollHandleSprite != null ? Color.white : new Color(.55f, .58f, .55f, .95f);
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            scrollRect = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scrollRect.content = content;
            scrollRect.viewport = viewport;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.scrollSensitivity = 28f;
        }

        private static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private void OnDestroy() => Unbind();
    }
}
