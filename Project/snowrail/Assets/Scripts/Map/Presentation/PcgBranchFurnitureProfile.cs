using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/支线车挡与桥边梁")]
    public sealed class PcgBranchFurnitureProfile : ScriptableObject
    {
        [Tooltip("轨面为原点，局部Z朝线路内部。只作沙盘外观，不承担停车控制。")]
        public GameObject terminalBuffer;
        [Tooltip("局部Z长1米的桥边梁，原点位于梁底中央。")]
        public GameObject bridgeEdge;
        [Min(.5f)] public float terminalArc=.7f;
        [Min(.1f)] public float edgeSegmentLength=1;
        [Min(.01f)] public float edgeInset=.06f;
    }
}
