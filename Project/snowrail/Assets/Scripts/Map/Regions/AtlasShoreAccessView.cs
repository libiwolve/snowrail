using System;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // Existing snow terraces remain intact. Steep joins get short service steps on
    // the lower hex, with landings at the actual two elevations. No walking controller.
    public static class AtlasShoreAccessView
    {
        public static string Name(AtlasSite s)=>"渔村下岸木阶 ["+s.id+"]";
        public static GameObject Build(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,Transform parent){
            var cfg=profile.shoreAccess;if(!cfg||!cfg.enabledLayer)return null;GameObject root=null;
            foreach(var site in plan.sites.Where(s=>s.regionIndex==data.index)){
                var path=AtlasShoreAccess.Find(plan,profile,data,field,site);if(path==null)continue;
                if(!root){root=new GameObject("河岸作业连接");root.transform.SetParent(parent,false);}
                var holder=new GameObject(Name(site));holder.transform.SetParent(root.transform,false);
                var wood=new AtlasMesh();var snow=new AtlasMesh();var worn=new AtlasMesh();
                float half=cfg.halfWidth;
                void Beam(Vector3 a,Vector3 b,float width){wood.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));}
                for(int i=0;i<path.Length;i++){
                    var center=path[i]+Vector3.up*.018f;
                    for(int j=Mathf.Max(0,i-1);j<=Mathf.Min(path.Length-1,i+1);j++){
                        if(i==j)continue;var edge=(path[j]+path[i])*.5f;edge.y=center.y;
                        var side=Vector3.Cross(Vector3.up,(edge-center).normalized)*half;
                        worn.Quad(center-side,edge-side,edge+side,center+side);
                    }
                    for(int k=0;k<6;k++){float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
                        worn.Triangle(center,center+new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*half,center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*half);}
                    if(i==0)continue;
                    var aPoint=path[i-1];var bPoint=path[i];float rise=Mathf.Abs(aPoint.y-bPoint.y);
                    if(rise<=.26f)continue;
                    var high=aPoint.y>bPoint.y?aPoint:bPoint;var low=aPoint.y>bPoint.y?bPoint:aPoint;
                    var direction=low-high;direction.y=0;direction.Normalize();var right=Vector3.Cross(Vector3.up,direction);
                    var edgePoint=(high+low)*.5f;edgePoint.y=high.y+.14f;
                    float run=Mathf.Sqrt(3)*plan.hexRadius*.84f;
                    int steps=Mathf.CeilToInt(rise/cfg.treadRise);
                    var bottom=edgePoint+direction*run-Vector3.up*rise;
                    var rot=Quaternion.LookRotation(direction);
                    // Top landing meets the high cell; every tread below it lies on the lower cell.
                    wood.Box(edgePoint-direction*.13f,new Vector3(half*2+.08f,.09f,.30f),rot);
                    for(int k=0;k<steps;k++){
                        float t=(k+.5f)/steps;
                        var at=edgePoint+direction*(run*t)-Vector3.up*(rise*(k+1)/steps);
                        wood.Box(at,new Vector3(half*2+.08f,.09f,run/steps+.035f),rot);
                        if(k%3==0)snow.Box(at+right*half*.55f+Vector3.up*.057f,new Vector3(half*.7f,.025f,run/steps*.72f),rot);
                    }
                    foreach(float sign in new[]{-1f,1f})Beam(edgePoint+right*half*sign-Vector3.up*.14f,bottom+right*half*sign-Vector3.up*.14f,.10f);
                    // One handrail and grounded lower posts, leaving the work side open.
                    var topPost=edgePoint+right*(half+.06f)-direction*.12f;var foot=bottom+right*(half+.06f);
                    Beam(topPost-Vector3.up*.18f,topPost+Vector3.up*.73f,.075f);
                    Beam(new Vector3(foot.x,field.HeightAt(foot)-.04f,foot.z),foot+Vector3.up*.73f,.075f);
                    Beam(topPost+Vector3.up*.70f,foot+Vector3.up*.70f,.075f);
                }
                worn.Build("常走的岸边雪迹",holder.transform,cfg.packedSnow);
                wood.Build("短木阶与扶手",holder.transform,profile.landscape.timber);
                snow.Build("踏板边缘薄雪",holder.transform,profile.landscape.snow);
            }
            return root;
        }
    }
}
