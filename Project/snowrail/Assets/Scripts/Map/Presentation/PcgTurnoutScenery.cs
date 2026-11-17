using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/道岔预告与机械扳道器")]
    public sealed class PcgTurnoutScenery : ScriptableObject
    {
        public bool show=true;
        [Tooltip("朝来车方向展示的静态分岔符号，不显示目的地或当前开向。")] public GameObject warningBoard;
        [Tooltip("固定的路旁机械装置，仅外观。")] public GameObject switchStand;
        [Min(1)] public float warningLead=55;
        [Min(0)] public float standLead=1;
        [Min(1)] public float lateralOffset=3;
        [Tooltip("从允许进入支线的司机方向看。")] public bool leftSide=true;
        [Tooltip("模型最外沿与两条轨道中心线之间的最小距离。")] [Min(1)] public float minimumClearance=1.8f;
    }
}
