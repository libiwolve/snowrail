using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasRouteDamageView
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,RegionAtlasField field,Transform parent)
        {
            var settings=profile.routeDamage;if(!settings||!settings.showRemains)return;
            foreach(var d in plan.routeDamage??Array.Empty<AtlasRouteDamage>()){
                if(d.regionIndex!=region)continue;
                var root=new GameObject(d.Summary+" ["+d.id+"]").transform;root.SetParent(parent,false);
                var rock=new AtlasMesh();var iron=new AtlasMesh();var wood=new AtlasMesh();var snow=new AtlasMesh();
                bool blast=d.kind==AtlasRouteDamageKind.MilitaryBlast;var rotation=Quaternion.Euler(0,d.yaw,0);
                var random=new System.Random(unchecked(plan.seed+d.legIndex*173+d.choice*29));
                // Debris sits on the same sampled hex surface exported to exploration.
                Vector3 Ground(float x,float z){var p=d.position+rotation*new Vector3(x,0,z);p.y=field.HeightAt(p);return p;}
                for(int i=0;i<settings.rubbleCount;i++){
                    float a=(float)random.NextDouble()*Mathf.PI*2,r=Mathf.Sqrt((float)random.NextDouble())*(d.radius-1.6f);
                    var p=Ground(Mathf.Cos(a)*r,Mathf.Sin(a)*r);float size=settings.rubbleSize*(.5f+(float)random.NextDouble());
                    HexChunk(rock,p-Vector3.up*.08f,size,size*(blast?.5f:.8f),i*39);
                    if(i%3==0)HexChunk(snow,p+Vector3.up*(size*(blast?.5f:.8f)-.025f),size*.77f,.08f,i*39);
                }
                for(int i=0;i<7;i++){
                    float x=(i%2==0?-1:1)*(blast?1.65f:.9f),z=(i-3)*(d.radius-1.8f)/3;
                    wood.Box(Ground(x,z)+Vector3.up*.09f,new Vector3(1.3f,.18f,.22f),rotation*Quaternion.Euler(0,i*29,0));
                }
                // Four splayed rail ends attach to the retained alignment, not a decorative parallel track.
                var leg=plan.legs[d.legIndex];var line=leg.Branch(d.choice);float arc=leg.BreakArc(d.choice);
                foreach(float sign in new[]{-1f,1f}){
                    float edgeArc=arc+sign*(d.radius+.3f);
                    var tangent=AtlasRailGeometry.At(line,edgeArc+.2f)-AtlasRailGeometry.At(line,edgeArc-.2f);
                    tangent.y=0;var right=Vector3.Cross(Vector3.up,tangent.normalized);
                    foreach(float side in new[]{-.38f,.38f}){
                        var edge=AtlasRailGeometry.At(line,edgeArc)+right*side+Vector3.up*.06f;
                        var loose=AtlasRailGeometry.At(line,arc+sign*(d.radius-2.1f))+right*(side+(blast?side*3:side));
                        loose.y=Mathf.Max(field.HeightAt(loose)+.2f,edge.y-(blast?1.3f:1.8f));
                        var kink=Vector3.Lerp(edge,loose,.53f)+Vector3.up*.3f;
                        Beam(iron,edge,kink,.14f);Beam(iron,kink,loose,.14f);
                        // A broken half-sleeper remains attached to each rail; the missing middle stays open.
                        var fastener=Vector3.Lerp(edge,kink,.8f)-Vector3.up*.15f;
                        var tip=fastener+right*Mathf.Sign(side)*.48f-Vector3.up*(blast?.42f:.26f);
                        Beam(wood,fastener-right*Mathf.Sign(side)*.16f,tip,.19f);
                    }
                }
                if(!blast){
                    if(settings.showRetainingPanels)
                        AtlasFailedRetainingWall.Build(d,settings,Ground,rotation,rock,iron,snow);
                    // Disconnected retaining blocks remain low inside the failed railbed.
                    foreach(float side in new[]{-1f,1f})for(int i=0;i<3;i++){
                        float z=side*(d.radius-1.5f-i*.9f);var p=Ground(side*1.55f,z);
                        rock.Box(p+Vector3.up*(.38f-i*.06f),new Vector3(.45f,.75f-i*.12f,.7f),rotation*Quaternion.Euler(0,i*12,0));
                    }
                }else{
                    var p=Ground(2.1f,-1.1f);iron.Box(p+Vector3.up*.18f,new Vector3(1.2f,.24f,1.7f),rotation*Quaternion.Euler(0,27,0));
                    Beam(iron,Ground(-2,-1)+Vector3.up*.2f,Ground(-1.6f,2.2f)+Vector3.up*.2f,.15f);
                }
                // Broken utility pole is supported at both ends on the uneven surface.
                var aPole=Ground(2.6f,-2);var bPole=Ground(2.5f,1.5f);
                Beam(wood,aPole+Vector3.up*.12f,bPole+Vector3.up*.12f,.2f);
                Beam(wood,bPole+rotation*Vector3.right*.6f+Vector3.up*.2f,bPole-rotation*Vector3.right*.6f+Vector3.up*.2f,.12f);
                rock.Build("断裂护坡碎块",root,blast?profile.impact.ash:settings.concrete);
                iron.Build(blast?"爆炸撕裂钢轨":"下坠的断轨",root,settings.rust);
                wood.Build("碎枕木与倒杆",root,blast?settings.charredWood:profile.landscape.timber);
                snow.Build("残骸上的六边积雪",root,profile.landscape.snow);
            }
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        static void HexChunk(AtlasMesh mesh,Vector3 p,float radius,float height,float yaw){
            for(int i=0;i<6;i++){
                float a=(yaw+i*60)*Mathf.Deg2Rad,b=(yaw+(i+1)*60)*Mathf.Deg2Rad;
                var u=p+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);var v=p+new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius);
                var tu=p+(u-p)*.7f+Vector3.up*height;var tv=p+(v-p)*.7f+Vector3.up*height;
                mesh.Triangle(p+Vector3.up*height,tv,tu);mesh.Quad(u,v,tv,tu);
            }
        }
    }
}
