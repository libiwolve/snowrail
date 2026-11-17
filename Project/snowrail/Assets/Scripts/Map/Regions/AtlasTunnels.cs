using System;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasTunnels
    {
        public static AtlasTunnelCap Cap(RegionAtlasPlan plan,int region,int col,int row){
            if(plan.tunnels==null||plan.tunnels.Length==0)return null;
            int id=(plan.regions[region].z*plan.cellRows+row)*plan.cellColumns*plan.regionColumns+plan.regions[region].x*plan.cellColumns+col;
            foreach(var t in plan.tunnels)if(t.regionIndex==region){int i=Array.BinarySearch(t.footprint,id);if(i>=0)return t.caps[i];}return null;
        }
        public static bool InBore(AtlasRailTunnel t,Vector3 p){
            if(!Nearest(t,p,out var rail,out float distance))return false;
            return distance<=t.halfWidth+.15f&&p.y>=rail.y-1&&p.y<rail.y+t.clearance;
        }
        public static bool Nearest(AtlasRailTunnel t,Vector3 p,out Vector3 rail,out float distance){
            rail=Vector3.zero;distance=float.PositiveInfinity;bool found=false;
            for(int i=1;i<t.path.Length;i++){
                var a=t.path[i-1];var d=t.path[i]-a;var v=new Vector2(d.x,d.z);var q=new Vector2(p.x-a.x,p.z-a.z);
                float f=Vector2.Dot(q,v)/Mathf.Max(.000001f,v.sqrMagnitude);
                if((i==1&&f<0)||(i==t.path.Length-1&&f>1))continue;
                f=Mathf.Clamp01(f);float dist=(q-v*f).magnitude;
                if(dist<distance){distance=dist;rail=Vector3.Lerp(a,t.path[i],f);found=true;}
            }return found;
        }
        public static float GroundForMesh(RegionAtlasPlan plan,int region,int col,int row,float ordinary)=>Cap(plan,region,col,row)?.floor??ordinary;
        public static void RequireProfile(RegionAtlasPlan plan,RegionAtlasProfile p){
            if(plan.tunnels==null||plan.tunnels.Length==0)return;
            if(!p.tunnels)throw new InvalidOperationException("保存世界包含铁路隧道，但缺少隧道表现配置。");p.tunnels.Validate();
        }
    }
}
