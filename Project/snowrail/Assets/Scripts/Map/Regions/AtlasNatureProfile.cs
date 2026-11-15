using System;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/自然与聚居框架")]
    public sealed class AtlasNatureProfile:ScriptableObject
    {
        [Tooltip("全图先生成粗六边格事实；每个粗格随后展开为局部细格。须整除地区宽高。")]
        public int cellStride=4;
        [Tooltip("旧世界保留原噪声；连续山系模式必须指定独立地形配置。")]
        public AtlasTerrainMode terrainMode=AtlasTerrainMode.LegacyNoise;
        public AtlasWatershedProfile watershed;
        [Tooltip("在已解决封闭洼地的排水框架上，优先选择相邻最大坡降；旧世界可保留原路径规则。")]
        public bool followTerrainSlope;
        public float relief=42,terrainScale=.014f,basinDepth=.65f,riverCatchment=3;
        [Tooltip("局部降水超过有效径流阈值的部分进入水系；其余留在雪地。")]
        public float runoffSupply=1.5f, precipitationThreshold=.42f;
        [Tooltip("高山雪线与冰川融水强度。高处有积雪才提供冰川融水。")]
        public float glacierSnowline=23, glacierMeltSupply=1.5f;
        [Tooltip("只有足够深、足够大的封闭洼地才保留为内流盆地。")]
        public float lakeBasinDepth=6;
        public int lakeBasinCells=12;
        [Tooltip("湖面单位面积的综合渗漏/蒸发损失，和补给使用相同生成尺度。")]
        public float lakeLoss=4;
        public int minimumLakeCells=6;
        [Tooltip("按全图汇流量的对数比例下切地形，之后重算汇流。单位为沙盘长度。")]
        public float maximumIncision=3.6f;
        [Tooltip("河源至干流的半宽，以及两岸削坡的过渡宽度（沙盘长度）。")]
        public float headwaterRadius=.95f, mainRiverRadius=3.6f, bankReach=4;
        public PcgClimateSettings climate;public PcgBiomeSettings biome;
        public PcgResourceSettings resources;public PcgSettlementSettings settlement;
        [Tooltip("供养查询半径（粗格）；不是资源掉落量或人口模拟。")]
        public int supportRadius=3;
        public float resourceWeight=.2f,minimumSuitability=.33f,maximumSiteSlope=.65f;
        public float settlementSpacing=48;
        [Tooltip("城镇站场空地可保留的原坡高差；0 保留旧平地。单位同沙盘高度。")]
        [Range(0,4)] public float stationShoulderRelief=1.25f;
        [Tooltip("每个2×2地区可取的聚落上限，按自然候选排序，不足时不凭空补点。")]
        public int sitesPerDistrict=5;
        public float citySupport=.65f,townSupport=.56f,villageSupport=.55f;
        public void Validate(RegionAtlasProfile p)
        {if(cellStride<2||p.landscape.columns%cellStride!=0||p.landscape.rows%cellStride!=0||!climate||!biome||!resources||!settlement||!resources.applyOnLoad||resources.resources.Length==0||supportRadius<1||sitesPerDistrict<3||relief<=0||runoffSupply<0||glacierMeltSupply<0||riverCatchment<=0||lakeBasinDepth<=basinDepth||lakeBasinCells<minimumLakeCells||precipitationThreshold<0||precipitationThreshold>=1||lakeLoss<=0||maximumIncision<0||headwaterRadius<=0||mainRiverRadius<headwaterRadius||bankReach<=0||minimumLakeCells<1)
            throw new InvalidOperationException("自然框架配置缺失，或粗格尺度不能整除地区。需要明确配置气候、群落、资源和宜居规则。");
            if(!Enum.IsDefined(typeof(AtlasTerrainMode),terrainMode))throw new InvalidOperationException("未知自然地形生成模式。");
            if(terrainMode==AtlasTerrainMode.WatershedRanges){if(!watershed)throw new InvalidOperationException("连续山系模式缺少流域地形配置。");watershed.Validate();}}
    }
    [Serializable] public sealed class AtlasNaturalCell
    {
        public int id,downstream,waterDistance,terrain,ice,biome,resources,amount;
        public Vector3 position;
        public float bed,waterLevel,flow,moisture,forest,geothermal,slope,suitability,support;
        public float lakeSurface,lakeSupply,lakeCapacityArea;
        public float precipitation, rainRunoff, glacierMelt, glacierCover, channelWidth, channelDepth, originalBed;
        public bool lake,river;
        public int[] neighbours;
        public bool Wet=>lake||river;
    }
    [Serializable] public sealed class AtlasNature
    {
        public int columns,rows,stride;public float radius;public AtlasNaturalCell[] cells;
        public string[] resourceIds,biomeNames;
        public int IndexAt(Vector3 p)
        {
            float aq=(p.x/Mathf.Sqrt(3)-p.z/3)/radius,ar=p.z/(1.5f*radius),ay=-aq-ar;
            int q=Mathf.RoundToInt(aq),r=Mathf.RoundToInt(ar),y=Mathf.RoundToInt(ay);
            float dx=Mathf.Abs(q-aq),dy=Mathf.Abs(y-ay),dz=Mathf.Abs(r-ar);
            if(dx>dy&&dx>dz)q=-y-r;else if(dz>dy)r=-q-y;
            return Mathf.Clamp(r,0,rows-1)*columns+Mathf.Clamp(q+(r-(r&1))/2,0,columns-1);
        }
        public AtlasNaturalCell At(Vector3 p)=>cells[IndexAt(p)];
        public float Height(Vector3 p)
        {
            var c=At(p);float total=0,value=0;
            Add(c);foreach(int n in c.neighbours)Add(cells[n]);return value/total;
            void Add(AtlasNaturalCell a){float d=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(a.position.x,a.position.z));float w=1/Mathf.Max(.05f,d*d);value+=a.position.y*w;total+=w;}
        }
    }
}
