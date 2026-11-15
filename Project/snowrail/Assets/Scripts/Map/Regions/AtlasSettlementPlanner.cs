using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasSettlementPlanner
    {
        public static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile)
        {
            var nature=plan.nature;var rules=profile.nature;var sites=new List<AtlasSite>();var legs=new List<AtlasLeg>();
            int bxCount=plan.regionColumns/2,bzCount=plan.regionRows/2;
            for(int bz=0;bz<bzCount;bz++)for(int j=0;j<bxCount;j++){
                int bx=bz%2==0?j:bxCount-1-j;bool reverse=bz%2!=0;
                var candidates=nature.cells.Where(c=>!c.Wet&&c.suitability>=rules.minimumSuitability&&c.slope<=rules.maximumSiteSlope&&c.waterDistance<=rules.settlement.waterRange
                    &&c.position.x>=bx*2*plan.Width+20&&c.position.x<(bx*2+2)*plan.Width-20&&c.position.z>=bz*2*plan.Depth+20&&c.position.z<(bz*2+2)*plan.Depth-20)
                    .OrderByDescending(c=>c.suitability*(rules.settlement.popFloor+(1-rules.settlement.popFloor)*Mathf.Pow(RegionExpeditionGenerator.Random01(plan.seed,c.id,0,81),rules.settlement.popPower))+.15f*c.support).ToArray();
                var chosen=new List<AtlasSite>();
                int coal=Array.IndexOf(nature.resourceIds,"coal");
                var mining=candidates.Where(c=>coal>=0&&NearbySources(nature,c.id,rules.supportRadius).Any(i=>(nature.cells[i].resources&(1<<coal))!=0)).Take(1);
                foreach(var c in mining.Concat(candidates).Distinct()){if(chosen.Count>=rules.sitesPerDistrict)break;
                    if(chosen.Any(s=>Vector3.Distance(s.position,c.position)<rules.settlementSpacing))continue;
                    if(!plan.Coordinates(c.position,out int region,out _,out _))continue;
                    // A settlement's complete maximum footprint must have dry ground and belong to one region.
                    bool fits=true;for(int k=0;k<6;k++){float a=k*Mathf.PI/3;var point=c.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*13;
                        if(nature.At(point).Wet||!plan.Coordinates(point,out int ri,out _,out _)||ri!=region){fits=false;break;}}
                    if(!fits)continue;
                    var sources=NearbySources(nature,c.id,rules.supportRadius);string livelihood=Livelihood(nature,sources,c);
                    var site=new AtlasSite{id="site-n"+c.id,name="",scale="Dwelling",livelihood=livelihood,regionIndex=region,position=c.position,
                        natureCell=c.id,waterSource=FindWater(nature,c.id),resourceSources=sources,suitability=c.suitability,supplyPotential=c.support,radius=profile.dwelling.radius};
                    sites.Add(site);chosen.Add(site);
                }
                if(chosen.Count<3)throw new InvalidOperationException($"地区组({bx},{bz})只有{chosen.Count}处符合水源/坡度/资源和占地规则的候选；不强塞聚落，请调整自然配置。");
                chosen=chosen.OrderBy(s=>reverse?-s.position.x:s.position.x).ToList();
                var middle=chosen.Skip(1).Take(chosen.Count-2).OrderByDescending(s=>nature.cells[s.natureCell].forest).ToArray();
                legs.Add(new AtlasLeg{id="leg-"+legs.Count,order=legs.Count,startSiteId=chosen[0].id,endSiteId=chosen.Last().id,
                    northSiteId=middle[0].id,southSiteId=middle.Length>1?middle[1].id:middle[0].id,spurSiteId=middle.Last().id});
            }
            // Size follows measured carrying potential, with legacy ranking limits. Transport does not create new sites.
            var ordered=sites.OrderByDescending(s=>s.suitability*.65f+s.supplyPotential*.35f).ToArray();
            int cityLimit=Mathf.Max(1,Mathf.RoundToInt(sites.Count*profile.nature.settlement.capitalRatio));
            int townLimit=Mathf.Max(cityLimit,Mathf.RoundToInt(sites.Count*profile.nature.settlement.townRatio));
            for(int i=0;i<ordered.Length;i++){var s=ordered[i];float strength=s.suitability*.65f+s.supplyPotential*.35f;
                s.scale=i<cityLimit&&strength>=rules.citySupport?"City":i<townLimit&&strength>=rules.townSupport?"Town":strength>=rules.villageSupport?"Village":"Dwelling";
                s.radius=profile.Template(s.scale,s.livelihood,s.natureCell).radius;
                string identity=s.livelihood=="coal"?"矿业":s.livelihood=="fishing"?"渔业":s.livelihood=="forestry"?"林业":"荒野";
                s.name=identity+(s.scale=="City"?"城":s.scale=="Town"?"镇":s.scale=="Village"?"村":"住户");
                s.railPosition=StationPort(nature,s);
            }
            plan.sites=sites.ToArray();plan.legs=legs.ToArray();
            if(profile.routeRules.westToEastExpedition)AtlasExpeditionOrder.WestToEast(plan);
        }
        static Vector3 StationPort(AtlasNature nature,AtlasSite site)
        {
            for(int k=0;k<12;k++){float a=(-90+k*30)*Mathf.Deg2Rad;var point=site.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(site.radius+5);
                if(!nature.At(point).Wet){point.y=site.position.y;return point;}}
            throw new InvalidOperationException("聚落没有干地站口："+site.id);
        }
        internal static string Livelihood(AtlasNature nature,int[] sources,AtlasNaturalCell center)
        {int coal=Array.IndexOf(nature.resourceIds,"coal"),fish=Array.IndexOf(nature.resourceIds,"fish");
            if(coal>=0&&sources.Any(i=>(nature.cells[i].resources&(1<<coal))!=0))return "coal";
            int wood=Array.IndexOf(nature.resourceIds,"wood");int woodCount=wood>=0?sources.Count(i=>(nature.cells[i].resources&(1<<wood))!=0):0;
            int fishCount=fish>=0?sources.Count(i=>(nature.cells[i].resources&(1<<fish))!=0):0;
            if(fishCount>0&&fishCount*2>woodCount)return "fishing";
            return woodCount>0?"forestry":"shelter";}
        internal static int FindWater(AtlasNature nature,int start)
        {int i=start;while(!nature.cells[i].Wet){int next=nature.cells[i].neighbours.OrderBy(n=>nature.cells[n].waterDistance).First();if(nature.cells[next].waterDistance>=nature.cells[i].waterDistance)return -1;i=next;}return i;}
        internal static int[] NearbySources(AtlasNature nature,int start,int radius)
        {var visited=new HashSet<int>{start};var queue=new Queue<(int,int)>();queue.Enqueue((start,0));while(queue.Count>0){var item=queue.Dequeue();
            if(item.Item2<radius)foreach(int n in nature.cells[item.Item1].neighbours)if(visited.Add(n))queue.Enqueue((n,item.Item2+1));}return visited.Where(i=>nature.cells[i].resources!=0).OrderBy(i=>i).ToArray();}
    }
}
