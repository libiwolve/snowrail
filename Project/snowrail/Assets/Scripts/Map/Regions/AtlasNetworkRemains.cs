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
            BuildBuriedTips(plan,profile,region,field,root);
            iron.Build("运输网络 · 断口两侧撕裂钢轨",root,profile.routeDamage.rust);
            wood.Build("运输网络 · 断枕残片",root,profile.routeDamage.charredWood);
            rock.Build("运输网络 · 坍塌岩块与残桥墩",root,profile.landscape.rock);
            snow.Build("塌方石上的残雪",root,profile.landscape.snow);
        }
        // Initial regions can contain baked meshes shared with older maps. Leave those
        // intact and add this small pair of meshes once, just as on a streamed region.
        internal static void BuildBuriedTips(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,RegionAtlasField field,Transform root){
            const string steelName="核坑边缘 · 掀起的残轨";
            if(!plan.UsesRailNetwork||!profile.routeDamage||!profile.routeDamage.exposedCraterRails||!profile.routeDamage.showRemains)return;
            foreach(var gap in plan.railNetwork.hazards){
                if(gap.kind!=AtlasNetworkHazardKind.NuclearGap)continue;
                string label="核坑残轨 ["+gap.id+"]";
                bool present=false;foreach(Transform child in root)if(child.name==label){present=true;break;}
                if(present)continue;
                AtlasMesh iron=null,wood=null;
                var edge=System.Array.Find(plan.railNetwork.edges,e=>e.id==gap.edgeId);
                for(int side=0;side<2;side++){
                    float arc=side==0?gap.fromArc:gap.toArc;var tip=AtlasRailGeometry.At(edge.points,arc);
                    if(!plan.Coordinates(tip,out int owner,out _,out _)||owner!=region||field.HeightAt(tip)<=tip.y+.12f)continue;
                    if(iron==null){iron=new AtlasMesh();wood=new AtlasMesh();}
                    CraterRailEnds(edge,arc,side==1,field,iron,wood);
                }
                if(iron==null)continue;
                var holder=new GameObject(label).transform;holder.SetParent(root,false);
                iron.Build(steelName,holder,profile.routeDamage.rust);
                wood.Build("核坑边缘 · 悬挂断枕",holder,profile.routeDamage.charredWood);
            }
        }
        // The blast heaves only the last sleepers on surviving track. Sample the real
        // terraces at each rail, keeping both tips on this bank and clear of the stopping train.
        static void CraterRailEnds(AtlasRailEdge edge,float tipArc,bool reverse,RegionAtlasField field,AtlasMesh iron,AtlasMesh wood){
            float direction=reverse?-1:1;
            Vector3 Rail(float along,float across,float lift,float bend){
                float a=tipArc+along*direction;
                var p=AtlasRailGeometry.At(edge.points,a);
                var t=AtlasRailGeometry.At(edge.points,a+.1f)-AtlasRailGeometry.At(edge.points,a-.1f);
                p+=Vector3.Cross(Vector3.up,t).normalized*across;
                p.y=Mathf.Lerp(p.y+.05f,Mathf.Max(p.y+.05f,field.HeightAt(p)+lift),bend);
                return p;
            }
            foreach(int side in new[]{-1,1}){
                float gauge=side*.38f;bool peeled=(side>0)!=reverse;
                var a=Rail(-5.6f,gauge,0,0);var b=Rail(-4.5f,gauge,.13f,1);
                var c=Rail(-3.15f,gauge+side*.06f,.29f,1);
                var d=Rail(-1.95f,gauge+side*(peeled?.24f:.11f),peeled?.52f:.30f,1);
                var tip=Rail(peeled?-.56f:-1.14f,gauge+side*(peeled?.42f:.20f),peeled?.64f:.27f,1);
                // A broad foot and narrow web keep the torn section recognisable beside the timber.
                // Overlap at each kink like a folded length of rail.
                RailSection(a,b);RailSection(b,c);RailSection(c,d);RailSection(d,tip);
            }
            void RailSection(Vector3 a,Vector3 b){
                var delta=b-a;var turn=Quaternion.LookRotation(delta);
                var mid=(a+b)*.5f;var up=turn*Vector3.up;float length=delta.magnitude+.015f;
                iron.Box(mid-up*.045f,new Vector3(.13f,.025f,length),turn);
                iron.Box(mid,new Vector3(.034f,.08f,length),turn);
                iron.Box(mid+up*.047f,new Vector3(.09f,.035f,length),turn);
            }
            // One sleeper still connects the pair; one broken half hangs from the outside rail.
            Beam(wood,Rail(-3.30f,-.65f,.15f,1),Rail(-3.14f,.68f,.16f,1),.18f);
            float loose=reverse?-1:1;
            Beam(wood,Rail(-2.08f,loose*.32f,.53f,1),Rail(-1.88f,loose*.95f,.24f,1),.17f);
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
