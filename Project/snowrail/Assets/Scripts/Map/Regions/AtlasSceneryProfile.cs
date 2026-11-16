using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/地区地貌与野外小景")]
    public sealed class AtlasSceneryProfile:ScriptableObject
    {
        [Header("按自然粗格判读地区，不改变实际地形")]
        [Range(.01f,1)] public float lakeShare=.055f,wideReachShare=.023f,woodlandShare=.15f;
        [Min(.1f)] public float wideRiverRadius=2.3f,highRelief=17.5f;
        [Tooltip("计入林地占比的自然群落编号")] public int[] woodlandBiomes={4,5,6,7};
        [Header("冰湖、河岸和坡地上的可选小景，无碰撞或奖励")]
        public bool showAccents=true;
        [Range(0,1)] public float lakeChance=.018f,bankChance=.055f,ridgeChance=.006f;
        [Min(0)] public float ridgeSlope=.55f;
        [Header("坡地露岩按斑块聚集；只影响可选装饰")]
        public bool ridgeClusters=false;
        [Min(4)] public float ridgeClusterSize=24;
        [Range(.2f,.8f)] public float ridgeClusterThreshold=.55f;
        public Material iceEdge,exposedRock;
        [Tooltip("可选坡地露岩造型；未指定时保留旧六边石块。不改变分布。")]
        public AtlasRidgeRockProfile ridgeRockArt;
        [Header("冻结湖面上的静态风积雪（世界距离，不影响冰况）")]
        public bool lakeSnowBands=true;
        [Range(0,180)] public float snowBearing=28;
        [Min(1)] public float snowBandLength=26,snowBandWidth=5;
        [Range(.2f,.8f)] public float snowThreshold=.52f;
        [Tooltip("可选的整片湖冰材质；为空时沿用原冰面。只改变湖面，不改变冻河或冰况。")] public Material lakeSurface;
        [Range(0,1)] public float lakeShoreSnowWidth=0;
        [Header("冻河水位台阶的冰层断面，不改变河床或水位")]
        public bool riverIceFaces=true;
        public Material riverIceFace,riverIceLip;
        [Header("已有冻河跌水的冰挂，只改变外观")]
        public bool frozenCascades=true;
        [Range(.5f,4)] public float cascadeMinimumDrop=1.4f;
        [Range(.05f,.35f)] public float cascadeProjection=.18f;
        [Header("冻河表面：断续岸霜与浅色冰纹，不代表承重或危险")]
        public bool riverSurfaceFrost=true;
        [Range(0,.5f)] public float riverBankFrostWidth=.28f;
        [Range(0,.3f)] public float riverCrackChance=.085f;
        [Header("已有碎石坡群落上的覆雪岩屑，不改变地形/资源")]
        public bool screePatches=true;
        public int[] screeBiomes={2};
        [Min(4)] public float screePatchLength=18;
        [Range(.2f,.8f)] public float screeThreshold=.42f;
        [Range(0,1)] public float screeDensity=.5f;
        [Header("林缘苔原的低矮冬枝，仅外观")]
        public bool tundraScrub;
        public int tundraBiome=9;
        [Range(0,1)] public float scrubMoisture=.32f,scrubSlope=.28f,scrubDensity=.19f;
        [Min(4)] public float scrubPatchLength=12;
        public void Validate(int biomes){
            if(ridgeRockArt)ridgeRockArt.Validate();
            if(tundraScrub&&(tundraBiome<0||tundraBiome>=biomes||scrubMoisture<0||scrubMoisture>1||scrubSlope<0||scrubSlope>1||scrubDensity<0||scrubDensity>1||scrubPatchLength<4))throw new InvalidOperationException("林缘苔原低枝配置无效。");
            if(lakeShare<=0||lakeShare>1||wideReachShare<=0||wideReachShare>1||woodlandShare<=0||woodlandShare>1||
                highRelief<=0||wideRiverRadius<=0||woodlandBiomes==null||Array.Exists(woodlandBiomes,i=>i<0||i>=biomes)||
                ridgeClusters&&(ridgeClusterSize<4||ridgeClusterThreshold<.2f||ridgeClusterThreshold>.8f)||
                lakeChance<0||lakeChance>1||bankChance<0||bankChance>1||ridgeChance<0||ridgeChance>1||ridgeSlope<0||
                lakeShoreSnowWidth<0||lakeShoreSnowWidth>1||
                lakeSnowBands&&(snowBandLength<1||snowBandWidth<1||snowThreshold<.2f||snowThreshold>.8f)||
                riverIceFaces&&(!riverIceFace||!riverIceLip)||
                frozenCascades&&(!riverIceFace||!riverIceLip||cascadeMinimumDrop<.5f||cascadeMinimumDrop>4||cascadeProjection<.05f||cascadeProjection>.35f)||
                riverSurfaceFrost&&(!riverIceLip||riverBankFrostWidth<0||riverBankFrostWidth>.5f||riverCrackChance<0||riverCrackChance>.3f)||
                screePatches&&(!exposedRock||screeBiomes==null||Array.Exists(screeBiomes,i=>i<0||i>=biomes)||screePatchLength<4||screeThreshold<.2f||screeThreshold>.8f||screeDensity<0||screeDensity>1)||
                showAccents&&(!iceEdge||!exposedRock))throw new InvalidOperationException("地区地貌阈值、群落编号或小景材质无效。");
        }
    }
    [Serializable] public sealed class AtlasRegionalLandscape
    {
        public int cells,lakeCells,riverCells,wideRiverCells,woodlandCells;
        public float relief;
        public static AtlasRegionalLandscape Describe(AtlasNature n,int rx,int rz,int columns,int rows,AtlasSceneryProfile settings){
            var facts=new AtlasRegionalLandscape{cells=columns*rows};var heights=new float[facts.cells];int i=0;
            for(int r=rz*rows;r<(rz+1)*rows;r++)for(int c=rx*columns;c<(rx+1)*columns;c++){
                var cell=n.cells[r*n.columns+c];heights[i++]=cell.bed;
                if(cell.lake)facts.lakeCells++;
                else if(cell.river){facts.riverCells++;if(cell.channelWidth>=settings.wideRiverRadius)facts.wideRiverCells++;}
                else if(Array.IndexOf(settings.woodlandBiomes,cell.biome)>=0)facts.woodlandCells++;
            }
            Array.Sort(heights);facts.relief=heights[9*(i-1)/10]-heights[(i-1)/10];return facts;
        }
        public string Name(AtlasSceneryProfile s){
            if(lakeCells>=cells*s.lakeShare)return "冰湖盆地";
            if(wideRiverCells>=cells*s.wideReachShare)return "宽河谷地";
            if(woodlandCells>=cells*s.woodlandShare)return "雪林丘地";
            if(relief>=s.highRelief)return "高差山地";
            return riverCells>0?"支流雪丘":"开阔雪原";
        }
    }
}
