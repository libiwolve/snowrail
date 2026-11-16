using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasRouteWayfinding
    {
        public sealed class Arm {public int[] choices;public Vector3 direction;public string cargo;}
        public static string ChoiceName(RegionAtlasPlan plan,int leg,int choice){
            var route=plan.legs[leg];string name=choice==0?route.northLabel:choice==1?route.southLabel:choice==2?route.spurLabel:throw new ArgumentOutOfRangeException(nameof(choice));
            return (choice+1)+"号 · "+name;
        }
        public static Arm[] Arms(RegionAtlasPlan plan,AtlasTurnout turnout){
            // Graph exits depend on the incoming line. Unnumbered arrows indicate geometry only.
            if(!string.IsNullOrEmpty(turnout.nodeId)){
                var network=plan.railNetwork;
                return network.edges.Where(e=>e.fromNodeId==turnout.nodeId||e.toNodeId==turnout.nodeId)
                    .OrderBy(e=>e.id,StringComparer.Ordinal).Select(e=>{
                        bool forward=e.fromNodeId==turnout.nodeId;float length=RegionAtlasPlan.Length(e.points);
                        float distance=Mathf.Min(length*.5f,AtlasNetworkJunctions.Cut(network,turnout.nodeId)+4);
                        var target=AtlasRailGeometry.At(e.points,forward?distance:length-distance);
                        var direction=target-turnout.split;direction.y=0;
                        var destination=network.nodes.Single(n=>n.id==(forward?e.toNodeId:e.fromNodeId));
                        var site=plan.sites.FirstOrDefault(s=>s.id==destination.siteId);
                        var trace=plan.traces.FirstOrDefault(t=>t.id==destination.placeId);
                        string cargo=trace?.ruleId=="coal-town-yard"?"coal":
                            e.role==AtlasRailRole.Industrial&&(site?.livelihood=="forestry"||site?.livelihood=="coal")?site.livelihood:null;
                        return new Arm{choices=Array.Empty<int>(),direction=direction.normalized,cargo=cargo};
                    }).Where(a=>a.direction.sqrMagnitude>.1f).ToArray();
            }
            var leg=plan.legs[turnout.legIndex];var groups=new List<(Vector3 target,List<int> choices)>();
            for(int choice=0;choice<3;choice++){
                var line=leg.Branch(choice);var start=AtlasRailGeometry.At(line,turnout.sharedApproach);
                if(Flat(start,turnout.split)>.5f)continue;
                var target=AtlasRailGeometry.At(line,Mathf.Min(RegionAtlasPlan.Length(line),turnout.sharedApproach+8));
                if(Flat(target,turnout.split)<.3f)continue;
                int index=groups.FindIndex(g=>Flat(g.target,target)<.25f);
                if(index<0)groups.Add((target,new List<int>{choice}));else groups[index].choices.Add(choice);
            }
            return groups.Select(g=>{var d=g.target-turnout.split;d.y=0;return new Arm{choices=g.choices.ToArray(),direction=d.normalized};}).ToArray();
        }
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform root){
            var cfg=profile.turnouts;if(!cfg.enabledLayer||!cfg.showWaymarkers)return;
            foreach(var t in plan.turnouts??Array.Empty<AtlasTurnout>()){
                if(t.regionIndex!=region)continue;var arms=Arms(plan,t);if(arms.Length<2)continue;
                var steel=new AtlasMesh();var boards=new AtlasMesh();var marks=new AtlasMesh();
                var rotation=Quaternion.Euler(0,t.yaw,0);var post=t.position+rotation*new Vector3(.12f,0,.14f);
                float top=1.92f+(arms.Length-1)*.22f;
                steel.Box(post+Vector3.up*((1.60f+top)*.5f),new Vector3(.075f,top-1.60f+.10f,.075f),Quaternion.identity);
                for(int k=0;k<arms.Length;k++){
                    var arm=arms[k];float height=1.92f+k*.22f;var q=Quaternion.LookRotation(arm.direction);
                    var p=post+Vector3.up*height;float length=cfg.markerLength;
                    // A horizontal arrow reads from the sandbox camera and stays within the existing stand's hex.
                    Vector3[] outline={new Vector3(-.12f,0,-.10f),new Vector3(.12f,0,-.10f),new Vector3(.12f,0,length*.63f),new Vector3(.23f,0,length*.63f),
                        new Vector3(0,0,length),new Vector3(-.23f,0,length*.63f),new Vector3(-.12f,0,length*.63f)};
                    for(int i=0;i<outline.Length;i++){
                        var a=p+q*outline[i];var b=p+q*outline[(i+1)%outline.Length];var u=Vector3.up*.055f;
                        boards.Triangle(p+u,b+u,a+u);boards.Triangle(p,a,b);boards.Quad(a,b,b+u,a+u);
                    }
                    // Separate rows denote shared directions. All use the same worn paint, never passability colors.
                    for(int row=0;row<arm.choices.Length;row++){
                        int count=arm.choices[row]+1;
                        for(int dash=0;dash<count;dash++){
                            float x=(dash-(count-1)*.5f)*.067f,z=arm.choices.Length==1?length*.71f:length*(.48f+row*.23f);
                            marks.Box(p+q*new Vector3(x,.062f,z),new Vector3(.027f,.012f,.085f),q);
                        }
                    }
                    if(cfg.showFreightSymbols)FreightMark(marks,p,q,length,arm.cargo);
                }
                var holder=new GameObject("岔路方向牌 ["+t.id+"]").transform;holder.SetParent(root,false);
                steel.Build("旧牌立柱",holder,profile.bridges.steel);boards.Build("沿轨箭头",holder,cfg.markerBoard);marks.Build("方向短划",holder,cfg.markerPaint);
            }
        }
        static void FreightMark(AtlasMesh marks,Vector3 p,Quaternion q,float length,string cargo){
            // Small broken strokes use existing paint; the arrowhead remains unobscured.
            void Stroke(float x,float z,float w,float d,float angle=0){
                marks.Box(p+q*new Vector3(x,.062f,z),new Vector3(w,.012f,d),q*Quaternion.Euler(0,angle,0));
            }
            if(cargo=="forestry"){
                for(int i=0;i<3;i++){
                    float x=(i-1)*.065f;Stroke(x,length*.68f,.025f,.13f);
                    Stroke(x,length*.51f,.035f,.03f);
                }
            }else if(cargo=="coal"){
                Stroke(-.045f,length*.60f,.065f,.065f,35);Stroke(.045f,length*.60f,.06f,.07f,42);
                Stroke(0,length*.75f,.065f,.075f,25);
            }
        }
        static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;
    }
}
