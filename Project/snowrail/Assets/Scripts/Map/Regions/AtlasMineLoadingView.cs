using UnityEngine;
using System.Linq;
namespace Snowrail.Map.Regions
{
    public static class AtlasMineLoadingView
    {
        public static bool HasNetworkStand(RegionAtlasPlan plan,AtlasMineSiding siding)=>
            plan.UsesRailNetwork&&plan.turnouts.Any(t=>!string.IsNullOrEmpty(t.nodeId)&&Vector3.Distance(t.split,siding.points[0])<.05f);
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int index,Transform root){
            if(plan.mineSidings==null)return;
            foreach(var s in plan.mineSidings){
                if(plan.Coordinates(s.switchStand,out int ri,out _,out _)&&ri==index&&profile.turnouts.enabledLayer&&!HasNetworkStand(plan,s)){
                    var stand=Object.Instantiate(profile.turnouts.stand,root);stand.name="矿场支线 · 手扳道岔";
                    stand.transform.SetPositionAndRotation(s.switchStand,Quaternion.Euler(0,s.standYaw,0));
                }
                var pts=s.points;var end=pts[pts.Length-1];
                if(!plan.Coordinates(end,out ri,out _,out _)||ri!=index)continue;
                var along=end-pts[pts.Length-2];along.y=0;along.Normalize();
                var rot=Quaternion.LookRotation(along);var timber=new AtlasMesh();var iron=new AtlasMesh();var snow=new AtlasMesh();
                Vector3 P(float x,float y,float z)=>end+rot*new Vector3(x,y,z);
                void Box(AtlasMesh m,float x,float y,float z,float w,float h,float l)=>m.Box(P(x,y,z),new Vector3(w,h,l),rot);
                void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(a-b).magnitude),Quaternion.LookRotation(b-a));
                // Low raised coal loading deck beside the bunker, with a wheel stop at rail end.
                foreach(float x in new[]{-.45f,.45f}){
                    Beam(iron,P(x,.1f,-1.1f),P(x,.66f,-.15f),.13f);
                    Beam(iron,P(x,.06f,.12f),P(x,.66f,-.15f),.13f);
                }
                Box(timber,0,.64f,-.15f,1.48f,.23f,.24f);
                Box(snow,-.12f,.775f,-.14f,.98f,.05f,.2f);
                for(int i=0;i<10;i++)Box(timber,1.75f,.53f,-.55f-i*.42f,1.44f,.14f,.39f);
                foreach(float z in new[]{-.75f,-2.45f,-4.1f}){
                    foreach(float x in new[]{1.21f,2.27f})Box(timber,x,.12f,z,.15f,.79f,.16f);
                    Box(iron,1.75f,.40f,z,1.44f,.12f,.14f);
                }
                Box(snow,2.18f,.622f,-2.1f,.24f,.045f,2.7f);
                timber.Build("煤仓装车台与尽头横木",root,profile.landscape.timber);iron.Build("挡车架与装车台横撑",root,profile.bridges.steel);snow.Build("货台残雪",root,profile.landscape.snow);
            }
        }
    }
}
