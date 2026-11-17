using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // Decorative runner marks between a configured production yard and its existing station entrance.
    // Nothing here declares new access rights, changes ground or supplies a route to the player.
    public static class AtlasLogHaulPath
    {
        public static Vector3[] Find(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,AtlasSite site)
            =>Find(plan,p,data,site,p.logHaul);
        public static Vector3[] Find(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,AtlasSite site,AtlasLogHaulProfile cfg){
            if(!cfg||!cfg.enabledLayer||!plan.UsesRailNetwork||site.scale!=cfg.settlementScale||site.livelihood!=cfg.livelihood||
                site.regionIndex!=data.index||AtlasFalloutRules.Closure(plan,site.id)!=null||
                !string.IsNullOrEmpty(site.commodityTrade?.commodity))return null;
            var modules=p.Modules(site).ToArray();
            var yard=modules.FirstOrDefault(m=>Array.IndexOf(cfg.timberYards,m.prefab)>=0);
            if(yard==null)return null;
            var line=AtlasStationAccess.ServingLine(plan,site.id);if(line==null)return null;
            // The mark stays in this region; the station query itself may sample the neighbouring region.
            RegionAtlasField field=null;
            var entrance=AtlasStationAccess.Entrance(plan,site,line,(r,c,z)=>r==data.index?data.cells[z*plan.cellColumns+c]:(field??(field=new RegionAtlasField(plan,p))).Sample(r,c,z));
            if(entrance.Count==0)return null;
            var obstacles=modules.Select(AtlasSettlementEdges.ModuleBounds).ToList();
            foreach(var edge in plan.settlementEdges.Where(e=>e.siteId==site.id))obstacles.Add(new Bounds(edge.position-site.position,Vector3.one*2*p.settlementEdges.footprintRadius));
            var bounds=AtlasSettlementEdges.ModuleBounds(yard);float reach=cfg.maximumLength+5;float lineLength=RegionAtlasPlan.Length(line);
            var rails=new List<(Vector2 a,Vector2 d,float inv)>();Vector2 Flat(Vector3 v)=>new Vector2(v.x,v.z);
            foreach(var rail in plan.RailLines())for(int i=1;i<rail.Length;i++){
                var a=Flat(rail[i-1]);var b=Flat(rail[i]);var town=Flat(site.position);
                if(town.x<Mathf.Min(a.x,b.x)-reach||town.x>Mathf.Max(a.x,b.x)+reach||town.y<Mathf.Min(a.y,b.y)-reach||town.y>Mathf.Max(a.y,b.y)+reach)continue;
                var d=b-a;rails.Add((a,d,1/Mathf.Max(.000001f,d.sqrMagnitude)));
            }
            float Rail(Vector3 v){var q=Flat(v);float best=float.PositiveInfinity;foreach(var e in rails)
                best=Mathf.Min(best,(q-e.a-e.d*Mathf.Clamp01(Vector2.Dot(q-e.a,e.d)*e.inv)).sqrMagnitude);return Mathf.Sqrt(best);}
            float Gap(Bounds b,Vector3 q){q-=site.position;q.y=b.center.y;return Mathf.Sqrt(b.SqrDistance(q));}
            bool Clear(Vector3 q)=>obstacles.All(b=>Gap(b,q)>cfg.halfWidth+.18f)&&Rail(q)>1.25f+cfg.halfWidth
                &&AtlasLateTraceSpace.Available(plan,q,cfg.halfWidth);
            var nodes=new Dictionary<int,Vector3>();var goals=new HashSet<int>();
            int width=plan.cellColumns;var region=plan.regions[data.index];
            plan.Coordinates(site.position,out _,out int cx,out int cz);int extent=Mathf.CeilToInt(reach/plan.hexRadius);
            for(int z=Mathf.Max(0,cz-extent);z<=Mathf.Min(plan.cellRows-1,cz+extent);z++)
            for(int x=Mathf.Max(0,cx-extent);x<=Mathf.Min(width-1,cx+extent);x++){
                int key=z*width+x;var c=data.cells[key];
                if(c.water||c.tree||c.sanctuaryRoad||c.sanctuaryRidge||!string.IsNullOrEmpty(c.traceId)||!string.IsNullOrEmpty(c.reportId)||
                    !string.IsNullOrEmpty(c.springId)||!string.IsNullOrEmpty(c.sanctuaryId)||!string.IsNullOrEmpty(c.routeDamageId)||
                    !string.IsNullOrEmpty(c.impactId)||(!string.IsNullOrEmpty(c.siteId)&&c.siteId!=site.id))continue;
                var pos=plan.CellPosition(data.index,x,z,c.groundHeight);
                if(Vector2.Distance(Flat(pos),Flat(site.position))>reach||!Clear(pos))continue;
                nodes.Add(key,pos);
                int global=(region.z*plan.cellRows+z)*plan.regionColumns*width+region.x*width+x;
                if(!entrance.Contains(global)||Vector2.Distance(Flat(pos),Flat(site.railPosition))>5.5f)continue;
                float arc=RegionAtlasPlan.ClosestArc(line,pos);var loadAt=AtlasRailGeometry.At(line,arc);
                if(arc>=.85f&&arc<=lineLength-.85f&&Vector2.Distance(Flat(pos),Flat(loadAt))<=2.6f&&
                    Mathf.Abs(pos.y-loadAt.y)<=cfg.maximumLoadingRise&&(!cfg.stationSteps||
                    loadAt.y>=pos.y&&Vector2.Distance(Flat(pos),Flat(loadAt))>=1.95f))goals.Add(key);
            }
            var costs=new Dictionary<int,float>();var prev=new Dictionary<int,int>();var open=new HashSet<int>();
            foreach(var pair in nodes){
                float gap=Gap(bounds,pair.Value);
                if(gap>2*plan.hexRadius||Mathf.Abs(pair.Value.y-site.position.y)>cfg.maximumRise)continue;
                open.Add(pair.Key);costs[pair.Key]=gap;prev[pair.Key]=-1;
            }
            while(open.Count>0&&goals.Count>0){
                var id=open.OrderBy(k=>costs[k]).ThenBy(k=>k).First();open.Remove(id);
                if(goals.Contains(id)){var path=new List<Vector3>();for(int i=id;i>=0;i=prev[i])path.Add(nodes[i]);path.Reverse();return path.Count>=3?path.ToArray():null;}
                int z=id/width,x=id%width,side=(z&1)==0?-1:1;
                foreach(var d in new[]{new Vector2Int(-1,0),new Vector2Int(1,0),new Vector2Int(0,-1),new Vector2Int(0,1),new Vector2Int(side,-1),new Vector2Int(side,1)}){
                    int nx=x+d.x,nz=z+d.y,next=nz*width+nx;var a=nodes[id];
                    if(nx<0||nx>=width||nz<0||nz>=plan.cellRows||!nodes.TryGetValue(next,out var b)||
                        Mathf.Abs(b.y-a.y)>cfg.maximumRise||!Clear((a+b)*.5f))continue;
                    float cost=costs[id]+Vector3.Distance(a,b)+Mathf.Abs(b.y-a.y)*2;
                    if(cost>cfg.maximumLength||costs.TryGetValue(next,out float known)&&known<=cost)continue;
                    costs[next]=cost;prev[next]=id;open.Add(next);
                }
            }
            return null;
        }
    }
}
