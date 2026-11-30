using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>画一串横向排列的 >>> 箭头，避免直接使用文字字符。</summary>
    public sealed class GuideArrowGraphic : MaskableGraphic
    {
        [Min(1)] public int Segments = 6;
        [Min(1)] public float ChevronWidth = 32f;
        [Min(1)] public float ChevronHeight = 28f;
        [Min(1)] public float Thickness = 10f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 1f || r.height <= 1f) return;

            float step = r.width / Segments;
            float halfW = Mathf.Min(ChevronWidth, step * .55f) * .5f;
            float halfH = Mathf.Min(ChevronHeight, r.height * .8f) * .5f;

            for (int i = 0; i < Segments; i++)
            {
                float cx = r.xMin + step * (i + .5f);
                Vector2 tip = new Vector2(cx + halfW, 0f);
                Vector2 top = new Vector2(cx - halfW, halfH);
                Vector2 bottom = new Vector2(cx - halfW, -halfH);
                AddStroke(vh, top, tip);
                AddStroke(vh, bottom, tip);
            }
        }

        private void AddStroke(VertexHelper vh, Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            if (length <= .001f) return;
            Vector2 dir = delta / length;
            Vector2 half = new Vector2(-dir.y, dir.x) * (Thickness * .5f);
            AddQuad(vh, from - half, from + half, to + half, to - half);
        }

        private void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            int i = vh.currentVertCount;
            var vert = UIVertex.simpleVert;
            vert.color = color;
            vert.uv0 = Vector2.zero;
            vert.position = a; vh.AddVert(vert);
            vert.position = b; vh.AddVert(vert);
            vert.position = c; vh.AddVert(vert);
            vert.position = d; vh.AddVert(vert);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
