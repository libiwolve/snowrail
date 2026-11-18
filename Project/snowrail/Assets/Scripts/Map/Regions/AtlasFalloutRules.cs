using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Regions
{
    public static class AtlasFalloutRules
    {
        public static AtlasFallout Build(RegionAtlasPlan p,RegionAtlasProfile profile){
            var cfg=profile.fallout;if(!cfg.enabledLayer)return null;
            var zones=new List<AtlasFalloutZone>();var n=p.nature;
            if(cfg.sensitiveResources.Any(s=>Array.IndexOf(n.resourceIds,s)<0))throw new InvalidOperationException("污染配置引用了未知资源种类");
            foreach(var strike in p.impacts){
                var z=new AtlasFalloutZone{sourceId=strike.id,origin=strike.position,wind=cfg.depositionDirection.normalized,
                    coreRadius=strike.radius,reach=Mathf.Max(strike.radius,cfg.downwindReach),width=cfg.crosswindRadius};
                var wet=new Dictionary<int,int>();var queue=new Queue<int>();
                void Add(int id,int left){if(id<0||!n.cells[id].Wet||left<0||wet.TryGetValue(id,out int before)&&before>=left)return;wet[id]=left;queue.Enqueue(id);}
                foreach(var c in n.cells)if(c.Wet&&z.InPlume(c.position))Add(c.id,cfg.downstreamSteps);
                while(queue.Count>0){
                    var c=n.cells[queue.Dequeue()];int left=wet[c.id];
                    if(c.lake)foreach(int id in c.neighbours){var b=n.cells[id];if(b.lake&&Mathf.Abs(b.lakeSurface-c.lakeSurface)<.001f)Add(id,left);}
                    Add(c.downstream,left-1);
                }
                z.waterCells=wet.Keys.OrderBy(i=>i).ToArray();zones.Add(z);strike.radiationStatus="StaticFalloutAndWater";
            }
            var result=new AtlasFallout{zones=zones.ToArray(),sensitiveMask=cfg.sensitiveResources.Aggregate(0,(mask,s)=>mask|(1<<Array.IndexOf(n.resourceIds,s)))};
            var closed=new List<AtlasSupplyClosure>();var field=new RegionAtlasField(p,profile);
            foreach(var site in p.sites){
                var z=zones.FirstOrDefault(q=>q.Fouled(site.waterSource)||q.InCore(site.position));if(z==null)continue;
                var entry=new AtlasSupplyClosure{siteId=site.id,sourceId=z.sourceId,intake=site.waterSource,waterUnsafe=zones.Any(q=>q.Fouled(site.waterSource)),siteRestricted=zones.Any(q=>q.InCore(site.position))};
                if(entry.waterUnsafe)LocateMarker(p,field,site,entry);
                closed.Add(entry);
            }
            result.closures=closed.ToArray();return result;
        }
        // A sealed water intake is drawn from an actual dry bank adjoining this very supply lake/river.
        static void LocateMarker(RegionAtlasPlan p,RegionAtlasField field,AtlasSite site,AtlasSupplyClosure s){
            var intake=p.nature.cells[s.intake].position;
            if(!p.Coordinates(intake,out int ri,out int cc,out int rr))return;
            float best=float.PositiveInfinity;for(int dr=-7;dr<=7;dr++)for(int dc=-7;dc<=7;dc++){
                var pos=p.CellPosition(ri,cc+dc,rr+dr,0);
                if(!p.Coordinates(pos,out int region,out int col,out int row))continue;
                var c=field.Sample(region,col,row);
                if(c.water||c.tree||c.siteId!=""||c.traceId!=""||c.impactId!=""||c.reportId!=""||c.sanctuaryId!=""||c.sanctuaryRoad||c.sanctuaryRidge||c.routeDamageId!=""||field.RailDistance(pos)<3)continue;
                int id=(p.regions[region].z*p.cellRows+row)*p.cellColumns*p.regionColumns+p.regions[region].x*p.cellColumns+col;
                if(p.settlementEdges.Any(e=>Array.BinarySearch(e.footprint,id)>=0)||p.turnouts.Any(t=>t.centerCell==id)||p.linePoles.Any(t=>Vector2.Distance(new Vector2(t.foot.x,t.foot.z),new Vector2(pos.x,pos.z))<4))continue;
                for(int k=0;k<6;k++){
                    float a=k*Mathf.PI/3;var direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var q=pos+direction*p.hexRadius*Mathf.Sqrt(3);
                    if(!p.Coordinates(q,out int ni,out int nc,out int nr))continue;
                    var water=field.Sample(ni,nc,nr);
                    if(!water.water||water.natureCell!=s.intake||Mathf.Abs(water.height-c.height)>1.8f)continue;
                    float score=new Vector2(pos.x-site.position.x,pos.z-site.position.z).sqrMagnitude;
                    if(score>=best)continue;best=score;s.hasMarker=true;s.markerRegion=region;s.marker=new Vector3(pos.x,c.height,pos.z);s.yaw=Quaternion.LookRotation(direction).eulerAngles.y;
                }
            }
        }
        public static PcgRadiationBand Read(RegionAtlasPlan p,Vector3 point,int source,bool water,out string sourceId,out bool waterUnsafe){
            sourceId="";waterUnsafe=false;if(p.fallout==null)return PcgRadiationBand.Unknown;
            var band=PcgRadiationBand.OutsideLocalZone;
            foreach(var z in p.fallout.zones){
                bool wet=water&&z.Fouled(source);waterUnsafe|=wet;
                var local=z.InCore(point)?PcgRadiationBand.Restricted:z.InPlume(point)||wet?PcgRadiationBand.Caution:PcgRadiationBand.OutsideLocalZone;
                if((int)local>(int)band){band=local;sourceId=z.sourceId;}
            }return band;
        }
        public static AtlasSupplyClosure Closure(RegionAtlasPlan p,string site)=>p.fallout?.closures.FirstOrDefault(c=>c.siteId==site);
        // Raw resources remain unchanged. Consumers can separately read the locally unusable subset.
        public static int UnusableResources(RegionAtlasPlan p,Vector3 point,RegionCell cell){
            var band=Read(p,point,cell.natureCell,cell.water,out _,out _);
            return band==PcgRadiationBand.Caution||band==PcgRadiationBand.Restricted?cell.resources&p.fallout.sensitiveMask:0;
        }
    }
}
