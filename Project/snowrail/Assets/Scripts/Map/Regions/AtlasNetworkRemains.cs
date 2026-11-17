using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasNetworkRemains
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,RegionAtlasField field,Transform root){
            if(!plan.UsesRailNetwork)return;
            var iron=new AtlasMesh();var wood=new AtlasMesh();var rock=new AtlasMesh();var snow=new AtlasMesh();
            foreach(var hazard in plan.railNetwork.hazards){
                var edge=plan.railNetwork.edges.Single(e=>e.id==hazard.edgeId);
                if(hazard.kind==AtlasNetworkHazardKind.Landslide){
                    if(hazard.regionIndex!=region)continue;
                    if(profile.routeDamage.irregularRockfall){AtlasRockfallView.Build(plan,profile.routeDamage,hazard,field,rock,snow,iron,wood);continue;}
                    var downhill=hazard.position-hazard.uphillSource;downhill.y=0;var right=Vector3.Cross(Vector3.up,downhill.normalized);
                    for(int i=0;i<27;i++){
                        float t=(i%9)/8f;var p=Vector3.Lerp(hazard.uphillSource,hazard.position+downhill.normalized*2,t)+right*((i/9-1)*(1.1f+t*1.3f));
                        p.y=field.HeightAt(p);float radius=.65f+(i*17%11)*.09f,height=.55f+(i*7%9)*.16f;
                        Chunk(rock,p-Vector3.up*.1f,radius,height,i*23);Chunk(snow,p+Vector3.up*(height-.05f),radius*.7f,.09f,i*23);
                    }
                    continue;
                }
                foreach(bool end in new[]{false,true}){
                    float arc=end?hazard.toArc:hazard.fromArc;var center=AtlasRailGeometry.At(edge.points,arc);
                    if(!plan.Coordinates(center,out int owner,out _,out _)||owner!=region)continue;
                    var along=(AtlasRailGeometry.At(edge.points,arc+.25f)-AtlasRailGeometry.At(edge.points,arc-.25f)).normalized;
                    var right=Vector3.Cross(Vector3.up,along).normalized;var into=along*(end?-1:1);
                    if(hazard.kind==AtlasNetworkHazardKind.Cliff){
                        // A broken retaining crib marks the former ledge; sleepers slumped down the real slope.
                        var down=hazard.cliffToe-hazard.position;down.y=0;down.Normalize();
                        var shoulder=center+down*1.35f-into*1.1f;var lower=shoulder+down*1.6f+into*.65f;
                        lower.y=field.HeightAt(lower);Beam(wood,shoulder-Vector3.up*.18f,lower-Vector3.up*.2f,.22f);
                        for(int j=0;j<3;j++){
                            var p=Vector3.Lerp(hazard.position,hazard.cliffToe,.28f+j*.23f)+along*(end?2:-2);p.y=field.HeightAt(p);
                            wood.Box(p+Vector3.up*.13f,new Vector3(1.4f,.18f,.24f),Quaternion.LookRotation(down)*Quaternion.Euler(0,19+j*31,0));
                            Chunk(rock,p+along*.9f,.62f+j*.12f,.64f,j*22);
                        }
                    }
                    if(hazard.kind==AtlasNetworkHazardKind.CollapsedBridge&&profile.bridges.collapsedSpanFrames)
                        AtlasBrokenBridgeView.BuildEnd(profile.bridges,field,center,into,right,hazard.toArc-hazard.fromArc,end,iron,wood,rock,snow);
                    if(hazard.kind==AtlasNetworkHazardKind.CollapsedBridge&&!profile.bridges.collapsedSpanFrames){
                        var lower=center+into*1.7f;lower.y=field.HeightAt(lower)+.3f;
                        foreach(float side in new[]{-1f,1f}){
                            var a=center+right*side*profile.bridges.halfWidth;
                            Beam(iron,a-Vector3.up*.2f,lower+right*side*.9f,.21f);
                            Beam(iron,a+Vector3.up*.9f,lower+right*side*.9f+into*.4f,.15f);
                            Beam(iron,lower+right*side*.9f,a+Vector3.up*.4f-into*.8f,.11f);
                            float baseY=field.HeightAt(center-into*.7f);
                            var baseP=center-into*.7f+right*side*.8f;baseP.y=baseY;
                            Chunk(rock,baseP,.52f,Mathf.Max(.2f,center.y-baseY-.2f),30);
                        }
                    }
                    foreach(float side in new[]{-.38f,.38f}){
                        var a=center+right*side+Vector3.up*.07f;var b=a+into*1.2f+right*side*.8f-Vector3.up*.3f;
                        var c=b+into*.8f-Vector3.up*.6f;
                        Beam(iron,a,b,.13f);Beam(iron,b,c,.13f);
                        Beam(wood,b-right*.35f-Vector3.up*.1f,b+right*.35f-Vector3.up*.3f,.18f);
                    }
                    for(int i=0;i<4;i++){
                        var p=center+into*(2+i*.7f)+right*((i%2==0?-1:1)*.8f);p.y=field.HeightAt(p)+.13f;
                        wood.Box(p,new Vector3(1.2f,.16f,.18f),Quaternion.LookRotation(along)*Quaternion.Euler(0,17+i*21,0));
                    }
                }
            }
            iron.Build("运输网络 · 断口两侧撕裂钢轨",root,profile.routeDamage.rust);
            wood.Build("运输网络 · 断枕残片",root,profile.routeDamage.charredWood);
            rock.Build("运输网络 · 坍塌岩块与残桥墩",root,profile.landscape.rock);
            snow.Build("塌方石上的残雪",root,profile.landscape.snow);
        }
        static void Chunk(AtlasMesh mesh,Vector3 p,float radius,float height,float yaw){
            for(int i=0;i<6;i++){
                float a=(yaw+i*60)*Mathf.Deg2Rad,b=(yaw+(i+1)*60)*Mathf.Deg2Rad;
                var u=p+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);var v=p+new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius);
                var topU=p+(u-p)*.7f+Vector3.up*height;var topV=p+(v-p)*.7f+Vector3.up*height;
                mesh.Triangle(p+Vector3.up*height,topV,topU);mesh.Quad(u,v,topV,topU);
            }
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width)=>mesh.Box((a+b)*.5f,new Vector3(width,width,(b-a).magnitude),Quaternion.LookRotation(b-a));
    }
}
