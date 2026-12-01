using System.Collections.Generic;
using System.Linq;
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
        private GuideArrowGraphic edgeArrow;
        private ExpeditionBoardWalk walk;
        private ExpeditionWalkSurface surface;
        private GuideRuntime guide;
        private Vector2Int target;
        private bool hasTarget;
        private List<Vector2Int> guidePath;

        public void Configure(RectTransform root, RectTransform bubble, Text body,
            GuideArrowGraphic edgeArrow)
        {
            this.root = root;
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
            RefreshGuideRoute();
            walk.CellSettled += OnCellSettled;
            if (bubble != null) bubble.gameObject.SetActive(true);
            PlaceBubble();
        }

        public void Unbind()
        {
            if (walk != null) walk.CellSettled -= OnCellSettled;
            if (surface != null)
            {
                surface.ClearGuideCell();
                surface.ClearGuideRoute();
            }
            walk = null;
            surface = null;
            guide = null;
            hasTarget = false;
            guidePath = null;
            if (bubble != null) bubble.gameObject.SetActive(false);
            if (edgeArrow != null) edgeArrow.gameObject.SetActive(false);
        }

        private void LateUpdate() => PlaceBubble();

        private void OnCellSettled(Vector2Int cell)
        {
            if (guide == null || !hasTarget) return;
            if (cell == target)
            {
                guide.Close();
                return;
            }
            RefreshGuideRoute();
        }

        private void RefreshGuideRoute()
        {
            if (walk == null || walk.Grid == null || surface == null || !hasTarget) return;
            var path = walk.Grid.Path(walk.CurrentCell, target,
                c => walk.KnownCells.Contains(c));
            // The guide is allowed to point at a destination outside the
            // currently known fog. If the known-cell route is unavailable,
            // fall back to the full walkable graph so the 3D guide still
            // shows the physical direction instead of only an edge arrow.
            if (path == null || path.Count < 2)
                path = walk.Grid.Path(walk.CurrentCell, target, _ => true);
            if ((path == null || path.Count < 2) &&
                walk.Grid.Cells.ContainsKey(walk.CurrentCell) &&
                walk.Grid.Cells.ContainsKey(target))
            {
                path = new List<Vector2Int> { walk.CurrentCell, target };
            }

            if (path != null && path.Count >= 2)
            {
                // Grid.Path returns the cells after the start cell. The 3D
                // route must begin at the player's actual cell.
                var route = new List<Vector2Int>(path.Count + 1);
                if (path[0] != walk.CurrentCell) route.Add(walk.CurrentCell);
                route.AddRange(path);
                guidePath = route;
            }
            else
            {
                guidePath = null;
            }
            if (guidePath != null)
            {
                surface.ShowGuideRoute(guidePath);
            }
            else
            {
                surface.ClearGuideRoute();
            }
        }

        private void PlaceBubble()
        {
            if (guide == null || !hasTarget || bubble == null || surface == null) return;
            var camera = Camera.main;
            if (camera == null || !surface.TryGetCellCentre(target, out var world)) return;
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
                Vector2 pos = ClampBubble(local + new Vector2(0, 96));
                bubble.anchoredPosition = pos;
                return;
            }

            if (guidePath != null)
            {
                if (edgeArrow != null) edgeArrow.gameObject.SetActive(false);
                bubble.anchoredPosition = ClampBubble(local + new Vector2(0, 96));
                return;
            }

            Vector2 dir = (Vector2)local - root.rect.center;
            if (screen.z <= 0f) dir = -dir;
            if (dir.sqrMagnitude < .001f) dir = Vector2.up;
            Vector2 edge = EdgePoint(root.rect, dir, 50f);
            if (edgeArrow != null)
            {
                edgeArrow.gameObject.SetActive(true);
                edgeArrow.rectTransform.anchoredPosition = edge;
                edgeArrow.rectTransform.sizeDelta = new Vector2(148, 48);
                edgeArrow.rectTransform.localRotation =
                    Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                edgeArrow.SetVerticesDirty();
            }
            bubble.anchoredPosition = ClampBubble(edge - dir.normalized * 80f);
        }

        private Vector2 ClampBubble(Vector2 pos)
        {
            float halfW = bubble.rect.width * .5f;
            float halfH = bubble.rect.height * .5f;
            pos.x = Mathf.Clamp(pos.x, root.rect.xMin + halfW + 16f, root.rect.xMax - halfW - 16f);
            pos.y = Mathf.Clamp(pos.y, root.rect.yMin + halfH + 16f, root.rect.yMax - halfH - 16f);
            return pos;
        }

        private static Vector2 EdgePoint(Rect rect, Vector2 dir, float margin)
        {
            Vector2 n = dir.normalized;
            float x = Mathf.Abs(n.x) > .0001f ? (rect.width * .5f - margin) / Mathf.Abs(n.x) : float.PositiveInfinity;
            float y = Mathf.Abs(n.y) > .0001f ? (rect.height * .5f - margin) / Mathf.Abs(n.y) : float.PositiveInfinity;
            return rect.center + n * Mathf.Min(x, y);
        }
    }
}
