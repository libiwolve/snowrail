using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasSpringPlanner
    {
        // A geothermal designation on an existing lake. Never introduces a water source or moves a rail.
        public static AtlasSpring[] Select(RegionAtlasPlan plan,RegionAtlasProfile profile)
        {
            var config=profile.spring;if(!config.enabledLayer)return Array.Empty<AtlasSpring>();
            var field=new RegionAtlasField(plan,profile);var sight=new AtlasSpringSightline(plan,field,profile);
            foreach(var leg in plan.legs){
                var lines=new List<Vector3[]>{leg.approach};
                for(int c=0;c<3;c++)lines.Add(leg.DriveLine(c));
                lines.Add(leg.departure);if(leg.connector.Length>1)lines.Add(leg.connector);
                AtlasSpring winner=null;float best=float.NegativeInfinity;
                foreach(var cell in plan.nature.cells){
                    if(!cell.lake||cell.ice<2)continue;
                    if(!config.requireWindowView&&!cell.neighbours.Any(n=>!plan.nature.cells[n].Wet))continue;
                    var focus=cell.position;focus.y=cell.lakeSurface;
                    if(!plan.Coordinates(focus,out int ri,out int col,out int row))continue;
                    if(col<config.thawRadius/plan.hexRadius||row<config.thawRadius/plan.hexRadius||
                       plan.cellColumns-col<=config.thawRadius/plan.hexRadius||plan.cellRows-row<=config.thawRadius/plan.hexRadius)continue;
                    int[] footprint=null;Vector3[] probes=null;
                    foreach(var line in lines)for(int step=1;step<line.Length-1;step+=4){
                        var point=line[step];var forward=(line[step+1]-line[step-1]).normalized;
                        float dist=Vector3.Distance(point,focus);if(dist<config.thawRadius||dist>config.windowRange)continue;
                        RegionAtlasView.WindowPose(point,Quaternion.LookRotation(forward),out var eye,out var look);
                        var ray=focus-eye;float facing=Vector3.Dot(look,ray.normalized);if(config.requireWindowView&&(facing<.88f||ray.y>-.6f))continue;
                        if(footprint==null)footprint=FrozenPatch();
                        if(footprint.Length<12)continue;
                        if(probes==null){
                            int width=plan.regionColumns*plan.cellColumns;
                            probes=Enumerable.Range(0,Mathf.Min(9,footprint.Length)).Select(i=>{
                                int id=footprint[i*(footprint.Length-1)/8];
                                return plan.CellPosition(ri,id%width%plan.cellColumns,id/width%plan.cellRows,focus.y);
                            }).ToArray();
                        }
                        float score=(config.requireWindowView?sight.Score(line,step,probes):1f/(8+dist))*Mathf.Min(footprint.Length,65);
                        if(score<=0||score<=best)continue;
                        best=score;winner=new AtlasSpring{id="great-spring-"+cell.id,sourceCell=cell.id,regionIndex=ri,
                            centerCell=Global(col,row),position=focus,railPoint=point,railForward=forward,waterCells=footprint};
                    }
                    int Global(int c,int r)=>(plan.regions[ri].z*plan.cellRows+r)*plan.regionColumns*plan.cellColumns+plan.regions[ri].x*plan.cellColumns+c;
                    int[] FrozenPatch(){
                        // Flood only connected wet fine hexes at this lake level, leaving the outer ice alone.
                        var ids=new SortedSet<int>();var queue=new Queue<Vector2Int>();var seen=new HashSet<Vector2Int>();
                        queue.Enqueue(new Vector2Int(col,row));
                        while(queue.Count>0){
                            var v=queue.Dequeue();if(!seen.Add(v)||v.x<0||v.y<0||v.x>=plan.cellColumns||v.y>=plan.cellRows)continue;
                            var p=plan.CellPosition(ri,v.x,v.y,0);var delta=p-focus;
                            if(delta.x*delta.x+delta.z*delta.z*1.35f>config.thawRadius*config.thawRadius)continue;
                            var sample=field.Sample(ri,v.x,v.y);
                            if(!sample.frozen||sample.river||Mathf.Abs(sample.height-focus.y)>.03f||field.RailDistance(p)<2)continue;
                            ids.Add(Global(v.x,v.y));int offset=(v.y&1)-1;
                            queue.Enqueue(v+Vector2Int.left);queue.Enqueue(v+Vector2Int.right);
                            foreach(int dy in new[]{-1,1}){queue.Enqueue(v+new Vector2Int(offset,dy));queue.Enqueue(v+new Vector2Int(offset+1,dy));}
                        }
                        return ids.ToArray();
                    }
                }
                if(winner!=null)return new[]{winner};
            }
            // Some seeds legitimately have no lake satisfying the selected placement policy.
            return Array.Empty<AtlasSpring>();
        }
    }
}
