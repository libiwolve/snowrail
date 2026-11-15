using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/聚落自然边缘")]
    public sealed class AtlasSettlementFringeProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("将同一套自然收边用于村庄与散居；旧世界未启用时保持原地形。")]
        public bool includeSmallSettlements=false;
        [Tooltip("只在外围未占用雪地恢复原坡；不会改变建筑地基。")]
        [Range(0,3)] public float maximumRelief=1.6f;
        [Tooltip("从聚落外缘向内侵入的最大宽度，仍保留中心和站口通道。")]
        [Range(1,6)] public float inwardReach=4;
        [Tooltip("地基外额外保护距离；树木再增加半个树冠的余量。")]
        [Range(.8f,3)] public float supportGap=1.2f;
        [Tooltip("外围树木仍服从当地群落与森林密度；这是额外的概率倍率。")]
        [Range(0,1)] public float treeDensity=.65f;
        public void Validate(){if(maximumRelief<0||maximumRelief>3||inwardReach<1||inwardReach>6||supportGap<.8f||supportGap>3||treeDensity<0||treeDensity>1)
            throw new InvalidOperationException("聚落自然边缘参数超出范围。");}
        public AtlasSettlementFringeSettings Snapshot()=>enabledLayer?new AtlasSettlementFringeSettings{includeSmallSettlements=includeSmallSettlements,maximumRelief=maximumRelief,inwardReach=inwardReach,supportGap=supportGap,treeDensity=treeDensity}:null;
    }
    [Serializable] public sealed class AtlasSettlementFringeSettings
    {
        public bool includeSmallSettlements;
        public float maximumRelief,inwardReach,supportGap,treeDensity;
    }
}
