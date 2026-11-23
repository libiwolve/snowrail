using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    // Soft geometry, not a full-screen bloom or a fake reward particle system.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RewardHaloGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            vh.AddVert(r.center, color, Vector2.zero);
            var outer = color; outer.a = 0;
            const int count = 48;
            for (int i=0;i<count;i++)
            {
                float a = i * Mathf.PI * 2 / count;
                float ray = i % 2 == 0 ? 1 : .72f;
                vh.AddVert(r.center + new Vector2(Mathf.Cos(a)*r.width,Mathf.Sin(a)*r.height)*(.5f*ray), outer, Vector2.zero);
            }
            for (int i=0;i<count;i++) vh.AddTriangle(0,i+1,(i+1)%count+1);
        }
    }
}
