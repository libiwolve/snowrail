using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    // Read-only authoring probe; these positions are not a playable or accepted path.
    internal static class FishingBankProbe
    {
        sealed class Limits {public bool enabledLayer=true;public float reach=34,maximumStep=.75f,halfWidth=.37f;}

        public static Vector3[] Find(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,AtlasSite site,float step=.75f){
            var cfg=new Limits{maximumStep=step};
            if(!cfg.enabledLayer||site.scale!="Village"||site.livelihood!="fishing"||AtlasFalloutRules.Closure(plan,site.id)!=null)return null;
            var source=plan.nature.cells[site.waterSource];if(!source.river&&!source.lake)return null;
            var modules=p.Modules(site).Select(AtlasSettlementEdges.ModuleBounds).ToList();
            var obstacles=modules.ToList();
            foreach(var edge in plan.settlementEdges.Where(e=>e.siteId==site.id))obstacles.Add(new Bounds(edge.position-site.position,Vector3.one*p.settlementEdges.footprintRadius*2));
            float Clearance(Vector3 point)=>obstacles.Min(b=>{var q=point-site.position;q.y=b.center.y;return Vector3.Distance(b.ClosestPoint(q),q);});
            var points=new Dictionary<int,Vector3>();var targets=new HashSet<int>();
            foreach(var c in data.cells){
                if(c.water||c.tree||c.sanctuaryRoad||c.sanctuaryRidge||!string.IsNullOrEmpty(c.traceId)||!string.IsNullOrEmpty(c.impactId)||
                   !string.IsNullOrEmpty(c.reportId)||!string.IsNullOrEmpty(c.routeDamageId)||!string.IsNullOrEmpty(c.sanctuaryId)||
                   (!string.IsNullOrEmpty(c.siteId)&&c.siteId!=site.id))continue;
                var q=plan.CellPosition(data.index,c.column,c.row,c.height);
                if(AtlasTracePlanner.Horizontal(q,site.position)>cfg.reach||Clearance(q)<cfg.halfWidth+.25f||field.RailDistance(q)<4||
                   plan.InRailGap(q)||!AtlasLateTraceSpace.Available(plan,q,.5f))continue;
                int key=c.row*plan.cellColumns+c.column;points[key]=q;
                if(AtlasTracePlanner.Horizontal(q,source.position)>14||AtlasTracePlanner.Horizontal(q,site.position)<site.radius+2)continue;
                for(int k=0;k<6;k++){float a=k*Mathf.PI/3;var near=q+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*plan.hexRadius*Mathf.Sqrt(3);
                    if(!plan.Coordinates(near,out var ri,out var col,out var row)||ri!=data.index)continue;
                    var n=data.cells[row*plan.cellColumns+col];
                    if(n.water&&n.river==source.river&&Mathf.Abs(n.height-q.y)<=1.15f&&!(plan.fallout?.zones.Any(zone=>zone.Fouled(n.natureCell)||zone.InPlume(near))??false))targets.Add(key);
                }
            }
            var production=AtlasSettlementEdges.ModuleBounds(p.Template(site).modules.Last());var desired=production.ClosestPoint(source.position-site.position);desired.y=0;
            var start=points.OrderBy(k=>AtlasTracePlanner.Horizontal(k.Value,site.position+desired)).ThenBy(k=>k.Key).FirstOrDefault();
            if(points.Count==0||AtlasTracePlanner.Horizontal(start.Value,site.position+desired)>3.5f)return null;
            var cost=new Dictionary<int,float>{{start.Key,0}};var prev=new Dictionary<int,int>{{start.Key,-1}};
            var open=new HashSet<int>{start.Key};var done=new HashSet<int>();int finish=-1;
            while(open.Count>0){
                int id=open.OrderBy(i=>cost[i]).ThenBy(i=>i).First();open.Remove(id);done.Add(id);
                if(targets.Contains(id)){finish=id;break;}
                var pos=points[id];int col=id%plan.cellColumns,row=id/plan.cellColumns;int side=(row&1)==0?-1:1;
                foreach(var offset in new[]{new Vector2Int(-1,0),new Vector2Int(1,0),new Vector2Int(0,-1),new Vector2Int(0,1),new Vector2Int(side,-1),new Vector2Int(side,1)}){
                    int x=col+offset.x,z=row+offset.y;if(x<0||x>=plan.cellColumns||z<0||z>=plan.cellRows)continue;
                    int next=z*plan.cellColumns+x;if(done.Contains(next)||!points.TryGetValue(next,out var q)||Mathf.Abs(pos.y-q.y)>cfg.maximumStep)continue;
                    bool clear=true;for(int k=1;k<4;k++){var v=Vector3.Lerp(pos,q,k*.25f);if(Clearance(v)<cfg.halfWidth+.25f||field.RailDistance(v)<4){clear=false;break;}}
                    if(!clear)continue;float trial=cost[id]+Vector3.Distance(pos,q)+Mathf.Abs(pos.y-q.y)*2;
                    if(trial>cfg.reach*1.7f||cost.TryGetValue(next,out var old)&&old<=trial)continue;
                    cost[next]=trial;prev[next]=id;open.Add(next);
                }
            }
            if(finish<0)return null;
            var path=new List<Vector3>();for(int id=finish;id>=0;id=prev[id])path.Add(points[id]);path.Reverse();
            return path.Count<3?null:path.ToArray();
        }
    }
}
