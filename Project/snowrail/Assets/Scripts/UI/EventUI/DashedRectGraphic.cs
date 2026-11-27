// =============================================================================
//  DashedRectGraphic.cs —— 虚线矩形边框（不用任何贴图，直接生成网格）
//  归属：UI（表现层）。给小牌桌的槽位画"卡牌形状的闪烁虚线框"。
//
//  ★ 为什么自己画：uGUI 没有虚线边框，用贴图又要多一张资源 + 九宫格调半天。
//    这里 OnPopulateMesh 里按 Dash/Gap 一段段吐四边形，尺寸随意缩放都不用换图。
//  ★ color 走 Graphic.color ⇒ 呼吸闪烁直接改 alpha 就行。
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class DashedRectGraphic : MaskableGraphic
    {
        [Tooltip("一段虚线的长度（像素）")]
        public float Dash = 11f;

        [Tooltip("虚线之间的空隙（像素）")]
        public float Gap = 7f;

        [Tooltip("线宽（像素）")]
        public float Thickness = 3f;

        [Tooltip("虚线整体偏移（像素）。动画里递增就能做出「虚线流动」的效果。")]
        public float Phase;

        /// <summary>角上留一点内缩，免得线宽被裁一半。</summary>
        private const float Inset = 2f;

        /// <summary>
        /// 在一个只有 RectTransform 的节点上挂虚线框。
        /// ★ 必须先手动补 CanvasRenderer：<see cref="EventCardVisual.Child"/> 新建的节点只有 RectTransform，
        ///   少了它 RectMask2D 裁剪时会抛 MissingComponentException（每秒刷屏）。
        /// </summary>
        public static DashedRectGraphic Attach(RectTransform rt, Color color)
        {
            if (rt.GetComponent<CanvasRenderer>() == null) rt.gameObject.AddComponent<CanvasRenderer>();

            var graphic = rt.gameObject.AddComponent<DashedRectGraphic>();
            graphic.color = color;
            graphic.raycastTarget = false;
            return graphic;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect r = GetPixelAdjustedRect();
            float x0 = r.xMin + Inset;
            float x1 = r.xMax - Inset;
            float y0 = r.yMin + Inset;
            float y1 = r.yMax - Inset;
            if (x1 <= x0 || y1 <= y0) return;

            AddDashedLine(vh, new Vector2(x0, y1), new Vector2(x1, y1));   // 上
            AddDashedLine(vh, new Vector2(x1, y1), new Vector2(x1, y0));   // 右
            AddDashedLine(vh, new Vector2(x1, y0), new Vector2(x0, y0));   // 下
            AddDashedLine(vh, new Vector2(x0, y0), new Vector2(x0, y1));   // 左
        }

        private void AddDashedLine(VertexHelper vh, Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            if (length <= 0.001f) return;

            Vector2 dir = delta / length;
            Vector2 half = new Vector2(-dir.y, dir.x) * (Thickness * 0.5f);

            float step = Mathf.Max(1f, Dash + Gap);

            // ★ Phase：整条虚线沿着边框整体偏移，配合每帧递增就是"蚂蚁线"流动。
            //   起点往负方向挪一个 step 以内，保证边缘不出现断口。
            float start = Mathf.Repeat(Phase, step);
            for (float d = -start; d < length; d += step)
            {
                float s = Mathf.Max(d, 0f);
                float e = Mathf.Min(d + Dash, length);
                if (e <= s) continue;

                Vector2 a = from + dir * s;
                Vector2 b = from + dir * e;
                AddQuad(vh, a - half, a + half, b + half, b - half);
            }
        }

        private void AddQuad(VertexHelper vh, Vector2 v0, Vector2 v1, Vector2 v2, Vector2 v3)
        {
            int i = vh.currentVertCount;

            var vert = UIVertex.simpleVert;
            vert.color = color;
            vert.uv0 = Vector2.zero;

            vert.position = v0; vh.AddVert(vert);
            vert.position = v1; vh.AddVert(vert);
            vert.position = v2; vh.AddVert(vert);
            vert.position = v3; vh.AddVert(vert);

            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
