using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public enum AtlasTraceCondition { Transport, SnowRunout, SettlementFringe, FishingShore, ExposedRidge, Memorial, ForestWorksite, WaterIntake, RailShelter, RiverConfluence, CoalProspect, FreightTerminus, ForestLookout, CoalTownYard }
    [CreateAssetMenu(menuName="Snowrail/地区远征/人为痕迹条件")]
    public sealed class AtlasTraceRule : ScriptableObject
    {
        public string id,displayName;
        [TextArea] public string scenario;
        [Tooltip("给探险地图的候选主题，不承诺物资、敌人、幸存者或任务。")]
        public string[] explorationHooks=Array.Empty<string>();
        public AtlasTraceCondition condition;
        [Tooltip("矿镇作业区：模型局部坐标下的装车线终点。")] public Vector3 loadingEnd=new Vector3(.6f,.26f,-5);
        [Tooltip("模型正前方朝向记录的上坡来源，仅用于需要指向山坡的现场。")] public bool faceUphillSource;
        [Range(0,1)] public float minimumForest=.2f;
        [Tooltip("稀少条件可优先选址，仍须满足全部条件和间距。")] public int priority;
        [Tooltip("各区常规遗迹选完后，仅使用余下的间距与数量预算。")] public bool useRemainingSpace;
        [Tooltip("地标、军事线路和尽头货场定址后再填剩余空间，不挤掉既有地点。")] public bool afterFixedPlaces;
        [Tooltip("所有新增聚落、支线和小型作业点确定后才选址；需同时开启 afterFixedPlaces。")] public bool afterSettlements;
        public GameObject[] variants=Array.Empty<GameObject>();
        [Min(1)] public float radius=4;
        public Vector2 railDistance=new Vector2(8,55), settlementDistance=new Vector2(25,150);
        [Tooltip("旧货场只在已确定的尽头线末端附近选址。")] [Min(4)] public float maximumTerminalDistance=22;
        [Min(0)] public float maximumTerminalHeightDifference=1.8f;
        [Min(0)] public float maximumSlope=.45f,maximumFootprintRelief=1.4f,minimumUphillRelief=5,minimumAltitude=20;
        [Min(1)] public int uphillSearchRings=3;
        [Min(0)] public int maximumWaterDistance=3,maximumPerRegion=1;
        [Range(0,1)] public float probability=.7f;
        [Tooltip("汇流量水站要求相邻河格至少接收两条直接上游。")] [Min(.1f)] public float minimumRiverRadius=2;
        public void Validate()
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(displayName)||variants==null||variants.Length==0||radius<1||
                railDistance.x<3||railDistance.y<railDistance.x||settlementDistance.x<0||settlementDistance.y<settlementDistance.x||
                uphillSearchRings<1||maximumSlope<0||maximumFootprintRelief<0||maximumPerRegion<0||probability<0||probability>1||condition==AtlasTraceCondition.RiverConfluence&&minimumRiverRadius<=0||condition==AtlasTraceCondition.FreightTerminus&&(maximumTerminalDistance<4||maximumTerminalHeightDifference<0))
                throw new InvalidOperationException("痕迹条件不完整："+name);
            if(afterSettlements&&!afterFixedPlaces)throw new InvalidOperationException("聚落之后的遗迹必须启用 afterFixedPlaces："+name);
            foreach(var prefab in variants)if(!prefab)throw new InvalidOperationException("痕迹缺少模型："+name);
        }
    }
}
