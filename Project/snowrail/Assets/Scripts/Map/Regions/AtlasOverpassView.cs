using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasOverpassView
    {
        public static void Build(RegionAtlasPlan plan,AtlasOverpassProfile cfg,int region,RegionAtlasField field,Transform root){
            if(!cfg.enabledLayer||plan.overpasses==null)return;
            foreach(var crossing in plan.overpasses){
                if(crossing.regionIndex!=region)continue;
                var iron=new AtlasMesh();var concrete=new AtlasMesh();var path=crossing.upperPath;
                for(int i=1;i<path.Length;i++){
                    var a=path[i-1];var b=path[i];var right=Vector3.Cross(Vector3.up,b-a).normalized;
                    foreach(float side in new[]{-1f,1f}){
                        Beam(iron,a+side*right*.73f-Vector3.up*.035f,b+side*right*.73f-Vector3.up*.035f,.07f);
                        Beam(iron,a+side*right*.73f+Vector3.up*.45f,b+side*right*.73f+Vector3.up*.45f,.055f);
                        if(i%4==1)Beam(iron,a+side*right*.73f,a+side*right*.73f+Vector3.up*.45f,.055f);
                    }
                }
                foreach(int i in new[]{0,path.Length-1}){
                    var p=path[i];if(!plan.Coordinates(p,out int ri,out int col,out int row))continue;
                    var cell=field.Sample(ri,col,row);var forward=(i==0?path[1]-p:p-path[i-1]).normalized;var right=Vector3.Cross(Vector3.up,forward).normalized;
                    float top=p.y-crossing.deckDepth,bottom=cell.groundHeight-.12f;
                    if(top>bottom)concrete.Box(new Vector3(p.x,(top+bottom)*.5f,p.z),new Vector3(1.35f,top-bottom,.45f),Quaternion.LookRotation(forward));
                    Beam(iron,p-right*.76f-Vector3.up*.06f,p+right*.76f-Vector3.up*.06f,.1f);
                }
                var node=new GameObject("跨线桥 ["+crossing.id+"]");node.transform.SetParent(root,false);
                iron.Build("低桥侧梁与护栏",node.transform,cfg.steel);concrete.Build("两端承台",node.transform,cfg.concrete);
            }
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float size)=>mesh.Box((a+b)*.5f,new Vector3(size,size,(b-a).magnitude),Quaternion.LookRotation(b-a));
        public static float BedDepth(RegionAtlasPlan plan,Vector3 center){
            if(plan.overpasses!=null)foreach(var crossing in plan.overpasses)if(AtlasOverpassPlanner.UpperAt(crossing,center))return crossing.deckDepth;
            return .7f;
        }
    }
}
