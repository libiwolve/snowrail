using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Intro
{
    /// <summary>
    /// 给 UI Image 加一层**水平 alpha 蒙版**：屏幕中心 1，向两侧按 sin 衰减，**到屏幕端点降为 0**。
    /// <para>
    /// 做法是把 Image 的四顶点网格按宽度切成 <see cref="segments"/> 段，逐段写顶点 alpha，
    /// 插值后就是平滑渐变。不用自定义 shader，URP/内置管线都能用。
    /// </para>
    /// <para>
    /// 断点以**屏幕**为基准（不是贴图宽度）：<see cref="breakpointInset"/> = 0 时正好在屏幕左右端点淡完；
    /// &gt; 0 提前淡完（线更短）；&lt; 0 允许线条延伸到屏幕外再淡完。
    /// 若最终断点算出来 ≤ 0，则整条 alpha 视为 0（不可见）。
    /// </para>
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    [AddComponentMenu("Snowrail/开场/水平 alpha 蒙版 (HorizontalAlphaFade)")]
    public sealed class HorizontalAlphaFade : BaseMeshEffect
    {
        [Tooltip("断点相对屏幕端点的内缩量（UI 单位）。0 = 正好在屏幕端点淡完；>0 提前；<0 延后（线伸出屏幕再淡）。")]
        public float breakpointInset = 0f;

        [Tooltip("横向切分段数；越大越平滑，48 已经足够。")]
        [Range(4, 128)]
        public int segments = 48;

        public override void ModifyMesh(VertexHelper vh)
        {
            var graphic = GetComponent<Graphic>();
            if (graphic == null) return;

            Rect rect = graphic.rectTransform.rect;
            Color color = graphic.color;

            vh.Clear();

            int count = Mathf.Max(4, segments);
            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)count;
                float x = Mathf.Lerp(rect.xMin, rect.xMax, t);

                Color c = color;
                c.a *= MaskAt(t);

                AddVertex(vh, new Vector3(x, rect.yMin), new Vector2(t, 0f), c);
                AddVertex(vh, new Vector3(x, rect.yMax), new Vector2(t, 1f), c);
            }

            for (int i = 0; i < count; i++)
            {
                int b = i * 2;
                vh.AddTriangle(b, b + 2, b + 1);
                vh.AddTriangle(b + 1, b + 2, b + 3);
            }
        }

        /// <summary>t∈[0,1]（左→右）处的 alpha 倍率。</summary>
        private float MaskAt(float t)
        {
            float breakpoint = Breakpoint();
            if (breakpoint <= 0.001f) return 0f;      // 断点 ≤ 0 ⇒ 整条视为 0

            Rect rect = GetComponent<Graphic>().rectTransform.rect;
            float distance = Mathf.Abs(t - 0.5f) * rect.width;   // 离屏幕中心的水平距离

            float k = Mathf.Clamp01(distance / breakpoint);
            return Mathf.Sin((1f - k) * Mathf.PI * 0.5f);         // k=0 → 1，k=1 → 0
        }

        /// <summary>断点距屏幕中心的距离（UI 单位）= 屏幕半宽 − 内缩量。</summary>
        private float Breakpoint()
        {
            float halfScreen = 0f;

            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.rootCanvas != null)
            {
                var canvasRect = canvas.rootCanvas.transform as RectTransform;
                if (canvasRect != null) halfScreen = canvasRect.rect.width * 0.5f;
            }

            if (halfScreen <= 0.001f)   // 拿不到画布（编辑器未运行）时退回自身宽度
            {
                var graphic = GetComponent<Graphic>();
                if (graphic != null) halfScreen = graphic.rectTransform.rect.width * 0.5f;
            }

            return halfScreen - breakpointInset;
        }

        private static void AddVertex(VertexHelper vh, Vector3 position, Vector2 uv, Color color)
        {
            vh.AddVert(new UIVertex
            {
                position = position,
                normal = Vector3.back,
                tangent = new Vector4(1f, 0f, 0f, -1f),
                uv0 = uv,
                uv1 = Vector2.zero,
                color = color,
            });
        }

        private void Refresh()
        {
            var graphic = GetComponent<Graphic>();
            if (graphic != null) graphic.SetVerticesDirty();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            Refresh();
        }
#endif
    }
}
