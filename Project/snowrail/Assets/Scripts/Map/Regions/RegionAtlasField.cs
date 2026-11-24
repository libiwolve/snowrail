using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasRegionData
    {
        public string worldId,regionId;public int version,index;public RegionCell[] cells;
    }
    public sealed class RegionAtlasField
    {
        readonly RegionAtlasPlan plan;readonly RegionAtlasProfile profile;
        const float RailBucketSize=24, RailReach=35;
        readonly Dictionary<Vector2Int,List<(Vector3 a,Vector3 b)>> localRails=new Dictionary<Vector2Int,List<(Vector3,Vector3)>>();
        readonly AtlasStationShoulders shoulders;
        readonly AtlasRailEarthworks earthworks;
        readonly AtlasSettlementFringe fringe;
        public RegionAtlasField(RegionAtlasPlan plan,RegionAtlasProfile profile)
        {
            this.plan=plan;this.profile=profile;
            if(plan.stationShoulderRelief>0)shoulders=new AtlasStationShoulders(plan,profile);
            if(plan.railCutClearance>0)earthworks=new AtlasRailEarthworks(plan);
            if(plan.settlementFringe!=null)fringe=new AtlasSettlementFringe(plan,profile);
            foreach(var source in plan.RailLines()){var c=new List<Vector3>();for(int i=0;i<source.Length;i+=8)c.Add(source[i]);
                if(c[c.Count-1]!=source[source.Length-1])c.Add(source[source.Length-1]);
                // Keep the original segment order and exact predicate, including first-win ties.
                for(int i=1;i<c.Count;i++){var a=c[i-1];var b=c[i];
                    int xmin=Bucket(Mathf.Min(a.x,b.x)-RailReach),xmax=Bucket(Mathf.Max(a.x,b.x)+RailReach);
                    int zmin=Bucket(Mathf.Min(a.z,b.z)-RailReach),zmax=Bucket(Mathf.Max(a.z,b.z)+RailReach);
                    for(int z=zmin;z<=zmax;z++)for(int x=xmin;x<=xmax;x++){var key=new Vector2Int(x,z);
                        if(!localRails.TryGetValue(key,out var list))localRails.Add(key,list=new List<(Vector3,Vector3)>());list.Add((a,b));}
                }}
        }
        public AtlasRegionData Generate(int index)
        {
            AtlasRegionData result=null;var task=GenerateIncremental(index,d=>result=d);
            while(task.MoveNext()){}return result;
        }
        public IEnumerator GenerateIncremental(int index,Action<AtlasRegionData> completed){
            var data=new AtlasRegionData{worldId=plan.worldId,regionId=plan.regions[index].id,index=index,version=plan.version,cells=new RegionCell[plan.cellColumns*plan.cellRows]};
            var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<data.cells.Length;i++){
                data.cells[i]=Sample(index,i%plan.cellColumns,i/plan.cellColumns);
                if((i&31)==31&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
            }
            completed(data); // Never expose a partially generated region to event / exploration readers.
        }
        public RegionCell Sample(int index,int col,int row)
        {
            var region=plan.regions[index];var p=plan.CellPosition(index,col,row,0);var source=plan.nature.At(p);
            float rail=RailDistance(p,out float railHeight),height=plan.nature.Height(p);var section=Channel(source,p);
            bool river=!source.lake && section.distance<=section.width;
            if(river&&!source.river) source=plan.nature.cells[section.sourceId];
            bool water=source.lake||river;
            bool bank=source.river&&!water;
            AtlasSite site=null;bool gap=plan.InRailGap(p);
            if(!water){
                height+=Mathf.PerlinNoise(p.x*.1f,p.z*.1f)*.3f;
                float natural=height;
                if(rail<8)height=Mathf.Lerp(railHeight-.65f,height,Mathf.SmoothStep(0,1,(rail-2.3f)/5.7f));
                foreach(var s in plan.sites){float distance=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(s.position.x,s.position.z));
                    if(distance<s.radius+1)site=s;
                    if(distance<s.radius+6)height=Mathf.Lerp(s.position.y,height,Mathf.SmoothStep(0,1,(distance-s.radius-1)/5));}
                if(shoulders!=null && section.distance>=section.width+profile.nature.bankReach && !gap)
                    height=shoulders.Grade(p,rail,natural,height);
                if(fringe!=null && section.distance>=section.width+profile.nature.bankReach && !gap)
                    height=fringe.Grade(p,rail,natural,height);
                if(site==null && section.distance<section.width+profile.nature.bankReach){
                    float t=Mathf.SmoothStep(0,1,(section.distance-section.width)/profile.nature.bankReach);
                    height=Mathf.Lerp(Mathf.Min(height,section.surface+.12f),height,t);
                }
            }else height=source.lake?source.lakeSurface:section.surface;
            if(gap&&!plan.UsesRailNetwork){height-=4;water=false;}
            int gc=region.x*plan.cellColumns+col,gr=region.z*plan.cellRows+row;
            int globalCell=gr*plan.regionColumns*plan.cellColumns+gc;string traceId="";
            string routeDamageId="";
            foreach(var damage in plan.routeDamage??Array.Empty<AtlasRouteDamage>())
                if(Array.BinarySearch(damage.footprint,globalCell)>=0){routeDamageId=damage.id;break;}
            foreach(var trace in plan.traces){
                if(trace.regionIndex==index && AtlasTracePlanner.Horizontal(trace.position,p)<=trace.radius+plan.hexRadius &&
                    Array.BinarySearch(trace.footprintCells,globalCell)>=0){
                    traceId=trace.id;
                    // Small inherited snow terrace under the ruin; feather its outer hexes into the terrain.
                    float d=AtlasTracePlanner.Horizontal(trace.position,p);
                    height=Mathf.Lerp(trace.position.y,height,Mathf.SmoothStep(0,1,(d-trace.radius)/plan.hexRadius));
                    break;
                }
            }
            string springId="";
            if(water && plan.springs!=null)foreach(var spring in plan.springs)
                if(spring.regionIndex==index&&Array.BinarySearch(spring.waterCells,globalCell)>=0){springId=spring.id;break;}
            bool warm=springId.Length!=0;
            string sanctuaryId="";bool sanctuaryRoad=false,sanctuaryRidge=false,clear=false;
            if(plan.sanctuaries!=null)foreach(var sanctuary in plan.sanctuaries){
                if(sanctuary.regionIndex!=index)continue;
                int edit=Array.BinarySearch(sanctuary.modifiedCells,globalCell);if(edit<0)continue;
                height=sanctuary.heights[edit];
                sanctuaryRoad=Array.BinarySearch(sanctuary.roadCells,globalCell)>=0;
                bool interior=Array.BinarySearch(sanctuary.interiorCells,globalCell)>=0;
                sanctuaryRidge=!interior&&!sanctuaryRoad;
                if(interior)sanctuaryId=sanctuary.id;
                clear=interior||sanctuaryRoad;
            }
            string impactId="";bool impactFloor=false;
            if(plan.impacts!=null)foreach(var impact in plan.impacts){
                if(impact.regionIndex!=index)continue;int at=Array.BinarySearch(impact.footprint,globalCell);if(at<0)continue;
                height=impact.heights[at];impactId=impact.id;clear=true;impactFloor=AtlasTracePlanner.Horizontal(impact.position,p)<impact.radius*.86f;
            }
            string reportId="";
            foreach(var report in plan.reports??Array.Empty<AtlasReport>()){
                if(report.regionIndex!=index||Array.BinarySearch(report.footprint,globalCell)<0)continue;
                reportId=report.id;clear=true;height=report.position.y;break;
            }
            // Region detail inherits water, resource potential and settlement identity from the saved whole-world facts.
            if(earthworks!=null&&!water&&!gap&&site==null&&traceId.Length==0&&reportId.Length==0&&
                sanctuaryId.Length==0&&!sanctuaryRoad&&!sanctuaryRidge&&impactId.Length==0)
                height=earthworks.Lower(globalCell,height);
            if(plan.UsesRailNetwork&&!water&&site==null&&traceId.Length==0&&impactId.Length==0&&reportId.Length==0){
                foreach(var h in plan.railNetwork.hazards)if(h.kind==AtlasNetworkHazardKind.Cliff&&h.regionIndex==index&&AtlasCliffFreight.TryGrade(h,p,ref height)){clear=true;routeDamageId=h.id;break;}
            }
            var tunnelCap=AtlasTunnels.Cap(plan,index,col,row);
            if(tunnelCap!=null){height=tunnelCap.surface;clear=true;}
            if(plan.opening?.repairShed!=null&&plan.opening.repairShed.Contains(p,plan.opening.repairShed.vegetationMargin+plan.hexRadius))clear=true;
            if(plan.opening!=null&&plan.opening.anchors!=null)foreach(var a in plan.opening.anchors){
                if((a.role=="fence"||a.role=="warning")&&SandboxDemoRouteBuilder.Flat(p,a.position)<a.radius+.5f){clear=true;break;}
            }
            if(!clear&&plan.opening!=null&&plan.opening.paths!=null)foreach(var path in plan.opening.paths){
                foreach(var step in path.points)if(SandboxDemoRouteBuilder.Flat(p,step)<1.15f){clear=true;break;}
                if(clear)break;
            }
            if(!clear&&plan.opening?.lakeAccess!=null)foreach(var flight in plan.opening.lakeAccess.flights){
                foreach(var step in flight.treads)if(SandboxDemoRouteBuilder.Flat(p,step)<plan.opening.lakeAccess.width*.5f+plan.hexRadius){clear=true;break;}
                if(clear)break;
            }
            return new RegionCell{column=col,row=row,routeDamageId=routeDamageId,reportId=reportId,impactId=impactId,impactFloor=impactFloor,sanctuaryId=sanctuaryId,sanctuaryRoad=sanctuaryRoad,sanctuaryRidge=sanctuaryRidge,height=height,groundHeight=water?(river?section.floor:source.bed):height,water=water,springId=springId,frozen=water&&!warm&&source.ice>=2,river=water&&river,moisture=source.moisture,
                natureCell=source.id,resources=source.resources,resourceAmount=source.amount,biome=source.biome,ice=warm?0:source.ice,terrain=!string.IsNullOrEmpty(impactId)||sanctuaryRidge?0:bank?1:source.terrain,siteId=site?.id??"",traceId=traceId,
                tree=!clear&&traceId.Length==0&&!gap&&!water&&rail>2.6f&&RegionExpeditionGenerator.Random01(plan.seed,gc,gr,1)<Mathf.Clamp01(profile.landscape.forestChance*source.forest*profile.forest.Density(profile.nature.biome,source.biome)*plan.ForestPatchFactor(p,source.biome)*(site==null?1:fringe?.TreeFactor(p,rail)??0))};
        }
        // Both the sandbox and the exploration handoff sample the same channel raster.
        struct CrossSection {public float distance,width,surface,floor;public int sourceId;}
        CrossSection Channel(AtlasNaturalCell cell,Vector3 p)
        {
            var hit=new CrossSection{distance=float.PositiveInfinity};float best=float.PositiveInfinity;
            Probe(cell);
            foreach(int j in cell.neighbours) Probe(plan.nature.cells[j]);
            return hit;
            void Probe(AtlasNaturalCell a){
                if(!a.river || a.downstream<0) return;
                var b=plan.nature.cells[a.downstream];
                var delta=new Vector2(b.position.x-a.position.x,b.position.z-a.position.z);
                var offset=new Vector2(p.x-a.position.x,p.z-a.position.z);
                float t=Mathf.Clamp01(Vector2.Dot(offset,delta)/Mathf.Max(.001f,delta.sqrMagnitude));
                float width=Mathf.Lerp(a.channelWidth,b.river?b.channelWidth:a.channelWidth,t);
                float distance=(offset-t*delta).magnitude;
                float edge=distance-width;if(edge>=best) return;
                best=edge;float surface=Mathf.Lerp(a.position.y,b.position.y,t);
                float depth=Mathf.Lerp(a.channelDepth,b.river?b.channelDepth:a.channelDepth,t);
                float u=Mathf.Clamp01(distance/width);
                hit=new CrossSection{distance=distance,width=width,surface=surface,floor=surface-depth*(1-.85f*u*u),sourceId=t>.5f&&b.river?b.id:a.id};
            }
        }
        public float HeightAt(Vector3 p)
        {return plan.Coordinates(p,out int i,out int col,out int row)?Sample(i,col,row).height:-1;}
        public float RailDistance(Vector3 p)=>RailDistance(p,out _);
        static int Bucket(float value)=>Mathf.FloorToInt(value/RailBucketSize);
        public float RailDistance(Vector3 p,out float height)
        {
            height=0;
            float best=float.MaxValue;p.y=0;
            if(!localRails.TryGetValue(new Vector2Int(Bucket(p.x),Bucket(p.z)),out var segments))return Mathf.Sqrt(best);
            foreach(var segment in segments){
                var a=segment.a;var b=segment.b;float ay=a.y,by=b.y;a.y=b.y=0;
                // Cheap segment bounds prevent far-away countries affecting the current region's sample cost.
                if(p.x<Mathf.Min(a.x,b.x)-RailReach||p.x>Mathf.Max(a.x,b.x)+RailReach||p.z<Mathf.Min(a.z,b.z)-RailReach||p.z>Mathf.Max(a.z,b.z)+RailReach)continue;
                var ab=b-a;float t=Mathf.Clamp01(Vector3.Dot(p-a,ab)/Mathf.Max(.0001f,ab.sqrMagnitude));float d=(p-a-t*ab).sqrMagnitude;if(d<best){best=d;height=Mathf.Lerp(ay,by,t);}
            }return Mathf.Sqrt(best);
        }
    }
}
