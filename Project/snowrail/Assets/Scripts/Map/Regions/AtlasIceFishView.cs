using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasIceFishView
    {
        public static AtlasIceFish At(RegionAtlasPlan p,int region,int col,int row){
            int id=(p.regions[region].z*p.cellRows+row)*p.regionColumns*p.cellColumns+p.regions[region].x*p.cellColumns+col;
            return Array.Find(p.iceFishing??Array.Empty<AtlasIceFish>(),v=>v.centerCell==id);
        }
        public static void Cut(AtlasMesh ice,AtlasMesh wall,AtlasMesh water,AtlasIceFish f,Vector3[] corners){
            var center=f.position;var bottom=center-Vector3.up*.22f;
            for(int k=0;k<6;k++){
                int n=(k+1)%6;
                var a=center+(corners[k]-center).normalized*f.radius;
                var b=center+(corners[n]-center).normalized*f.radius;
                ice.Quad(corners[n],corners[k],a,b);
                wall.Quad(b,a,a-Vector3.up*.22f,b-Vector3.up*.22f);
                water.Triangle(bottom,b-Vector3.up*.22f,a-Vector3.up*.22f);
            }
        }
        public static void Build(RegionAtlasPlan p,RegionAtlasProfile profile,int region,Transform root){
            foreach(var f in p.iceFishing??Array.Empty<AtlasIceFish>()){
                if(f.regionIndex!=region)continue;
                var g=UnityEngine.Object.Instantiate(profile.iceFish.gear,root);
                g.name="冰岸捕鱼工具 ["+f.id+"]";g.transform.SetPositionAndRotation(f.position,Quaternion.Euler(0,f.yaw,0));g.transform.localScale=Vector3.one*p.hexRadius;
                BuildBank(p,profile,f,root);
            }
        }
        public static GameObject BuildBank(RegionAtlasPlan p,RegionAtlasProfile profile,AtlasIceFish f,Transform root){
            if(!profile.iceFish.bankGear)return null;
            var g=UnityEngine.Object.Instantiate(profile.iceFish.bankGear,root);
            g.name="湖岸挡风架 ["+f.id+"]";
            g.transform.SetPositionAndRotation(f.bank-Vector3.up*profile.iceFish.bankSnowInset*p.hexRadius,Quaternion.Euler(0,f.yaw,0));g.transform.localScale=Vector3.one*p.hexRadius;
            return g;
        }
    }
}
