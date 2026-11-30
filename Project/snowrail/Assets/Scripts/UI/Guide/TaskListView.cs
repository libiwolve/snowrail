using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>任务清单 View：只显示 Completed / Available，不判断玩法。</summary>
    public sealed class TaskListView : MonoBehaviour
    {
        [SerializeField] private float expandedHeight = 360f;
        [SerializeField] private float collapsedHeight = 56f;
        [SerializeField] private float width = 360f;

        [Header("字号 / 行高（2026-11-29 整体放大）")]
        [Tooltip("标题字号（入口那一行 '任务'）。")]
        [SerializeField] private int titleFontSize = 26;
        [Tooltip("展开/收起箭头的字号。")]
        [SerializeField] private int arrowFontSize = 40;
        [Tooltip("任务文本字号。")]
        [SerializeField] private int rowFontSize = 24;
        [Tooltip("勾选符字号。")]
        [SerializeField] private int checkFontSize = 26;
        [Tooltip("单行高度。变大时要和字号一起调，否则文字会被裁。")]
        [SerializeField] private float rowHeight = 38f;
        [Tooltip("展开/收起箭头的方框边长。")]
        [SerializeField] private float arrowBoxSize = 48f;
        [Tooltip("任务行距标题行的空隙。")]
        [SerializeField] private float headerGap = 8f;

        public RectTransform ToggleRect => toggle;
        public Button ToggleButton => toggleButton;
        [SerializeField] private RectTransform panel;
        [SerializeField] private RectTransform toggle;
        [SerializeField] private Button toggleButton;
        [SerializeField] private RectTransform scrollRoot;
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform content;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private Scrollbar scrollbar;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text arrowLabel;

        private TaskListService service;
        private bool expanded = true;

        public void Bind(TaskListService taskService)
        {
            Unbind();
            service = taskService;
            if (!ResolveRefs()) return;
            if (service != null) service.Changed += Refresh;
            SetExpanded(expanded);
            SetVisible(service != null);
            Refresh();
        }

        public void Unbind()
        {
            if (service != null) service.Changed -= Refresh;
            service = null;
            ClearRows();
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        public void ToggleExpanded() => SetExpanded(!expanded);

        private bool ResolveRefs()
        {
            if (panel == null) panel = transform as RectTransform;
            if (toggleButton != null)
            {
                toggleButton.onClick.RemoveListener(ToggleExpanded);
                toggleButton.onClick.AddListener(ToggleExpanded);
            }

            if (panel == null || toggle == null || scrollRoot == null ||
                viewport == null || content == null || scrollRect == null ||
                scrollbar == null)
            {
                Debug.LogError("[任务] TaskUI Prefab 节点不完整。", this);
                return false;
            }

            ApplyTabLayout();

            scrollRect.content = content;
            scrollRect.viewport = viewport;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.verticalScrollbar = scrollbar;
            return true;
        }

        /// <summary>
        /// 标题行（tab）的布局全部按 <see cref="collapsedHeight"/> 现算，不依赖预制体里手摆的锚点。
        /// ★ 以前 Title 是「整个面板高度拉伸居中」、ScrollView 只缩进 24，
        ///   所以一调大 tab 就会出现「任务两个字压在第一行上、箭头压住标题」。
        /// </summary>
        private void ApplyTabLayout()
        {
            float tab = collapsedHeight;

            // ① tab 本体：贴顶，高度 = collapsedHeight
            if (toggle != null)
            {
                toggle.anchorMin = new Vector2(0f, 1f);
                toggle.anchorMax = new Vector2(1f, 1f);
                toggle.pivot = new Vector2(0.5f, 1f);
                toggle.sizeDelta = new Vector2(0f, tab);
                toggle.anchoredPosition = Vector2.zero;
            }

            // ② 箭头：tab 内左侧垂直居中
            if (arrowLabel != null)
            {
                var rt = (RectTransform)arrowLabel.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(arrowBoxSize, arrowBoxSize);
                rt.anchoredPosition = new Vector2(12f + arrowBoxSize * 0.5f, -tab * 0.5f);
                arrowLabel.fontSize = arrowFontSize;
                arrowLabel.alignment = TextAnchor.MiddleCenter;
            }

            // ③ 标题：也只在 tab 这一行里，左边给箭头让位
            if (titleLabel != null)
            {
                var rt = (RectTransform)titleLabel.transform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.offsetMin = new Vector2(12f + arrowBoxSize + 8f, -tab);
                rt.offsetMax = new Vector2(-12f, 0f);
                titleLabel.fontSize = titleFontSize;
                titleLabel.alignment = TextAnchor.MiddleLeft;
            }

            // ④ 滚动区：顶边让开 tab，不再和标题行重叠
            if (scrollRoot != null)
            {
                scrollRoot.anchorMin = Vector2.zero;
                scrollRoot.anchorMax = Vector2.one;
                scrollRoot.pivot = new Vector2(0.5f, 0.5f);
                scrollRoot.offsetMin = new Vector2(8f, 16f);
                scrollRoot.offsetMax = new Vector2(-8f, -(tab + headerGap));
            }
        }

        private void SetExpanded(bool value)
        {
            expanded = value;
            if (scrollRoot != null) scrollRoot.gameObject.SetActive(expanded);
            if (arrowLabel != null) arrowLabel.text = expanded ? "▾" : "▸";
            if (panel != null)
                panel.sizeDelta = new Vector2(width, expanded ? expandedHeight : collapsedHeight);
        }

        private void Refresh()
        {
            if (content == null || service == null) return;
            ClearRows();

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

        private void ClearRows()
        {
            if (content == null) return;
            for (int i = content.childCount - 1; i >= 0; i--)
                Destroy(content.GetChild(i).gameObject);
        }

        private void CreateRow(TaskRuntime task, bool firstAvailable)
        {
            var row = new GameObject("Task_" + task.Definition.id,
                typeof(RectTransform), typeof(LayoutElement), typeof(Image));
            row.transform.SetParent(content, false);
            var rt = (RectTransform)row.transform;
            rt.sizeDelta = new Vector2(0, rowHeight);
            var layout = row.GetComponent<LayoutElement>();
            layout.minHeight = rowHeight;
            layout.preferredHeight = rowHeight;
            var bg = row.GetComponent<Image>();
            bg.color = new Color(.12f, .15f, .17f, .35f);
            bg.raycastTarget = false;

            var check = Text("Check", row.transform,
                task.State == TaskState.Completed ? "✓" : "");
            check.color = task.State == TaskState.Completed
                ? new Color(.55f, .58f, .56f)
                : new Color(.94f, .9f, .78f);
            check.fontSize = checkFontSize;
            var label = Text("Label", row.transform, task.Definition.text);
            label.fontSize = rowFontSize;
            label.color = task.State == TaskState.Completed
                ? new Color(.55f, .58f, .56f)
                : firstAvailable ? new Color(1f, .92f, .7f) : new Color(.9f, .88f, .8f);

            var checkRt = (RectTransform)check.transform;
            checkRt.anchorMin = checkRt.anchorMax = new Vector2(0, .5f);
            checkRt.anchoredPosition = new Vector2(16, 0);
            checkRt.sizeDelta = new Vector2(26, rowHeight - 6f);
            var labelRt = (RectTransform)label.transform;
            labelRt.anchorMin = new Vector2(0, 0);
            labelRt.anchorMax = new Vector2(1, 1);
            labelRt.offsetMin = new Vector2(task.State == TaskState.Completed ? 46 : 16, 0);
            labelRt.offsetMax = new Vector2(-12, 0);
        }

        private static Text Text(string name, Transform parent, string value)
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

        private void OnDestroy() => Unbind();
    }
}
