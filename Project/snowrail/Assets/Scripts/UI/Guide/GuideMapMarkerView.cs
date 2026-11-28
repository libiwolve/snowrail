using Snowrail.Exploration;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>地图目标指引：高亮目标格，并在到达后完成。</summary>
    public sealed class GuideMapMarkerView : MonoBehaviour
    {
        private RectTransform root, bubble;
        private Text body;
        private ExpeditionBoardWalk walk;
        private ExpeditionWalkSurface surface;
        private GuideRuntime guide;
        private Vector2Int target;
        private bool hasTarget;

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

            walk = FindObjectOfType<ExpeditionBoardWalk>(true);
            surface = walk != null ? walk.Surface : null;
            if (walk == null || walk.Grid == null) return;

            if (guide.Entry.mapTarget == GuideMapTarget.AdjacentRight)
            {
                target = walk.CurrentCell + Vector2Int.right;
                hasTarget = walk.Grid.Cells.ContainsKey(target);
            }
            else
            {
                hasTarget = walk.TryGetNodeCell(guide.Entry.nodeId, out target);
            }

            if (!hasTarget) return;
            if (surface != null) surface.ShowGuideCell(target);
            walk.CellSettled += OnCellSettled;
            if (bubble != null) bubble.gameObject.SetActive(true);
            PlaceBubble();
        }

        public void Unbind()
        {
            if (walk != null) walk.CellSettled -= OnCellSettled;
            if (surface != null) surface.ClearGuideCell();
            walk = null;
            surface = null;
            guide = null;
            hasTarget = false;
            if (bubble != null) bubble.gameObject.SetActive(false);
        }

        private void LateUpdate() => PlaceBubble();

        private void OnCellSettled(Vector2Int cell)
        {
            if (guide == null || !hasTarget || cell != target) return;
            guide.Close();
        }

        private void PlaceBubble()
        {
            if (guide == null || !hasTarget || bubble == null || surface == null) return;
            var camera = Camera.main;
            if (camera == null || !surface.TryGetCellCentre(target, out var world)) return;
            Vector3 screen = camera.WorldToScreenPoint(world);
            if (screen.z <= 0f) return;

            var canvas = root != null ? root.GetComponentInParent<Canvas>() : null;
            var uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    root, screen, uiCamera, out var local)) return;

            float halfW = bubble.rect.width * .5f;
            float halfH = bubble.rect.height * .5f;
            Vector2 pos = local + new Vector2(0, 96);
            pos.x = Mathf.Clamp(pos.x, root.rect.xMin + halfW + 16f, root.rect.xMax - halfW - 16f);
            pos.y = Mathf.Clamp(pos.y, root.rect.yMin + halfH + 16f, root.rect.yMax - halfH - 16f);
            bubble.anchoredPosition = pos;
        }
    }
}
