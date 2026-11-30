using Snowrail.Facilities;
using Snowrail.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>3D 世界目标指引：屏幕框、边缘箭头和气泡。</summary>
    public sealed class GuideWorldMarkerView : MonoBehaviour
    {
        private RectTransform root, frame, bubble;
        private Text body;
        private GuideArrowGraphic edgeArrow;
        private GuideRuntime guide;
        private Transform target;

        public void Configure(RectTransform root, RectTransform frame, RectTransform bubble,
            Text body, GuideArrowGraphic edgeArrow)
        {
            this.root = root;
            this.frame = frame;
            this.bubble = bubble;
            this.body = body;
            this.edgeArrow = edgeArrow;
        }

        public void Bind(GuideRuntime runtime)
        {
            Unbind();
            guide = runtime;
            if (guide == null || guide.Entry == null) return;
            if (body != null) body.text = guide.Entry.body;
            target = guide.WorldTarget != null ? guide.WorldTarget : ResolveTarget(guide.Entry.worldTarget);
            if (target == null) return;
            if (bubble != null) bubble.gameObject.SetActive(true);
            if (frame != null) frame.gameObject.SetActive(true);
            Refresh();
        }

        public void Unbind()
        {
            guide = null;
            target = null;
            if (frame != null) frame.gameObject.SetActive(false);
            if (bubble != null) bubble.gameObject.SetActive(false);
            if (edgeArrow != null) edgeArrow.gameObject.SetActive(false);
        }

        private void LateUpdate() => Refresh();

        private static Transform ResolveTarget(GuideWorldTarget kind)
        {
            switch (kind)
            {
                case GuideWorldTarget.Warehouse:
                    var warehouse = FindObjectOfType<WarehouseInteractable>(true);
                    return warehouse != null ? warehouse.transform : null;
                case GuideWorldTarget.Stove:
                    var stove = FindObjectOfType<StoveInteractable>(true);
                    return stove != null ? stove.transform : null;
                case GuideWorldTarget.SandboxTable:
                    var table = FindObjectOfType<SandboxTableInteractable>(true);
                    return table != null ? table.transform : null;
                case GuideWorldTarget.SandboxDoor:
                    var door = FindObjectOfType<SandboxDoorInteractable>(true);
                    return door != null ? door.transform : null;
                default:
                    return null;
            }
        }

        private void Refresh()
        {
            if (guide == null || target == null || bubble == null) return;
            var camera = Camera.main;
            if (camera == null) return;
            Vector3 world = target.position;
            var renderer = target.GetComponentInChildren<Renderer>();
            if (renderer != null) world = renderer.bounds.center;
            Vector3 screen = camera.WorldToScreenPoint(world);

            var canvas = root != null ? root.GetComponentInParent<Canvas>() : null;
            var uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    root, screen, uiCamera, out var local)) return;

            bool onScreen = screen.z > 0f &&
                screen.x >= 0f && screen.x <= Screen.width &&
                screen.y >= 0f && screen.y <= Screen.height;
            if (onScreen)
            {
                if (edgeArrow != null) edgeArrow.gameObject.SetActive(false);
                if (frame != null)
                {
                    frame.gameObject.SetActive(true);
                    frame.anchorMin = frame.anchorMax = new Vector2(.5f, .5f);
                    frame.pivot = new Vector2(.5f, .5f);
                    frame.anchoredPosition = local;
                    frame.sizeDelta = new Vector2(180f, 140f);
                }
                SetBubble(local + new Vector2(0, 110));
                return;
            }

            if (frame != null) frame.gameObject.SetActive(false);
            Vector2 dir = (Vector2)local - root.rect.center;
            if (screen.z <= 0f) dir = -dir;
            if (dir.sqrMagnitude < .001f) dir = Vector2.up;
            Vector2 edge = EdgePoint(root.rect, dir, 50f);
            if (edgeArrow != null)
            {
                edgeArrow.gameObject.SetActive(true);
                edgeArrow.rectTransform.anchoredPosition = edge;
                edgeArrow.rectTransform.localRotation =
                    Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                edgeArrow.SetVerticesDirty();
            }
            SetBubble(edge - dir.normalized * 80f);
        }

        private void SetBubble(Vector2 pos)
        {
            float halfW = bubble.rect.width * .5f;
            float halfH = bubble.rect.height * .5f;
            pos.x = Mathf.Clamp(pos.x, root.rect.xMin + halfW + 16f, root.rect.xMax - halfW - 16f);
            pos.y = Mathf.Clamp(pos.y, root.rect.yMin + halfH + 16f, root.rect.yMax - halfH - 16f);
            bubble.anchoredPosition = pos;
        }

        private static Vector2 EdgePoint(Rect rect, Vector2 dir, float margin)
        {
            Vector2 n = dir.normalized;
            float x = Mathf.Abs(n.x) > .0001f
                ? (rect.width * .5f - margin) / Mathf.Abs(n.x) : float.PositiveInfinity;
            float y = Mathf.Abs(n.y) > .0001f
                ? (rect.height * .5f - margin) / Mathf.Abs(n.y) : float.PositiveInfinity;
            return rect.center + n * Mathf.Min(x, y);
        }
    }
}
