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
        static readonly Vector2Int[] EvenNeighbours={new Vector2Int(-1,0),new Vector2Int(1,0),new Vector2Int(0,-1),new Vector2Int(0,1),new Vector2Int(-1,-1),new Vector2Int(-1,1)};
        static readonly Vector2Int[] OddNeighbours={new Vector2Int(-1,0),new Vector2Int(1,0),new Vector2Int(0,-1),new Vector2Int(0,1),new Vector2Int(1,-1),new Vector2Int(1,1)};
        public static Vector3[] Find(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,AtlasSite site)
            =>Find(plan,p,data,site,p.logHaul);
        public static Vector3[] Find(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,AtlasSite site,AtlasLogHaulProfile cfg){
            Vector3[] result=null;var task=FindIncremental(plan,p,data,site,cfg,path=>result=path);
            while(task.MoveNext()){}return result;
        }
        // sharedField must belong to this same plan/profile; runtime generation already owns one.
        public static System.Collections.IEnumerator FindIncremental(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,AtlasSite site,AtlasLogHaulProfile cfg,Action<Vector3[]> completed,RegionAtlasField sharedField=null){
            if(!cfg||!cfg.enabledLayer||!plan.UsesRailNetwork||site.scale!=cfg.settlementScale||site.livelihood!=cfg.livelihood||
                site.regionIndex!=data.index||AtlasFalloutRules.Closure(plan,site.id)!=null||
                !string.IsNullOrEmpty(site.commodityTrade?.commodity)){completed?.Invoke(null);yield break;}
            var timer=System.Diagnostics.Stopwatch.StartNew();int checkedItems=0;
            var modules=p.Modules(site).ToArray();
            var yard=modules.FirstOrDefault(m=>Array.IndexOf(cfg.timberYards,m.prefab)>=0);
            if(yard==null){completed?.Invoke(null);yield break;}
            var line=AtlasStationAccess.ServingLine(plan,site.id);if(line==null){completed?.Invoke(null);yield break;}
            // The mark stays in this region; the station query itself may sample the neighbouring region.
            RegionAtlasField field=sharedField;
            var entrance=AtlasStationAccess.Entrance(plan,site,line,(r,c,z)=>r==data.index?data.cells[z*plan.cellColumns+c]:(field??(field=new RegionAtlasField(plan,p))).Sample(r,c,z));
            if(entrance.Count==0){completed?.Invoke(null);yield break;}
            if(timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
            var obstacles=modules.Select(AtlasSettlementEdges.ModuleBounds).ToList();
            foreach(var edge in plan.settlementEdges.Where(e=>e.siteId==site.id))obstacles.Add(new Bounds(edge.position-site.position,Vector3.one*2*p.settlementEdges.footprintRadius));
            var bounds=AtlasSettlementEdges.ModuleBounds(yard);float reach=cfg.maximumLength+5;float lineLength=RegionAtlasPlan.Length(line);
            var available=AtlasLateTraceSpace.LocalAvailability(plan,site.position,reach,cfg.halfWidth);
            var rails=new List<(Vector2 a,Vector2 d,float inv)>();Vector2 Flat(Vector3 v)=>new Vector2(v.x,v.z);
            foreach(var rail in plan.RailLines())for(int i=1;i<rail.Length;i++){
                if((checkedItems++&31)==0&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                var a=Flat(rail[i-1]);var b=Flat(rail[i]);var town=Flat(site.position);
                if(town.x<Mathf.Min(a.x,b.x)-reach||town.x>Mathf.Max(a.x,b.x)+reach||town.y<Mathf.Min(a.y,b.y)-reach||town.y>Mathf.Max(a.y,b.y)+reach)continue;
                var d=b-a;rails.Add((a,d,1/Mathf.Max(.000001f,d.sqrMagnitude)));
            }
            float Gap(Bounds b,Vector3 q){q-=site.position;q.y=b.center.y;return Mathf.Sqrt(b.SqrDistance(q));}
            bool Clear(Vector3 point){
                foreach(var obstacle in obstacles)if(Gap(obstacle,point)<=cfg.halfWidth+.18f)return false;
                var q=Flat(point);foreach(var e in rails)
                    if(Mathf.Sqrt((q-e.a-e.d*Mathf.Clamp01(Vector2.Dot(q-e.a,e.d)*e.inv)).sqrMagnitude)<=1.25f+cfg.halfWidth)return false;
                return available(point);
            }
            var nodes=new Dictionary<int,Vector3>();var goals=new HashSet<int>();
            int width=plan.cellColumns;var region=plan.regions[data.index];
            plan.Coordinates(site.position,out _,out int cx,out int cz);int extent=Mathf.CeilToInt(reach/plan.hexRadius);
            for(int z=Mathf.Max(0,cz-extent);z<=Mathf.Min(plan.cellRows-1,cz+extent);z++)
            for(int x=Mathf.Max(0,cx-extent);x<=Mathf.Min(width-1,cx+extent);x++){
                if((checkedItems++&15)==0&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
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
            var clearEdges=new Dictionary<long,bool>();
            foreach(var pair in nodes){
                if((checkedItems++&31)==0&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                float gap=Gap(bounds,pair.Value);
                if(gap>2*plan.hexRadius||Mathf.Abs(pair.Value.y-site.position.y)>cfg.maximumRise)continue;
                open.Add(pair.Key);costs[pair.Key]=gap;prev[pair.Key]=-1;
            }
            while(open.Count>0&&goals.Count>0){
                if(timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                int id=-1;float best=float.PositiveInfinity;
                foreach(int candidate in open){float candidateCost=costs[candidate];
                    if(candidateCost<best||candidateCost==best&&(id<0||candidate<id)){id=candidate;best=candidateCost;}}
                open.Remove(id);
                if(goals.Contains(id)){var path=new List<Vector3>();for(int i=id;i>=0;i=prev[i])path.Add(nodes[i]);path.Reverse();completed?.Invoke(path.Count>=3?path.ToArray():null);yield break;}
                int z=id/width,x=id%width;
                foreach(var d in (z&1)==0?EvenNeighbours:OddNeighbours){
                    int nx=x+d.x,nz=z+d.y,next=nz*width+nx;var a=nodes[id];
                    if(nx<0||nx>=width||nz<0||nz>=plan.cellRows||!nodes.TryGetValue(next,out var b)||
                        Mathf.Abs(b.y-a.y)>cfg.maximumRise)continue;
                    float cost=costs[id]+Vector3.Distance(a,b)+Mathf.Abs(b.y-a.y)*2;
                    if(cost>cfg.maximumLength||costs.TryGetValue(next,out float known)&&known<=cost)continue;
                    long edge=((long)Mathf.Min(id,next)<<32)|(uint)Mathf.Max(id,next);
                    if(!clearEdges.TryGetValue(edge,out bool clear)){clear=Clear((a+b)*.5f);clearEdges.Add(edge,clear);}
                    if(!clear)continue;
                    costs[next]=cost;prev[next]=id;open.Add(next);
                }
            }
            completed?.Invoke(null);
        }
    }
}
