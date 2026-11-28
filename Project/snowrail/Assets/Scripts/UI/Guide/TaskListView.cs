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

            scrollRect.content = content;
            scrollRect.viewport = viewport;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.verticalScrollbar = scrollbar;
            return true;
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
            rt.sizeDelta = new Vector2(0, 30);
            var layout = row.GetComponent<LayoutElement>();
            layout.minHeight = 30;
            layout.preferredHeight = 30;
            var bg = row.GetComponent<Image>();
            bg.color = new Color(.12f, .15f, .17f, .35f);
            bg.raycastTarget = false;

            var check = Text("Check", row.transform,
                task.State == TaskState.Completed ? "✓" : "");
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
