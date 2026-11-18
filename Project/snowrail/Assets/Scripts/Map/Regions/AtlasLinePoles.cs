using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Train;
namespace Snowrail.Map.Regions
{
    public static class AtlasLinePoles
    {
        static float Flat(Vector3 p,Vector3 q)=>new Vector2(p.x-q.x,p.z-q.z).magnitude;
        public static AtlasLinePole[] Select(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var lines=plan.RailLines().ToArray();return SelectOn(plan,profile,lines,lines,new List<AtlasLinePole>());
        }
        public static AtlasLinePole[] RefreshFreightEdge(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRailEdge edge,Vector3[] oldPoints){
            var current=AtlasNetworkJunctions.Edge(plan.railNetwork,edge);
            float Distance(Vector3[] line,Vector3 p)=>Vector3.Distance(p,AtlasRailGeometry.At(line,RegionAtlasPlan.ClosestArc(line,p)));
            var retained=plan.linePoles.Where(p=>Distance(oldPoints,p.rail)>.05f||Distance(current,p.rail)<=.05f).ToList();
            return SelectOn(plan,profile,plan.RailLines().ToArray(),new[]{current},retained);
        }
        static AtlasLinePole[] SelectOn(RegionAtlasPlan plan,RegionAtlasProfile profile,Vector3[][] lines,Vector3[][] placedLines,List<AtlasLinePole> result){
            var cfg=profile.linePoles;if(!cfg.enabledLayer)return Array.Empty<AtlasLinePole>();
            var field=new RegionAtlasField(plan,profile);var reserved=new HashSet<int>();
            foreach(var e in plan.settlementEdges)foreach(int i in e.footprint)reserved.Add(i);
            foreach(var t in plan.turnouts)reserved.Add(t.centerCell);
            // Use the actual rail segments even at crossings, not only the line contributing this pole.
            bool ClearRail(Vector3 pos){
                foreach(var line in lines)for(int i=1;i<line.Length;i++){
                    var a=line[i-1];var b=line[i];
                    if(pos.x<Mathf.Min(a.x,b.x)-1.25f||pos.x>Mathf.Max(a.x,b.x)+1.25f||
                        pos.z<Mathf.Min(a.z,b.z)-1.25f||pos.z>Mathf.Max(a.z,b.z)+1.25f)continue;
                    var ab=new Vector2(b.x-a.x,b.z-a.z);var ap=new Vector2(pos.x-a.x,pos.z-a.z);
                    if((ap-ab*Mathf.Clamp01(Vector2.Dot(ap,ab)/Mathf.Max(.000001f,ab.sqrMagnitude))).sqrMagnitude<1.25f*1.25f)return false;
                }return true;
            }
            bool Ground(Vector3 pos,out Vector3 ground,out int region,out RegionCell cell){
                ground=pos;cell=null;if(!plan.Coordinates(pos,out region,out int c,out int r)||plan.InRailGap(pos)||!ClearRail(pos))return false;
                int id=(plan.regions[region].z*plan.cellRows+r)*plan.cellColumns*plan.regionColumns+plan.regions[region].x*plan.cellColumns+c;
                if(reserved.Contains(id)||plan.turnouts.Any(t=>Flat(t.position,pos)<1.5f)||AtlasTunnels.Cap(plan,region,c,r)!=null)return false;
                cell=field.Sample(region,c,r);ground.y=cell.groundHeight;
                return !cell.water&&!cell.tree&&!cell.sanctuaryRoad&&!cell.sanctuaryRidge&&string.IsNullOrEmpty(cell.siteId)&&string.IsNullOrEmpty(cell.traceId)&&
                    string.IsNullOrEmpty(cell.impactId)&&string.IsNullOrEmpty(cell.reportId)&&string.IsNullOrEmpty(cell.sanctuaryId)&&string.IsNullOrEmpty(cell.routeDamageId);
            }
            foreach(var line in placedLines){
                var spline=new TrainRailSpline(line,1,1,0,0,0);
                for(float arc=14;arc<spline.Length;arc+=cfg.spacing){
                    spline.Sample(arc,out var rail,out var dir);dir.y=0;dir.Normalize();
                    if(plan.InRailGap(rail)||result.Any(p=>Flat(p.rail,rail)<cfg.spacing*.42f))continue;
                    var right=Vector3.Cross(Vector3.up,dir);
                    foreach(float offset in new[]{cfg.sideOffset,-cfg.sideOffset,cfg.sideOffset+1.25f,-cfg.sideOffset-1.25f}){
                        if(!Ground(rail+right*offset,out var foot,out int region,out var cell)||Mathf.Abs(rail.y-foot.y)>2.5f)continue;
                        var pole=new AtlasLinePole{regionIndex=region,foot=foot,rail=rail,yaw=Quaternion.LookRotation(dir).eulerAngles.y};
                        var n=plan.nature.cells[cell.natureCell];float draw=RegionExpeditionGenerator.Random01(plan.seed,region*plan.cellColumns+cell.column,cell.row,937);
                        if(n.slope>.35f&&n.forest<.5f&&draw<cfg.exposedFallChance){
                            var tip=foot+dir*3f+right*Mathf.Sign(offset)*.45f;
                            if(Ground(tip,out tip,out int owner,out _)&&owner==region){
                                bool clear=true;
                                for(int j=1;j<12&&clear;j++){
                                    var q=Vector3.Lerp(foot,tip,j/12f);
                                    clear=Ground(q,out var support,out int ri,out _)&&ri==region&&Mathf.Abs(q.y-support.y)<.16f;
                                }
                                if(clear){pole.fallen=true;pole.fallenTip=tip;}
                            }
                        }
                        result.Add(pole);break;
                    }
                }
            }
            return result.ToArray();
        }
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform root){
            var wood=new AtlasMesh();var iron=new AtlasMesh();var porcelain=new AtlasMesh();
            foreach(var p in plan.linePoles){
                if(p.regionIndex!=region)continue;var yaw=Quaternion.Euler(0,p.yaw,0);
                var bottom=p.foot-Vector3.up*.10f;var tip=p.foot+Vector3.up*3.3f;var rot=yaw;
                if(p.fallen){
                    wood.Box(p.foot+Vector3.up*.19f,new Vector3(.15f,.53f,.15f),yaw);
                    bottom=p.foot+Vector3.up*.31f;tip=p.fallenTip+Vector3.up*.22f;
                    rot=Quaternion.LookRotation(Vector3.Cross(yaw*Vector3.right,(tip-bottom).normalized),(tip-bottom).normalized);
                }
                wood.Box((bottom+tip)*.5f,new Vector3(.14f,(tip-bottom).magnitude,.14f),rot);
                var bar=tip-rot*Vector3.up*.24f;
                wood.Box(bar,new Vector3(1.02f,.11f,.15f),rot);
                iron.Box(bar-rot*Vector3.up*.08f,new Vector3(.20f,.19f,.17f),rot);
                foreach(float side in new[]{-.38f,.38f})porcelain.Box(bar+rot*new Vector3(side,.11f,0),new Vector3(.095f,.13f,.095f),rot);
            }
            wood.Build("沿轨通信杆",root,profile.landscape.timber);iron.Build("通信杆抱箍",root,profile.landscape.railSteel);
            porcelain.Build("通信杆瓷帽",root,profile.linePoles.insulator);
        }
    }
}
