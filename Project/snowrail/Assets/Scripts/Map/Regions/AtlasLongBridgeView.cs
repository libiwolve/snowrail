using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.Regions
{
    // Visual treatment of existing continuous wet rail spans. No new route or world facts.
    public static class AtlasLongBridgeView
    {
        public struct Span { public float start,end; public float Length=>end-start; }

        public static List<Span> FindSpans(RegionAtlasPlan plan,RegionAtlasField field,TrainRailSpline spline,float minimum)
        {
            var result=new List<Span>();var task=FindSpansIncremental(plan,field,spline,minimum,result);while(task.MoveNext()){}return result;
        }
        public static IEnumerator FindSpansIncremental(RegionAtlasPlan plan,RegionAtlasField field,TrainRailSpline spline,float minimum,List<Span> spans){
            const float step=.5f;
            float start=-1;var timer=System.Diagnostics.Stopwatch.StartNew();
            for(float arc=0;arc<spline.Length+step;arc+=step){
                if(timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                float at=Mathf.Min(arc,spline.Length);spline.Sample(at,out var p,out _);
                bool wet=arc<spline.Length&&AtlasBridgeView.WaterAt(plan,field,p,out _);
                if(wet&&start<0)start=at;
                if(!wet&&start>=0){
                    float end=Mathf.Max(start,at-step);
                    if(end-start>=minimum)spans.Add(new Span{start=start,end=end});
                    start=-1;
                }
            }
        }

        public static void Build(RegionAtlasPlan plan,AtlasBridgeProfile cfg,int region,TrainRailSpline spline,List<Span> spans,AtlasMesh steel)
        {
            foreach(var span in spans){
                int bays=Mathf.CeilToInt(span.Length/cfg.bayLength);
                for(int bay=0;bay<bays;bay++){
                    float a=Mathf.Lerp(span.start,span.end,bay/(float)bays),b=Mathf.Lerp(span.start,span.end,(bay+1f)/bays);
                    Panel(a,b,bay);
                }
                void Panel(float a,float b,int bay){
                    spline.Sample((a+b)*.5f,out var mid,out _);
                    if(!plan.Coordinates(mid,out int owner,out _,out _)||owner!=region)return;
                    spline.Sample(a,out var pa,out var da);spline.Sample(b,out var pb,out var db);
                    // Shorten curved panels instead of leaving an unsupported opening in the side truss.
                    if(Vector3.Dot(da.normalized,db.normalized)<.95f&&b-a>.75f){
                        float split=(a+b)*.5f;Panel(a,split,bay);Panel(split,b,bay+1);return;
                    }
                    var ra=Vector3.Cross(Vector3.up,da).normalized*(cfg.halfWidth+.12f);
                    var rb=Vector3.Cross(Vector3.up,db).normalized*(cfg.halfWidth+.12f);
                    float ha=Height(a),hb=Height(b);
                    foreach(float side in new[]{-1f,1f}){
                        var footA=pa+ra*side+Vector3.up*.08f;var footB=pb+rb*side+Vector3.up*.08f;
                        var topA=pa+ra*side+Vector3.up*ha;var topB=pb+rb*side+Vector3.up*hb;
                        Beam(steel,topA,topB,cfg.memberWidth*1.3f);
                        Beam(steel,footA,topA,cfg.memberWidth*1.15f);
                        Beam(steel,footB,topB,cfg.memberWidth*1.15f);
                        if(bay%2==0)Beam(steel,footA,topB,cfg.memberWidth);
                        else Beam(steel,topA,footB,cfg.memberWidth);
                    }
                }
                float Height(float arc){float ramp=Mathf.Clamp01(Mathf.Min(arc-span.start,span.end-arc)/cfg.bayLength);
                    return Mathf.Lerp(cfg.sideHeight,cfg.longSpanHeight,ramp);}
            }
        }

        public static void Pier(AtlasMesh concrete,Vector3 p,Vector3 tangent,float bottom,float top,float halfWidth)
        {
            var rotation=Quaternion.LookRotation(new Vector3(tangent.x,0,tangent.z));
            // Six faces with a wider foot and narrow neck echo the map's hexagonal ground.
            for(int k=0;k<6;k++){
                float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
                Vector3 Ring(float angle,float r,float y)=>new Vector3(p.x,y,p.z)+rotation*new Vector3(Mathf.Cos(angle)*r,0,Mathf.Sin(angle)*r*1.45f);
                concrete.Quad(Ring(a,.48f,bottom),Ring(a,.32f,top),Ring(b,.32f,top),Ring(b,.48f,bottom));
                concrete.Triangle(new Vector3(p.x,top,p.z),Ring(b,.32f,top),Ring(a,.32f,top));
            }
            concrete.Box(new Vector3(p.x,top-.07f,p.z),new Vector3(halfWidth*2,.22f,.7f),rotation);
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width)=>
            mesh.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
