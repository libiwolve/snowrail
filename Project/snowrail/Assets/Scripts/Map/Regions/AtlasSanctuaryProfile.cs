using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/桃花源盆地")]
    public sealed class AtlasSanctuaryProfile : ScriptableObject
    {
        public bool enabledLayer=true;
        [Header("选址：真实山势、水源与隔离距离")]
        [Min(1)] public float minimumRailDistance=65,maximumWaterDistance=55;
        [Tooltip("偏僻盆地到最近铁路的允许上限；不要求贴近铁路，不改变水源、围山和日照条件。")]
        [Min(30)] public float maximumRailDistance=160;
        [Range(4,12)] public int minimumEnclosedSectors=7;
        [Min(1)] public float naturalRidgeRise=3;
        [Header("局部六边形整地；不改已有水域和铁路")]
        [Tooltip("农区整地前允许的总高差；实际逐格改地仍受 maximumEarthwork 限制。")]
        [Min(1)] public float maximumInteriorRelief=5;
        [Tooltip("粮谷底面相对原农区平均高度的下沉量；用浅盆地融入山坡。")]
        [Min(0)] public float basinFloorInset=0;
        [Range(4,8)] public int terraceRings=6;
        [Range(9,16)] public int outerRings=12;
        [Min(3)] public float ridgeRise=8,maximumEarthwork=10;
        [Range(0,3)] public float ridgeVariation=2;
        [Tooltip("沿不同方位向外延伸山肩，保留内侧陡坡、六边台地与原窄口；0保留旧等距围山。")]
        [Range(0,1)] public float ridgeStagger=0;
        [Header("外山坡：将围山接入原地形，不改变农区与窄口")]
        [Range(0,6)] public float outerSlopeRise=0;
        [Range(2,10)] public int outerSlopeRings=6;
        [Tooltip("未来允许日照的方向；现阶段只检查地形射线，不修改全局灯光。")]
        public Vector3 sunlightDirection=new Vector3(0,1,-.5f);
        [Header("微缩农区与道路")]
        public CompactSiteProfile farm;
        public Material path,soil;
        public void Validate(){
            if(!enabledLayer)return;
            if(float.IsNaN(ridgeStagger)||ridgeStagger<0||ridgeStagger>1)throw new InvalidOperationException("桃花源山脊错位量无效。");
            if(float.IsNaN(maximumRailDistance)||float.IsInfinity(maximumRailDistance)||maximumRailDistance<minimumRailDistance||outerSlopeRise<0||outerSlopeRise>6||outerSlopeRings<2||outerSlopeRings>10||basinFloorInset<0||maximumInteriorRelief<1||!farm||!path||!soil||outerRings<terraceRings+4||minimumRailDistance<30||maximumWaterDistance<10||ridgeRise<3||maximumEarthwork<ridgeRise||sunlightDirection.y<=0)
                throw new InvalidOperationException("桃花源缺少农区/地表配置，或盆地参数无效。");farm.Validate();
        }
    }
    [Serializable] public sealed class AtlasSanctuary
    {
        public string id,heatSource="DesignatedLocalGeothermal",supplyStatus="AuthoredFoodExporter";
        public int regionIndex,natureCell,waterSource,centerCell,entranceCell;
        public Vector3 position,entrance,approach,sunlightDirection;
        public int[] modifiedCells,interiorCells,roadCells;
        public float[] heights;
        public Vector3[] road;
        public int naturalEnclosedSectors;public float maximumEarthwork,farmYaw;
    }
}
