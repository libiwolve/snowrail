using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasImpactView
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,RegionAtlasField field,Transform parent){
            if(plan.impacts==null)return;
            foreach(var s in plan.impacts){if(s.regionIndex!=region)continue;
                var root=new GameObject("核坑军址 ["+s.id+"]").transform;root.SetParent(parent,false);
                var concrete=new AtlasMesh();var iron=new AtlasMesh();var snow=new AtlasMesh();
                var origin=s.basePosition;origin.y=field.HeightAt(origin);var q=Quaternion.Euler(0,s.yaw,0);
                if(profile.impact.siloExterior){
                    float r=profile.impact.siloFoundationRadius,top=origin.y;
                    Vector3 Corner(int k){float a=k*Mathf.PI/3;return origin+q*new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);}
                    for(int k=0;k<6;k++)top=Mathf.Max(top,field.HeightAt(Corner(k)),field.HeightAt((Corner(k)+Corner(k+1))*.5f));
                    top+=.08f;
                    // Exposed buried foundation follows the crater wall; the collar itself stays level.
                    for(int k=0;k<6;k++){
                        var a=Corner(k);var b=Corner(k+1);var at=a;var bt=b;at.y=bt.y=top;
                        a.y=field.HeightAt(a)-.3f;b.y=field.HeightAt(b)-.3f;
                        concrete.Quad(a,at,bt,b);concrete.Quad(b,bt,at,a);
                        var center=origin;center.y=top;concrete.Triangle(center,bt,at);
                    }
                    var model=UnityEngine.Object.Instantiate(profile.impact.siloExterior,root);
                    model.name="旧发射井 · 错盖与倒架";model.transform.SetPositionAndRotation(new Vector3(origin.x,top,origin.z),q);
                }else{
                // Legacy scenes retain their original exterior if no template was assigned.
                for(int k=0;k<6;k++){
                    float a=(30+k*60)*Mathf.Deg2Rad;var point=origin+q*new Vector3(Mathf.Cos(a)*2,.35f,Mathf.Sin(a)*2);
                    concrete.Box(point,new Vector3(2.1f,.7f,.4f),q*Quaternion.Euler(0,-30-k*60,0));
                }
                iron.Box(origin+q*new Vector3(-.8f,.18f,0),new Vector3(1.5f,.2f,3),q*Quaternion.Euler(0,20,8));
                concrete.Box(origin+q*new Vector3(2,.55f,2),new Vector3(2.8f,.25f,2.2f),q*Quaternion.Euler(15,-10,20));
                snow.Box(origin+q*new Vector3(2,.7f,2),new Vector3(1.9f,.05f,1.6f),q*Quaternion.Euler(15,-10,20));
                var wall=origin+q*new Vector3(-4,0,2.7f);wall.y=field.HeightAt(wall);
                concrete.Box(wall+Vector3.up*.9f,new Vector3(.4f,1.8f,4),q);
                concrete.Box(wall+q*new Vector3(1.5f,.55f,1.7f),new Vector3(3,.95f,.4f),q);
                }
                // Sparse broken wire around the crater: deliberate missing sections, collapsed posts, no force field.
                if(profile.impact.ruinFence)AtlasRuinFenceView.Build(iron,s,field,profile.impact.ruinFence);
                else{
                int count=24;float radius=s.radius+3;
                Vector3 FencePoint(int k){float a=k*Mathf.PI*2/count;var p=s.position+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius;p.y=field.HeightAt(p);return p;}
                for(int k=0;k<count;k++){
                    var a=FencePoint(k);if(field.RailDistance(a)<3)continue;
                    bool fallen=k%7==2;var top=a+(fallen?new Vector3(1.1f,.35f,.4f):Vector3.up*1.5f);Beam(iron,a,top,.07f);
                    if(k%5==1||k%7==2)continue;var b=FencePoint((k+1)%count);if(field.RailDistance(b)<3)continue;
                    for(int wire=0;wire<3;wire++)Beam(iron,a+Vector3.up*(.3f+wire*.4f),b+Vector3.up*(.25f+wire*.4f),.025f);
                }
                }
                concrete.Build("旧军事井口与断墙",root,profile.impact.concrete);iron.Build("开裂井盖与破铁丝网",root,profile.impact.rust);snow.Build("军用残迹积雪",root,profile.landscape.snow);
            }
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width)=>mesh.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
