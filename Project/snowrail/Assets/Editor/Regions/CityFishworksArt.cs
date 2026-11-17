using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class CityFishworksArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/CityFishworks";
        internal static GameObject Make(RegionAtlasProfile p,GameObject original,int variant,bool closed)
        {
            string stem="Fishworks-"+variant+(closed?"-Closed":""),path=Folder+"/"+stem+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject("城市渔业作业院 · "+stem);
            var wood=new AtlasMesh();var iron=new AtlasMesh();var net=new AtlasMesh();var snow=new AtlasMesh();var dark=new AtlasMesh();var fish=new AtlasMesh();
            try{
                // Six-sided curing house with a vented roof; no smoke implies a working fire.
                var center=new Vector3(1.14f,0,.03f);
                Vector3 Ring(int k,float r,float y){float a=k*Mathf.PI/3;return center+new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);}
                for(int k=0;k<6;k++){
                    int j=(k+1)%6;var a=Ring(k,.82f,0);var b=Ring(j,.82f,0);
                    Beam(wood,a,a+Vector3.up*1.78f,.095f);
                    for(int n=0;n<4;n++){
                        if(k==4&&n>0&&n<3)continue;
                        var at=Vector3.Lerp(a,b,(n+.5f)/4)+Vector3.up*.86f;
                        wood.Box(at,new Vector3(.19f,1.72f,.07f),Quaternion.LookRotation(Vector3.Cross(Vector3.up,b-a)));
                    }
                    dark.Quad(Ring(k,.77f,.04f),Ring(j,.77f,.04f),Ring(j,.77f,1.75f),Ring(k,.77f,1.75f));
                    var peak=center+Vector3.up*2.30f;
                    iron.Triangle(peak,Ring(j,.98f,1.78f),Ring(k,.98f,1.78f));
                    iron.Triangle(peak,Ring(k,.98f,1.78f),Ring(j,.98f,1.78f));
                    if(k!=variant+2)snow.Triangle(peak+Vector3.up*.06f,Ring(j,.91f,1.85f),Ring(k,.91f,1.85f));
                    Beam(iron,Ring(k,.84f,.35f),Ring(j,.84f,.35f),.055f);
                    Beam(iron,Ring(k,.84f,1.34f),Ring(j,.84f,1.34f),.055f);
                }
                var door=center+new Vector3(0,.78f,-.73f);
                iron.Box(door,new Vector3(.61f,1.46f,.07f),Quaternion.identity);
                foreach(float y in new[]{.36f,1.16f})wood.Box(center+new Vector3(0,y,-.79f),new Vector3(.68f,.085f,.08f),Quaternion.identity);
                if(closed){
                    Beam(wood,center+new Vector3(-.30f,.20f,-.85f),center+new Vector3(.30f,1.43f,-.85f),.10f);
                    Beam(wood,center+new Vector3(.30f,.20f,-.85f),center+new Vector3(-.30f,1.43f,-.85f),.10f);
                }
                foreach(float x in new[]{.87f,1.42f}){
                    iron.Box(new Vector3(x,2.23f,.17f),new Vector3(.17f,.65f,.17f),Quaternion.identity);
                    iron.Box(new Vector3(x,2.58f,.17f),new Vector3(.28f,.06f,.28f),Quaternion.identity);
                }
                // Two horizontal drying levels and splayed supports read as a larger fishery work yard.
                foreach(float x in new[]{-1.91f,.12f}){
                    Beam(wood,new Vector3(x,0,.05f),new Vector3(x,2.62f,.05f),.12f);
                    Beam(wood,new Vector3(x,.04f,.63f),new Vector3(x,1.28f,.05f),.095f);
                    Beam(wood,new Vector3(x,.04f,-.40f),new Vector3(x,.89f,.05f),.095f);
                }
                foreach(float y in new[]{1.38f,2.53f}){
                    Beam(wood,new Vector3(-2.02f,y,.05f),new Vector3(.23f,y,.05f),.12f);
                    snow.Box(new Vector3(-1.12f,y+.08f,.05f),new Vector3(1.32f,.045f,.13f),Quaternion.identity);
                    if(!closed)for(int i=0;i<(variant==0?4:3);i++){
                        float x=-1.7f+i*.46f;
                        Beam(net,new Vector3(x,y-.04f,.05f),new Vector3(x,y-.18f,.03f),.022f);
                        Fish(new Vector3(x,y-.48f,.03f));
                    }
                }
                // The small side net sags in a diamond mesh and remains when the fishery is closed.
                Vector3 Net(float u,float v)=>new Vector3(-1.87f+u*.76f,.14f+v*.93f-.14f*Mathf.Sin(u*Mathf.PI),.20f+.19f*Mathf.Sin(u*Mathf.PI));
                for(int row=0;row<4;row++)for(int col=0;col<3;col++){
                    float u=col/3f,v=row/4f,uu=(col+1)/3f,vv=(row+1)/4f;
                    Beam(net,Net(u,v),Net(uu,vv),.016f);Beam(net,Net(uu,v),Net(u,vv),.016f);
                }
                // Empty sorting table and shallow slatted crates show use, not available inventory.
                foreach(float x in new[]{-.74f,.03f})foreach(float z in new[]{.77f,1.17f})Beam(wood,new Vector3(x,.03f,z),new Vector3(x,.62f,z),.075f);
                for(int k=0;k<3;k++)wood.Box(new Vector3(-.35f,.65f,.80f+k*.17f),new Vector3(1.0f,.09f,.14f),Quaternion.identity);
                snow.Box(new Vector3(-.55f,.72f,.98f),new Vector3(.43f,.05f,.40f),Quaternion.identity);
                var crate=new Vector3(.89f,.04f,1.14f);
                dark.Box(crate,new Vector3(.63f,.06f,.47f),Quaternion.identity);
                foreach(float x in new[]{-.31f,.31f})wood.Box(crate+new Vector3(x,.19f,0),new Vector3(.06f,.35f,.49f),Quaternion.identity);
                foreach(float z in new[]{-.23f,.23f})for(int row=0;row<2;row++)wood.Box(crate+new Vector3(0,.10f+row*.14f,z),new Vector3(.62f,.095f,.06f),Quaternion.identity);
                Build(wood,"木鱼架与空箱",p.landscape.timber);Build(iron,"熏房铁皮与风帽",p.landscape.railSteel);
                Build(net,"垂网与挂绳",p.landscape.railSteel);Build(snow,"局部残雪",p.landscape.snow);
                Build(dark,"空箱与房内暗面",AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterCoalMineExterior/封闭井口暗面.mat"));
                Build(fish,"少量挂鱼",AssetDatabase.LoadAssetAtPath<Material>(FisheryYardArt.Folder+"/DriedFish.mat"));
                var from=SettlementArtAssets.Bounds(root);var to=SettlementArtAssets.Bounds(original);
                // Frame and house define the same envelope in both supply states.
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=f.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>new Vector3(
                        to.min.x+(v.x-from.min.x)*to.size.x/from.size.x,to.min.y+v.y-from.min.y,
                        to.min.z+(v.z-from.min.z)*to.size.z/from.size.z)).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+stem+"-"+f.name+".asset");
                    var owner=f.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Build(AtlasMesh m,string label,Material mat){if(!mat)throw new InvalidDataException("渔业城市缺少材质："+label);m.Build(label,root.transform,mat);}
                void Fish(Vector3 at){
                    var tail=at+Vector3.up*.25f;var head=at-Vector3.up*.31f;
                    var ring=new[]{Vector3.left*.085f,Vector3.back*.05f,Vector3.right*.085f,Vector3.forward*.05f};
                    for(int k=0;k<4;k++){fish.Triangle(tail,at+ring[(k+1)%4],at+ring[k]);fish.Triangle(head,at+ring[k],at+ring[(k+1)%4]);}
                    fish.Triangle(tail,at+new Vector3(-.1f,.38f,0),at+new Vector3(.1f,.38f,0));
                    fish.Triangle(tail,at+new Vector3(.1f,.38f,0),at+new Vector3(-.1f,.38f,0));
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
