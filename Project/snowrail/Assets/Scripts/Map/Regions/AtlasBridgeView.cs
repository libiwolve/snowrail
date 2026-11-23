using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Snowrail.Train;
namespace Snowrail.Map.Regions
{
    public static class AtlasBridgeView
    {
        public static bool WaterAt(RegionAtlasPlan plan,RegionAtlasField field,Vector3 point,out RegionCell cell){
            cell=null;if(plan.InRailGap(point)||!plan.Coordinates(point,out int ri,out int col,out int row))return false;
            cell=field.Sample(ri,col,row);return cell.water;
        }
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int index,RegionAtlasField field,Transform root){
            var task=BuildIncremental(plan,profile,index,field,root);while(task.MoveNext()){}
        }
        public static IEnumerator BuildIncremental(RegionAtlasPlan plan,RegionAtlasProfile profile,int index,RegionAtlasField field,Transform root){
            var cfg=profile.bridges;if(!cfg.enabledLayer)yield break;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var steel=new AtlasMesh();var concrete=new AtlasMesh();
            foreach(var line in plan.RailLines()){
                // Follow the authoritative bends and gradients instead of straightening river crossings.
                for(int i=1;i<line.Length;i++){
                    if(timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                    var a=line[i-1];var b=line[i];var mid=(a+b)*.5f;
                    if(!Owner(mid)||!WaterAt(plan,field,mid,out _))continue;
                    var rightA=Side(i-1)*cfg.halfWidth;var rightB=Side(i)*cfg.halfWidth;
                    foreach(float side in new[]{-1f,1f}){
                        Beam(steel,a+rightA*side+Vector3.up*.08f,b+rightB*side+Vector3.up*.08f,cfg.memberWidth);
                        Beam(steel,a+rightA*side+Vector3.up*cfg.sideHeight,b+rightB*side+Vector3.up*cfg.sideHeight,cfg.memberWidth);
                        // Dark under-deck edge visually ties the sleepers to the supports.
                        Beam(steel,a+rightA*side-Vector3.up*.3f,b+rightB*side-Vector3.up*.3f,cfg.memberWidth*1.5f);
                    }
                }
                var spline=new TrainRailSpline(line,1,1,0,0,0);
                List<AtlasLongBridgeView.Span> spans=null;
                if(cfg.longSpanTrusses){
                    spans=new List<AtlasLongBridgeView.Span>();
                    var task=AtlasLongBridgeView.FindSpansIncremental(plan,field,spline,cfg.longSpanMinimum,spans);
                    while(task.MoveNext()){yield return task.Current;timer.Restart();}
                    // A short line can complete without yielding. Keep its elapsed work in this
                    // slice instead of resetting the budget for every line in the network.
                    if(timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                }
                if(spans!=null)AtlasLongBridgeView.Build(plan,cfg,index,spline,spans,steel);
                for(float arc=0;arc<spline.Length;arc+=cfg.bayLength){
                    if(timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                    float end=Mathf.Min(spline.Length,arc+cfg.bayLength);
                    spline.Sample(arc,out var a,out var da);spline.Sample(end,out var b,out var db);
                    spline.Sample((arc+end)*.5f,out var mid,out var dm);
                    if(!Owner(mid)||!WaterAt(plan,field,mid,out _)||!WaterAt(plan,field,a,out _)||!WaterAt(plan,field,b,out _))continue;
                    var ra=Vector3.Cross(Vector3.up,da).normalized*cfg.halfWidth;var rb=Vector3.Cross(Vector3.up,db).normalized*cfg.halfWidth;
                    foreach(float side in new[]{-1f,1f}){
                        Beam(steel,a+side*ra+Vector3.up*.08f,a+side*ra+Vector3.up*cfg.sideHeight,cfg.memberWidth);
                        Beam(steel,b+side*rb+Vector3.up*.08f,b+side*rb+Vector3.up*cfg.sideHeight,cfg.memberWidth);
                        Beam(steel,a+side*ra+Vector3.up*.08f,b+side*rb+Vector3.up*cfg.sideHeight,cfg.memberWidth*.8f);
                    }
                    Beam(steel,a-ra-Vector3.up*.15f,a+ra-Vector3.up*.15f,cfg.memberWidth);
                }
                for(float arc=0;arc<spline.Length;arc+=5){
                    if(timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                    spline.Sample(arc,out var p,out var tangent);
                    if(!Owner(p)||!WaterAt(plan,field,p,out var cell))continue;
                    float bottom=cell.groundHeight-.4f,top=p.y-.18f;
                    if(top<=bottom)continue;var right=Vector3.Cross(Vector3.up,tangent).normalized;
                    if(spans!=null&&spans.Exists(s=>arc>=s.start&&arc<=s.end))
                        AtlasLongBridgeView.Pier(concrete,p,tangent,bottom,top,cfg.halfWidth);
                    else concrete.Box(new Vector3(p.x,(top+bottom)*.5f,p.z),new Vector3(.55f,top-bottom,.55f),Quaternion.identity);
                    Beam(steel,p-right*cfg.halfWidth-Vector3.up*.23f,p+right*cfg.halfWidth-Vector3.up*.23f,.24f);
                }
                Vector3 Side(int at){
                    var before=line[at]-line[Mathf.Max(0,at-1)];var after=line[Mathf.Min(line.Length-1,at+1)]-line[at];
                    before.y=after.y=0;if(before.sqrMagnitude<.000001f)before=after;if(after.sqrMagnitude<.000001f)after=before;
                    var previous=Vector3.Cross(Vector3.up,before.normalized);var next=Vector3.Cross(Vector3.up,after.normalized);
                    var joined=(previous+next).normalized;return joined/Mathf.Max(.87f,Vector3.Dot(joined,next));
                }
            }
            steel.Build("跨河桁架与横撑",root,cfg.steel);concrete.Build("河床承台桥墩",root,cfg.concrete);
            bool Owner(Vector3 p)=>plan.Coordinates(p,out int ri,out _,out _)&&ri==index;
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float size){
            if((a-b).sqrMagnitude<.000001f)return;
            mesh.Box((a+b)*.5f,new Vector3(size,size,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        }
    }
}
