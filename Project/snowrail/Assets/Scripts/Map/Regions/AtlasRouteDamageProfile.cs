using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/断路现场外观")]
    public sealed class AtlasRouteDamageProfile : ScriptableObject
    {
        [Tooltip("只关闭新残骸表现，不恢复通车，也不移除断路数据。")]
        public bool showRemains=true;
        [Range(4,32)] public int rubbleCount=16;
        [Range(.2f,1.2f)] public float rubbleSize=.65f;
        [Header("普通塌方的挡土结构")]
        [Tooltip("只在已有普通路基断口表现残墙，不增加阻断或改变地形。")]
        public bool showRetainingPanels=true;
        [Range(.8f,2f)] public float retainingPanelHeight=1.35f;
        public Material concrete,rust,charredWood;
        [Header("网络山坡落石")]
        public bool irregularRockfall;
        [Range(20,60)] public int rockfallPieces=38;
        [Header("崖口两端的原木护坡，仅外观")]
        public bool cliffCribs;
        [Tooltip("核坑仅在残轨被坑沿覆埋时露出掀弯的轨头，保留原来的坑口与停车线。")]
        public bool exposedCraterRails;
        [Range(3,10)] public float cliffCribLength=6.4f;
        [Range(1,6)] public float cliffCribMaximumHeight=4;
        public void Validate(){
            if(cliffCribs&&(cliffCribLength<3||cliffCribLength>10||cliffCribMaximumHeight<1||cliffCribMaximumHeight>6))throw new InvalidOperationException("崖口木护坡范围无效。");
            if((irregularRockfall&&(rockfallPieces<20||rockfallPieces>60))||!concrete||!rust||!charredWood||rubbleCount<4||rubbleCount>32||rubbleSize<.2f||rubbleSize>1.2f||retainingPanelHeight<.8f||retainingPanelHeight>2f)
                throw new InvalidOperationException("断路现场缺少材质或参数越界。");
        }
    }
    public enum AtlasRouteDamageKind { EmbankmentFailure, MilitaryBlast }
    [Serializable] public sealed class AtlasRouteDamage
    {
        public string id,relatedImpactId;
        public AtlasRouteDamageKind kind;
        public int legIndex,choice,regionIndex,natureCell,centerCell;
        public Vector3 position,stopPosition;
        public float yaw,radius;
        public int[] footprint;
        public string Summary=>kind==AtlasRouteDamageKind.MilitaryBlast?"军事遗址附近的轨道被爆炸撕裂":"路基塌陷，护坡和枕木落入断口";
    }
}
