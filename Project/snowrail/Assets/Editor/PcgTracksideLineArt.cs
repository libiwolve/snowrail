using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
namespace Snowrail.ArtTools
{
    public static class PcgTracksideLineArt
    {
        [Serializable]public sealed class Pole {public float arc;public Vector3 root,top,across;public bool fallen;public int step;}
        public static List<Pole> Plan(MapData map,MapProtectedSurface surface,RailCurveSource rail,PcgTracksideLineProfile profile){
            if(profile.spacing<12||profile.height<2||profile.lateralOffset<3)throw new ArgumentException("Invalid line profile");
            var curve=rail.Curves[0];var points=new Vector3[curve.p.Length/3];
            for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[3*i],curve.p[3*i+1],curve.p[3*i+2])-rail.RootOffset;
            var spline=new TrainRailSpline(points,curve.step,1,0,0,0);var result=new List<Pole>();int step=0;
            for(float s=profile.spacing;s<curve.length-profile.spacing;s+=profile.spacing,step++){
                var railPoint=spline.PositionAt(s);var forward=(spline.PositionAt(s+1)-spline.PositionAt(s-1)).normalized;forward.y=0;forward.Normalize();
                var side=Vector3.Cross(Vector3.up,forward)*(profile.leftSide?-1:1);
                var root=railPoint+side*profile.lateralOffset;
                var cell=PcgWorldTerrainGeometry.SampleCell(map,root.x,root.z);
                if(cell.HasWater||map.Placement.Blocks(root.x,root.z,false,1.25f)||!surface.TrySample(root.x,root.z,out root.y))continue;
                bool fallen=s>=profile.fallenArcRange.x&&s<=profile.fallenArcRange.y;
                var top=root+Vector3.up*profile.height;
                if(fallen){
                    top=root+side*(profile.height*.93f)+forward*.8f;
                    var endCell=PcgWorldTerrainGeometry.SampleCell(map,top.x,top.z);
                    if(endCell.HasWater||map.Placement.Blocks(top.x,top.z,false,1.25f)||!surface.TrySample(top.x,top.z,out top.y))continue;
                    root.y+=.16f;top.y+=.3f;
                }
                result.Add(new Pole{arc=s,root=root,top=top,across=side,fallen=fallen,step=step});
            }
            return result;
        }
        public static Mesh Build(List<Pole> poles,PcgTracksideLineProfile p){
            var b=new JourneyArtGeometry.Builder();Pole previous=null;
            foreach(var pole in poles){
                b.Beam(pole.root-Vector3.up*.2f,pole.top,.13f,p.wood);
                b.Beam(pole.top-pole.across*1.05f,pole.top+pole.across*1.05f,.095f,p.wood);
                if(!pole.fallen)b.Beam(pole.top-pole.across*1.05f+Vector3.up*.09f,pole.top+pole.across*1.05f+Vector3.up*.09f,.045f,p.snow);
                foreach(float side in new[]{-.8f,.8f})b.Beam(pole.top+pole.across*side,pole.top+pole.across*side+Vector3.up*.22f,.085f,p.metal);
                if(previous!=null&&pole.step==previous.step+1&&!pole.fallen&&!previous.fallen){
                    foreach(float side in new[]{-.8f,.8f}){
                        var a=previous.top+previous.across*side+Vector3.up*.2f;var c=pole.top+pole.across*side+Vector3.up*.2f;
                        var last=a;
                        for(int i=1;i<=12;i++){float t=i/12f;var next=Vector3.Lerp(a,c,t)-Vector3.up*(4*t*(1-t)*p.sag);b.Beam(last,next,.023f,p.metal);last=next;}
                    }
                }
                if(pole.fallen){var a=pole.top;var c=a+pole.across*2.1f-Vector3.up*.08f;b.Beam(a,c,.025f,p.metal);}
                previous=pole;
            }
            return b.Mesh("OldTracksideLine");
        }
        public static bool ClearsTree(PcgForestTree tree,List<Pole> poles){
            float radius=tree.height*.4f+.4f;
            for(int i=0;i<poles.Count;i++){
                var a=poles[i];if(Distance(tree.position,a.root,a.fallen?a.top:a.root)<radius)return false;
                if(i>0&&!a.fallen&&!poles[i-1].fallen&&a.step==poles[i-1].step+1&&Distance(tree.position,poles[i-1].root,a.root)<radius)return false;
            }
            return true;
        }
        static float Distance(Vector3 p,Vector3 a,Vector3 b){
            var ap=new Vector2(p.x-a.x,p.z-a.z);var ab=new Vector2(b.x-a.x,b.z-a.z);
            float t=ab.sqrMagnitude<.001f?0:Mathf.Clamp01(Vector2.Dot(ap,ab)/ab.sqrMagnitude);return (ap-ab*t).magnitude;
        }
    }
}
