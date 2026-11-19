using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // A path for hauling crates by hand, independent of the train's existing stop or route.
    internal static class AtlasShortHaul
    {
        public static int[] Find(RegionAtlasPlan p,RegionAtlasField field,AtlasSite site,Vector3[] line,float maximum){
            float hex=p.hexRadius;
            int width=p.regionColumns*p.cellColumns,height=p.regionRows*p.cellRows;
            int Id(Vector3 point){
                if(!p.Coordinates(point,out int r,out int c,out int z))return -1;
                return (p.regions[r].z*p.cellRows+z)*width+p.regions[r].x*p.cellColumns+c;
            }
            var targets=new Dictionary<int,float>();float center=RegionAtlasPlan.ClosestArc(line,site.railPosition);
            // The nearest rail point can be on the opposite bank. Look along the associated
            // line for a reachable loading place, still within the same short haul budget.
            int reach=Mathf.CeilToInt(maximum/hex);
            for(int i=-reach;i<=reach;i++){
                var point=AtlasRailGeometry.At(line,center+i*hex);int id=Id(point);
                if(id>=0&&AtlasTracePlanner.Horizontal(point,site.position)<=maximum&&!p.InRailGap(point))targets[id]=point.y;
            }
            int start=Id(site.position);if(start<0)return null;
            var stands=new HashSet<int>(p.turnouts.Select(t=>t.centerCell));
            var samples=new Dictionary<int,RegionCell>();var prev=new Dictionary<int,int>{{start,-1}};
            var q=new Queue<(int id,int steps)>();q.Enqueue((start,0));
            RegionCell Cell(int id){
                if(samples.TryGetValue(id,out var saved))return saved;
                int x=id%width,y=id/width;
                return samples[id]=field.Sample(y/p.cellRows*p.regionColumns+x/p.cellColumns,x%p.cellColumns,y%p.cellRows);
            }
            while(q.Count>0){
                var a=q.Dequeue();var here=Cell(a.id);
                if(targets.TryGetValue(a.id,out float rail)&&Mathf.Abs(rail-here.height)<=1.6f*hex){
                    var path=new List<int>();for(int id=a.id;id>=0;id=prev[id])path.Add(id);path.Reverse();return path.ToArray();
                }
                if((a.steps+1)*hex*Mathf.Sqrt(3)>maximum)continue;
                int x=a.id%width,y=a.id/width,side=(y&1)==0?-1:1;
                Visit(x-1,y);Visit(x+1,y);Visit(x,y-1);Visit(x,y+1);Visit(x+side,y-1);Visit(x+side,y+1);
                void Visit(int xx,int yy){
                    if(xx<0||xx>=width||yy<0||yy>=height)return;
                    int id=yy*width+xx;if(prev.ContainsKey(id)||stands.Contains(id))return;
                    var c=Cell(id);var pos=p.CellPosition(yy/p.cellRows*p.regionColumns+xx/p.cellColumns,xx%p.cellColumns,yy%p.cellRows,c.height);
                    if(c.water||c.tree||p.InRailGap(pos)||Mathf.Abs(c.height-here.height)>hex||!string.IsNullOrEmpty(c.impactId)||
                        !string.IsNullOrEmpty(c.routeDamageId)||!string.IsNullOrEmpty(c.traceId)||!string.IsNullOrEmpty(c.reportId)||
                        !string.IsNullOrEmpty(c.sanctuaryId)||c.sanctuaryRoad||c.sanctuaryRidge||(!string.IsNullOrEmpty(c.siteId)&&c.siteId!=site.id))return;
                    prev[id]=a.id;q.Enqueue((id,a.steps+1));
                }
            }return null;
        }
    }
}
