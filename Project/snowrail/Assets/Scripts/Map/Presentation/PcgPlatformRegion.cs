using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    /// <summary>References the actual platform edge; its local Z axis is the platform length.</summary>
    [DisallowMultipleComponent]
    public sealed class PcgPlatformRegion : MonoBehaviour
    {
        [Tooltip("靠轨道侧沿的实际网格；本地 Z 轴为站台长边。仅用于地点归属，不占用或清空地面。")]
        public MeshFilter railSideEdge;
        [Tooltip("侧沿与轨道允许的最大水平间距；超出则报告配置错误，不扩大地点影响圈。")]
        [Min(.1f)] public float maximumRailGap=4;

        public void GetEnds(Transform prefabRoot,out Vector3 a,out Vector3 b)
        {
            if(!railSideEdge||!railSideEdge.sharedMesh||!railSideEdge.transform.IsChildOf(transform)||
               !transform.IsChildOf(prefabRoot)||float.IsNaN(maximumRailGap)||float.IsInfinity(maximumRailGap)||maximumRailGap<=0)
                throw new InvalidOperationException("站台区域缺少有效侧沿网格或轨道间距。");
            var bounds=railSideEdge.sharedMesh.bounds;
            if(bounds.size.z<=0)throw new InvalidOperationException("站台侧沿没有长度。");
            var matrix=prefabRoot.worldToLocalMatrix*railSideEdge.transform.localToWorldMatrix;
            a=matrix.MultiplyPoint3x4(new Vector3(bounds.center.x,bounds.center.y,bounds.min.z));
            b=matrix.MultiplyPoint3x4(new Vector3(bounds.center.x,bounds.center.y,bounds.max.z));
        }
    }
}
