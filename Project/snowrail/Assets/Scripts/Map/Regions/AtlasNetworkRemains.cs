using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasNetworkRemains
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,RegionAtlasField field,Transform root){
            if(!plan.UsesRailNetwork)return;
            var iron=new AtlasMesh();var wood=new AtlasMesh();
            foreach(var hazard in plan.railNetwork.hazards){
                var edge=plan.railNetwork.edges.Single(e=>e.id==hazard.edgeId);
                foreach(bool end in new[]{false,true}){
                    float arc=end?hazard.toArc:hazard.fromArc;var center=AtlasRailGeometry.At(edge.points,arc);
                    if(!plan.Coordinates(center,out int owner,out _,out _)||owner!=region)continue;
                    var along=(AtlasRailGeometry.At(edge.points,arc+.25f)-AtlasRailGeometry.At(edge.points,arc-.25f)).normalized;
                    var right=Vector3.Cross(Vector3.up,along).normalized;var into=along*(end?-1:1);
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
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width)=>mesh.Box((a+b)*.5f,new Vector3(width,width,(b-a).magnitude),Quaternion.LookRotation(b-a));
    }
}
