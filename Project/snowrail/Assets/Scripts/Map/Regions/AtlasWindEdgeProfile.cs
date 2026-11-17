using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/迎风林缘雪松")]
    public sealed class AtlasWindEdgeProfile : ScriptableObject
    {
        public bool enabledLayer=true;
        public AtlasWindEdgeRule rule=new AtlasWindEdgeRule();
        [Tooltip("沿模型 +Z 为背风长枝。")] public GameObject flagCedar,brokenCrown;
        public void Validate(int biomes){
            if(enabledLayer&&(rule==null||!flagCedar||!brokenCrown))throw new InvalidOperationException("迎风林缘缺少规则或两种雪松外观。");
            if(enabledLayer)rule.Validate(biomes);
        }
    }
    [Serializable] public sealed class AtlasWindEdgeRule
    {
        public int forestBiome=4,openBiome=9;
        [Range(1,6)] public int openNeighbours=2;
        [Min(0)] public float minimumSlope=.20f,upwindDrop=1.5f;
        [Range(0,1)] public float fraction=.78f,brokenFraction=.32f;
        [Range(.3f,1)] public float heightScale=.77f;
        [Range(0,30)] public float yawVariation=13;
        public void Validate(int biomes){
            if(forestBiome<0||openBiome<0||openBiome>=biomes||forestBiome>=biomes||forestBiome==openBiome||
                openNeighbours<1||openNeighbours>6||minimumSlope<0||upwindDrop<0||fraction<0||fraction>1||
                brokenFraction<0||brokenFraction>1||heightScale<=0||yawVariation<0)throw new InvalidOperationException("迎风林缘配置无效。");
        }
    }
    public static class AtlasWindEdge
    {
        // 0 = ordinary canopy; 1 = flag form; 2 = broken leader. The same query is available to exploration.
        public static int Form(RegionAtlasPlan plan,int region,RegionCell cell,out float yaw){
            yaw=0;var rule=plan.windEdge;
            if(plan.windEdgeRevision<1||rule==null||!cell.tree||cell.biome!=rule.forestBiome)return 0;
            var source=plan.nature.cells[cell.natureCell];if(source.slope<rule.minimumSlope)return 0;
            float a=plan.windEdgeBearing*Mathf.Deg2Rad;var lee=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            int opens=0;bool exposed=false;
            foreach(int id in source.neighbours){
                var n=plan.nature.cells[id];if(n.Wet||n.biome!=rule.openBiome)continue;
                opens++;
                var delta=n.position-source.position;
                if(-delta.y>=rule.upwindDrop&&Vector2.Dot(new Vector2(delta.x,delta.z).normalized,lee)<-.30f)exposed=true;
            }
            if(!exposed||opens<rule.openNeighbours)return 0;
            int x=plan.regions[region].x*plan.cellColumns+cell.column,z=plan.regions[region].z*plan.cellRows+cell.row;
            if(RegionExpeditionGenerator.Random01(plan.seed,x,z,831)>=rule.fraction)return 0;
            yaw=90-plan.windEdgeBearing+(2*RegionExpeditionGenerator.Random01(plan.seed,x,z,832)-1)*rule.yawVariation;
            return RegionExpeditionGenerator.Random01(plan.seed,x,z,833)<rule.brokenFraction?2:1;
        }
    }
}
