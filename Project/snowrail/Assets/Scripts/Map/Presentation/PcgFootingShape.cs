using UnityEngine;

namespace Snowrail.Map.Presentation
{
    // Optional module art: normalized to the same 1×1×1 bounds as the ordinary footing.
    [DisallowMultipleComponent]
    public sealed class PcgFootingShape : MonoBehaviour
    {
        [Tooltip("归一化地基网格；烘焙时沿用同一贴地高度、方向和尺寸。")]
        public Mesh mesh;
        public void ApplyTo(MeshFilter target){
            if(!mesh||!mesh.bounds.center.Equals(Vector3.zero)||(mesh.bounds.size-Vector3.one).sqrMagnitude>1e-8f)
                throw new System.InvalidOperationException(name+"：地基外观必须使用居中的单位包围盒。");
            target.sharedMesh=mesh;
        }
    }
}
