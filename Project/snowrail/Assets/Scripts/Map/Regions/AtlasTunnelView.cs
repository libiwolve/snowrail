using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasTunnelView
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile p,int region,Transform root){
            AtlasTunnels.RequireProfile(plan,p);if(plan.tunnels==null)return;
            foreach(var t in plan.tunnels){if(t.regionIndex!=region)continue;var cfg=p.tunnels;
                var holder=new GameObject("山口铁路隧道 ["+t.id+"]");holder.transform.SetParent(root,false);
                var stone=new AtlasMesh();var snow=new AtlasMesh();var lining=new AtlasMesh();var trim=new AtlasMesh();
                Vector3[] last=null;
                for(int i=0;i<t.path.Length;i++){
                    var rail=t.path[i];var dir=t.path[Mathf.Min(i+1,t.path.Length-1)]-t.path[Mathf.Max(0,i-1)];dir.y=0;dir.Normalize();var right=Vector3.Cross(Vector3.up,dir);
                    var inner=new[]{rail-right*t.halfWidth-Vector3.up*.7f,rail-right*t.halfWidth+Vector3.up*t.wallSpring,rail-right*t.halfWidth*.57f+Vector3.up*t.clearance,rail+right*t.halfWidth*.57f+Vector3.up*t.clearance,rail+right*t.halfWidth+Vector3.up*t.wallSpring,rail+right*t.halfWidth-Vector3.up*.7f};
                    if(last!=null)for(int k=0;k<5;k++)lining.Quad(last[k+1],inner[k+1],inner[k],last[k]);
                    if(i==0||i==t.path.Length-1){
                        // A compact masonry face, below the hex roof slab; the far face reverses winding.
                        var outer=new[]{rail-right*(t.halfWidth+.55f)-Vector3.up*.7f,rail-right*(t.halfWidth+.55f)+Vector3.up*(t.clearance+.3f),rail-right*t.halfWidth*.57f+Vector3.up*(t.clearance+.3f),rail+right*t.halfWidth*.57f+Vector3.up*(t.clearance+.3f),rail+right*(t.halfWidth+.55f)+Vector3.up*(t.clearance+.3f),rail+right*(t.halfWidth+.55f)-Vector3.up*.7f};
                        for(int k=0;k<5;k++){
                            if(i==0)stone.Quad(inner[k+1],inner[k],outer[k],outer[k+1]);else stone.Quad(inner[k],inner[k+1],outer[k+1],outer[k]);
                            int count=Mathf.CeilToInt(Vector3.Distance(inner[k],inner[k+1])/.5f);
                            for(int n=0;n<count;n++){var a=Vector3.Lerp(inner[k],inner[k+1],(n+.03f)/count);var b=Vector3.Lerp(inner[k],inner[k+1],(n+.97f)/count);var outward=(a+b)*.5f-(rail+Vector3.up*.9f);outward-=dir*Vector3.Dot(outward,dir);outward.Normalize();Beam(trim,a+outward*.12f,b+outward*.12f,.22f);}
                        }
                        // Close the space between the masonry frame and clipped hex shoulders.
                        // These cheeks stay wholly outside the bore and do not change clearance.
                        foreach(float side in new[]{-1f,1f}){
                            float innerSide=t.halfWidth+.55f;
                            var near=rail+right*(side*innerSide);var far=rail+right*(side*cfg.shoulderWidth);
                            var floors=t.caps.Where(c=>Mathf.Abs(Vector3.Dot(c.center-rail,dir))<plan.hexRadius*2).Select(c=>c.floor);
                            float bottom=Mathf.Min(rail.y-.7f,floors.DefaultIfEmpty(rail.y-.7f).Min()),top=rail.y+t.clearance+.3f;
                            var a=near;var b=far;var c=far;var d=near;a.y=b.y=bottom;c.y=d.y=top;
                            stone.Quad(a,b,c,d);stone.Quad(d,c,b,a);
                        }
                    }last=inner;
                }
                foreach(var cap in t.caps){var polygon=cap.outline;var center=polygon.Aggregate(Vector3.zero,(a,b)=>a+b)/polygon.Length;center.y=cap.surface;
                    for(int k=0;k<polygon.Length;k++){
                        var a=polygon[k];var b=polygon[(k+1)%polygon.Length];a.y=b.y=cap.surface;snow.Triangle(center,b,a);
                        var edge=(a+b)*.5f;AtlasTunnels.Nearest(t,edge,out _,out float distance);
                        float bottom=distance>t.halfWidth+plan.hexRadius?Mathf.Min(cap.floor,cap.underside):cap.underside;
                        var ad=a;var bd=b;ad.y=bd.y=bottom;stone.Quad(a,b,bd,ad);
                    }
                }
                stone.Build("六边洞顶岩层与洞口",holder.transform,cfg.rock);snow.Build("同源六边洞顶雪地",holder.transform,cfg.snow);lining.Build("六边洞壁内衬",holder.transform,cfg.lining);trim.Build("分块洞口石圈",holder.transform,cfg.portal);
            }
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float size)=>mesh.Box((a+b)*.5f,new Vector3(size,size,(a-b).magnitude),Quaternion.LookRotation(b-a));
    }
}
