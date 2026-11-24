using System;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // Sparse low winter stems in moist tundra beside woodland; decorative, not harvestable.
    public static class AtlasTundraScrub
    {
        public const string Name="林缘苔原低枝";
        public static bool At(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,RegionCell c){
            var s=p.scenery;
            if(!s.tundraScrub||c.biome!=s.tundraBiome||c.water||c.tree||c.sanctuaryRoad||c.sanctuaryRidge||
               !string.IsNullOrEmpty(c.siteId)||!string.IsNullOrEmpty(c.traceId)||!string.IsNullOrEmpty(c.reportId)||
               !string.IsNullOrEmpty(c.impactId)||!string.IsNullOrEmpty(c.sanctuaryId)||!string.IsNullOrEmpty(c.routeDamageId))return false;
            var n=plan.nature.cells[c.natureCell];
            if(n.moisture<s.scrubMoisture||n.slope>s.scrubSlope||!n.neighbours.Any(i=>Array.IndexOf(s.woodlandBiomes,plan.nature.cells[i].biome)>=0))return false;
            var reg=plan.regions[data.index];int x=reg.x*plan.cellColumns+c.column,z=reg.z*plan.cellRows+c.row;
            var pos=plan.CellPosition(data.index,c.column,c.row,c.height);
            if(Mathf.PerlinNoise(pos.x/s.scrubPatchLength+plan.seed%997+31,pos.z/s.scrubPatchLength+plan.seed%1009+71)<.47f||
               RegionExpeditionGenerator.Random01(plan.seed,x,z,2331)>s.scrubDensity)return false;
            if(field.RailDistance(pos)<4.3f||plan.InRailGap(pos)||!AtlasLateTraceSpace.Available(plan,pos,.85f))return false;
            if(plan.sites.Any(t=>AtlasTracePlanner.Horizontal(t.position,pos)<t.radius+2)||
               plan.traces.Any(t=>AtlasTracePlanner.Horizontal(t.position,pos)<t.radius+2))return false;
            return true;
        }
        public static GameObject Build(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,Transform parent){
            GameObject result=null;var task=BuildIncremental(plan,p,data,field,parent,root=>result=root);
            while(task.MoveNext()){}return result;
        }
        public static System.Collections.IEnumerator BuildIncremental(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,Transform parent,Action<GameObject> completed=null){
            if(!p.scenery.tundraScrub){completed?.Invoke(null);yield break;}
            var timer=System.Diagnostics.Stopwatch.StartNew();int scanned=0;
            var twigs=new AtlasMesh();var snow=new AtlasMesh();int count=0;
            foreach(var c in data.cells){
                if((scanned++&31)==0&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                if(!At(plan,p,data,field,c))continue;count++;
                var center=plan.CellPosition(data.index,c.column,c.row,c.height);
                var reg=plan.regions[data.index];int x=reg.x*plan.cellColumns+c.column,z=reg.z*plan.cellRows+c.row;
                float u=RegionExpeditionGenerator.Random01(plan.seed,x,z,2332),v=RegionExpeditionGenerator.Random01(plan.seed,x,z,2333);
                var rotation=Quaternion.Euler(0,v*360,0);float height=Mathf.Lerp(.42f,.85f,u)*plan.hexRadius;
                Vector3 Point(float a,float b,float d)=>center+rotation*(new Vector3(a,b,d)*plan.hexRadius);
                void Stem(Vector3 a,Vector3 b,float thickness){
                    var dir=b-a;twigs.Box((a+b)*.5f,new Vector3(thickness,dir.magnitude,thickness),Quaternion.FromToRotation(Vector3.up,dir));
                }
                for(int k=0;k<4;k++){
                    float angle=k*2.39f+v;float side=Mathf.Sin(angle),along=Mathf.Cos(angle);
                    var foot=Point(side*.15f,-.025f,along*.15f);
                    var joint=Point(side*.30f,height/plan.hexRadius*.52f,along*.25f);
                    var tip=Point(side*(.47f+u*.08f),height/plan.hexRadius*(.78f+k*.065f),along*.49f);
                    Stem(foot,joint,.055f*plan.hexRadius);Stem(joint,tip,.035f*plan.hexRadius);
                    Stem(joint,Point(side*.54f,height/plan.hexRadius*.73f,-along*.19f),.028f*plan.hexRadius);
                    if(k%2==0)snow.Box(joint+Vector3.up*.035f,new Vector3(.14f,.07f,.12f)*plan.hexRadius,rotation);
                }
            }
            if(count==0){completed?.Invoke(null);yield break;}
            var root=new GameObject(Name);root.transform.SetParent(parent,false);
            yield return null;
            twigs.Build("裸露短枝",root.transform,p.landscape.timber);yield return null;
            snow.Build("枝间残雪",root.transform,p.landscape.snow);completed?.Invoke(root);
        }
    }
}
