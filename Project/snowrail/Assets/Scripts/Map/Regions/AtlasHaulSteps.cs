using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // The sled stops on dry ground. Short hand-carry steps meet a raised station shoulder.
    public static class AtlasHaulSteps
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasLogHaulProfile cfg,AtlasRegionData data,AtlasSite site,Vector3 foot,Transform root){
            var line=AtlasStationAccess.ServingLine(plan,site.id);
            var rail=AtlasRailGeometry.At(line,RegionAtlasPlan.ClosestArc(line,foot));
            float rise=rail.y-.15f-foot.y;if(rise<=.26f)return;
            var dir=rail-foot;dir.y=0;float distance=dir.magnitude;dir/=distance;
            // Station furniture remains outside train clearance, including around a curve.
            const float landingDepth=.44f;float run=distance-1.36f-landingDepth;if(run<.25f)return;
            var alongRail=Vector3.Cross(Vector3.up,dir);var landingRotation=Quaternion.LookRotation(dir);
            var walk=dir*run+alongRail*.9f;float treadRun=walk.magnitude;walk/=treadRun;
            var right=Vector3.Cross(Vector3.up,walk);var rotation=Quaternion.LookRotation(walk);
            float width=cfg.halfWidth*2;int count=Mathf.CeilToInt(rise/.24f);
            var top=foot+walk*treadRun+Vector3.up*rise;
            var landingCenter=top+dir*landingDepth*.5f;
            // All sample points lie within this conservative square around the foot.
            // Collect intersecting rail segments once, not all world rails for each stair sample.
            float reach=treadRun+width+landingDepth+1.85f,railReach=reach+1.25f;
            var rails=new List<(Vector2 a,Vector2 d,float lengthSquared)>();
            foreach(var track in plan.RailLines())for(int i=1;i<track.Length;i++){
                var a=new Vector2(track[i-1].x,track[i-1].z);var b=new Vector2(track[i].x,track[i].z);
                if(foot.x<Mathf.Min(a.x,b.x)-railReach||foot.x>Mathf.Max(a.x,b.x)+railReach||
                    foot.z<Mathf.Min(a.y,b.y)-railReach||foot.z>Mathf.Max(a.y,b.y)+railReach)continue;
                var d=b-a;rails.Add((a,d,Mathf.Max(.00001f,d.sqrMagnitude)));
            }
            var available=AtlasLateTraceSpace.LocalAvailability(plan,foot,reach,.1f);
            bool ClearOfRail(Vector3 point){var q=new Vector2(point.x,point.z);
                foreach(var e in rails){float t=Mathf.Clamp01(Vector2.Dot(q-e.a,e.d)/e.lengthSquared);
                    if(Mathf.Sqrt((q-e.a-t*e.d).sqrMagnitude)<1.25f)return false;}
                return true;
            }
            // A different seed can put a water cell, another rail or the region edge at this landing.
            // Keep the snow mark on its verified dry approach and omit the furniture there.
            for(int i=0;i<=4;i++)for(int j=-1;j<=1;j++){
                if(!DryClear(foot+walk*(treadRun*i/4)+right*(j*width*.5f))||
                    !DryClear(landingCenter+alongRail*((i/4f-.5f)*1.85f)+dir*(j*landingDepth*.5f)))return;
            }
            var wood=new AtlasMesh();var snow=new AtlasMesh();bool supported=true;
            for(int i=0;i<count;i++){
                var at=foot+walk*(treadRun*(i+.5f)/count)+Vector3.up*(rise*(i+1)/count);
                wood.Box(at,new Vector3(width,.08f,treadRun/count),rotation);
                if(i%2==0)snow.Box(at+right*width*.25f+Vector3.up*.05f,new Vector3(width*.25f,.02f,treadRun/count*.7f),rotation);
            }
            // A short unloading bench alongside the track, with four planted supports.
            // Turn the stair along the track for enough tread depth instead of a steep ladder.
            for(int i=0;i<3;i++)wood.Box(landingCenter+dir*((i-1)*landingDepth/3),new Vector3(1.85f,.10f,landingDepth/3-.012f),landingRotation);
            foreach(float side in new[]{-.78f,.78f})foreach(float end in new[]{-.14f,.14f}){
                var post=landingCenter+alongRail*side+dir*end;Beam(Ground(post),post-Vector3.up*.04f,.09f);
            }
            snow.Box(landingCenter+alongRail*.62f+Vector3.up*.064f,new Vector3(.40f,.025f,.30f),landingRotation);
            foreach(float sign in new[]{-1f,1f}){
                var a=foot+right*width*.41f*sign;var b=top+right*width*.41f*sign;
                Beam(a-Vector3.up*.06f,b-Vector3.up*.06f,.075f);
                Beam(Ground(b),b-Vector3.up*.08f,.075f);
            }
            // Single low handrail leaves the carrying side open.
            var h0=foot+right*(width*.5f-.05f);var h1=top+right*(width*.5f-.05f)-dir*.05f;
            Beam(Ground(h0),h0+Vector3.up*.7f,.06f);Beam(Ground(h1),h1+Vector3.up*.7f,.06f);
            Beam(h0+Vector3.up*.7f,h1+Vector3.up*.7f,.06f);
            if(!supported)return;
            wood.Build("站旁搬运木踏步",root,p.landscape.timber);snow.Build("踏步边缘残雪",root,p.landscape.snow);
            bool DryClear(Vector3 point){
                if(!plan.Coordinates(point,out int ri,out int x,out int z)||ri!=data.index)return false;
                var c=data.cells[z*plan.cellColumns+x];return !c.water&&!c.tree&&string.IsNullOrEmpty(c.traceId)&&
                    string.IsNullOrEmpty(c.impactId)&&string.IsNullOrEmpty(c.reportId)&&string.IsNullOrEmpty(c.routeDamageId)&&
                    (string.IsNullOrEmpty(c.siteId)||c.siteId==site.id)&&!plan.InRailGap(point)&&
                    available(point)&&ClearOfRail(point);
            }
            Vector3 Ground(Vector3 point){
                if(!plan.Coordinates(point,out int ri,out int x,out int z)||ri!=data.index||data.cells[z*plan.cellColumns+x].water){supported=false;return point;}
                return new Vector3(point.x,data.cells[z*plan.cellColumns+x].groundHeight-.025f,point.z);
            }
            void Beam(Vector3 a,Vector3 b,float w){if((b-a).sqrMagnitude>.000001f)wood.Box((a+b)*.5f,new Vector3(w,w,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));}
        }
    }
}
