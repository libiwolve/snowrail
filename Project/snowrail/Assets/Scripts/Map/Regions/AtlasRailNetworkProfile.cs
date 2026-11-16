using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/全图运输网络")]
    public sealed class AtlasRailNetworkProfile : ScriptableObject
    {
        [Header("中央运输联系")]
        [Tooltip("中央枢纽在各自半幅地图内，距中线的最大宽度比例。选择已有高价值聚落，不限制规模。")]
        [Range(.1f,.5f)] public float centralWidth=.32f;
        [Tooltip("中央枢纽偏离地图横向中轴的距离权重。")]
        [Range(0,4)] public float centralLatitudeWeight=1.5f;
        [Tooltip("枢纽运输价值抵扣地理距离的权重，按全图宽度比例计算，与聚落规模无关。")]
        [Range(0,.2f)] public float hubValueWeight=.08f;
        [Header("既有聚落的运输价值")]
        [Range(0,2)] public float minimumServiceValue=.42f;
        [Range(0,2)] public float supplyWeight=1;
        [Range(0,1)] public float fuelBonus=.25f;
        [Range(0,1)] public float tradeBonus=.2f;
        [Range(0,2)] public float majorDepotBonus=.5f;
        [Header("工业支线与有限联络")]
        [Tooltip("将已有军事遗址解释为战前铁路服务点，并寻找其另一侧既有聚落作为延续去向。")]
        public bool connectMilitaryThroughLines=true;
        [Range(1,6)] public int nearbyCandidates=3;
        [Range(0,4)] public int maximumLinks=2;
        [Tooltip("增设联络线前，已有线路的绕行长度至少是新线的此倍数。")]
        [Range(1.2f,5)] public float minimumDetourRatio=1.65f;
        [Tooltip("联络线须至少节省的实际场景距离，避免密集小圈。")]
        [Min(10)] public float minimumDistanceSaved=100;
        [Tooltip("短于此长度的连接不作为额外联络线。")]
        [Min(10)] public float minimumLinkLength=90;
        [Tooltip("有相近建设代价时，优先连接生计互补的地点。")]
        [Range(0,.3f)] public float complementaryLivelihoodBenefit=.12f;
        [Tooltip("共享线路拆成真实节点后，折角圆滑的最大切角长度。")]
        [Range(0,16)] public float maximumCurveCut=6;
        [Tooltip("岔口各入线预留的连接曲线长度；短边最多使用四分之一，避免相邻岔口相互覆盖。")]
        [Range(2,12)] public float junctionCurveCut=8;
        [Header("两线通过站")]
        [Tooltip("正式生成时圆滑两线通过站；不新增选路，不自动改写已保存世界。")]
        public bool roundThroughStations;
        [Range(2,12)] public float throughStationCut=8;
        [Range(1,90)] public float throughStationMinimumAngle=15;
        [Tooltip("可选：战前林材线可经过真实木材产地，以避免与邻线长期并行。")]
        public AtlasTimberCorridorProfile timberCorridor;

        public void Validate()
        {
            if(!Finite(centralWidth)||centralWidth<.1f||centralWidth>.5f||!Finite(centralLatitudeWeight)||centralLatitudeWeight<0||centralLatitudeWeight>4||
                !Finite(hubValueWeight)||hubValueWeight<0||hubValueWeight>.2f||!Finite(minimumServiceValue)||minimumServiceValue<0||minimumServiceValue>2||
                !Finite(supplyWeight)||supplyWeight<0||supplyWeight>2||!Finite(fuelBonus)||fuelBonus<0||fuelBonus>1||!Finite(tradeBonus)||tradeBonus<0||tradeBonus>1||!Finite(majorDepotBonus)||majorDepotBonus<0||majorDepotBonus>2||
                nearbyCandidates<1||nearbyCandidates>6||maximumLinks<0||maximumLinks>4||
                !Finite(minimumDetourRatio)||minimumDetourRatio<1.2f||minimumDetourRatio>5||!Finite(minimumDistanceSaved)||minimumDistanceSaved<10||
                !Finite(minimumLinkLength)||minimumLinkLength<10||!Finite(complementaryLivelihoodBenefit)||complementaryLivelihoodBenefit<0||complementaryLivelihoodBenefit>.3f||
                !Finite(maximumCurveCut)||maximumCurveCut<0||maximumCurveCut>16||!Finite(junctionCurveCut)||junctionCurveCut<2||junctionCurveCut>12||
                (roundThroughStations&&(!Finite(throughStationCut)||throughStationCut<2||throughStationCut>12||
                !Finite(throughStationMinimumAngle)||throughStationMinimumAngle<1||throughStationMinimumAngle>90)))
                throw new InvalidOperationException("全图运输网络配置缺失或越界。");
        }
        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
    }
}
