using System;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // Remnants of the timber crib that held the downhill shoulder. No new road or collision.
    public static class AtlasCliffCribView
    {
        public const string Name="崖口原木护坡";
        public static GameObject Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,RegionAtlasField field,Transform parent){
            var cfg=profile.routeDamage;if(!plan.UsesRailNetwork||!cfg.cliffCribs)return null;
            var wood=new AtlasMesh();var snow=new AtlasMesh();int members=0;
            void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width){
                if(Vector3.Distance(a,b)<.03f)return;
                m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));members++;
            }
            foreach(var h in plan.railNetwork.hazards.Where(h=>h.kind==AtlasNetworkHazardKind.Cliff)){
                var edge=plan.railNetwork.edges.Single(e=>e.id==h.edgeId);
                var downhill=h.cliffToe-h.position;downhill.y=0;downhill.Normalize();
                foreach(bool far in new[]{false,true}){
                    float lip=far?h.toArc:h.fromArc,sign=far?1:-1;
                    Vector3 previous=default;float previousBottom=0;bool hasPrevious=false;
                    int count=Mathf.CeilToInt(cfg.cliffCribLength/1.6f);
                    for(int i=0;i<=count;i++){
                        float arc=lip+sign*(.65f+i*1.6f);
                        if(arc<=.5f||arc>=RegionAtlasPlan.Length(edge.points)-.5f){hasPrevious=false;continue;}
                        var rail=AtlasRailGeometry.At(edge.points,arc);
                        if(!plan.Coordinates(rail,out int owner,out _,out _)||owner!=region){hasPrevious=false;continue;}
                        var along=AtlasRailGeometry.At(edge.points,arc+.3f)-AtlasRailGeometry.At(edge.points,arc-.3f);along.y=0;along.Normalize();
                        var outside=Vector3.Cross(Vector3.up,along);if(Vector3.Dot(outside,downhill)<0)outside=-outside;
                        var face=rail+outside*3.15f;face.y=rail.y-.45f;
                        float ground=field.HeightAt(face),height=face.y-ground;
                        if(height<.28f||height>cfg.cliffCribMaximumHeight){hasPrevious=false;continue;}
                        float bottom=ground-.12f;
                        Beam(wood,new Vector3(face.x,bottom,face.z),face+Vector3.up*.12f,.19f);
                        // Cross ties bury their inner end in the original shelf.
                        Beam(wood,face+outside*.14f,face-outside*1.25f,.23f);
                        if(hasPrevious){
                            int layers=Mathf.CeilToInt(Mathf.Min(height,previous.y-previousBottom)/.31f);
                            for(int tier=0;tier<layers;tier++){
                                float y=tier*.31f+.10f;Beam(wood,previous-Vector3.up*y,face-Vector3.up*y,.22f);
                            }
                            var a=Vector3.Lerp(previous,face,.12f)+Vector3.up*.14f;
                            var b=Vector3.Lerp(previous,face,.76f)+Vector3.up*.14f;Beam(snow,a,b,.12f);
                        }else{
                            // The exposed end stops on this bank; no beam bridges the failed span.
                            Beam(wood,face-outside*.9f,face-outside*.55f-along*sign*.65f-Vector3.up*.25f,.20f);
                        }
                        previous=face;previousBottom=bottom;hasPrevious=true;
                    }
                }
            }
            if(members==0)return null;
            var root=new GameObject(Name);root.transform.SetParent(parent,false);
            wood.Build("残存的交错木垛",root.transform,profile.landscape.timber);snow.Build("木垛顶残雪",root.transform,profile.landscape.snow);return root;
        }
    }
}
