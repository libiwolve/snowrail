using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class WaitingShelterArt
    {
        public const string Folder=AtlasTraceAssets.Folder+"/WaitingShelter";
        public static GameObject Make(RegionAtlasProfile p,AtlasTraceRule rule){
            string path=Folder+"/HexWaitingShelter.prefab";
            var found=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(found)return found;
            var root=new GameObject("无人候车的折面挡风亭");
            var wood=new AtlasMesh();var iron=new AtlasMesh();var enamel=new AtlasMesh();var snow=new AtlasMesh();var glass=new AtlasMesh();
            try{
                var corners=Enumerable.Range(0,6).Select(i=>new Vector3(Mathf.Cos(i*Mathf.PI/3)*1.83f,0,Mathf.Sin(i*Mathf.PI/3)*1.83f)).ToArray();
                for(int i=0;i<=3;i++)Beam(iron,corners[i]+Vector3.up*.03f,corners[i]+Vector3.up*2.13f,.10f);
                for(int i=0;i<3;i++){
                    var a=corners[i];var b=corners[i+1];var mid=(a+b)*.5f;var along=(b-a).normalized;
                    Beam(iron,a+Vector3.up*2.1f,b+Vector3.up*2.1f,.095f);
                    Beam(iron,a+Vector3.up*.93f,b+Vector3.up*.93f,.07f);
                    Beam(iron,mid+Vector3.up*.9f,mid+Vector3.up*2.1f,.06f);
                    for(int k=0;k<6;k++){
                        var center=Vector3.Lerp(a,b,(k+.5f)/6);float h=k==0&&i==2?.51f:.82f;
                        wood.Box(center+Vector3.up*(.04f+h*.5f),new Vector3(.045f,h,(b-a).magnitude/6-.022f),Quaternion.LookRotation(along));
                    }
                    // Only small shards remain in two panes. No emissive warm windows or inhabitants.
                    if(i!=1){var v=a+along*.12f+Vector3.up*.98f;
                        Double(glass,v,v+along*.56f,v+along*.23f+Vector3.up*.30f);}
                }
                for(int i=0;i<6;i++){
                    var a=corners[i]*1.10f+Vector3.up*2.13f;var b=corners[(i+1)%6]*1.10f+Vector3.up*2.13f;
                    var top=Vector3.up*2.48f;
                    Beam(iron,top,a,.055f);Beam(iron,a,b,.07f);
                    // One missing front sheet lets the bench remain readable from the sandbox camera.
                    if(i==4)continue;
                    Double(enamel,top,b,a);
                    var sa=Vector3.Lerp(a,top,.11f)+Vector3.up*.045f;
                    var sb=Vector3.Lerp(b,top,i==0?.29f:.10f)+Vector3.up*.045f;
                    snow.Triangle(top+Vector3.up*.045f,sb,sa);
                }
                foreach(float x in new[]{-.85f,.85f}){
                    Box(iron,x,.29f,.82f,.10f,.55f,.50f);
                    Beam(iron,new Vector3(x,.3f,1.04f),new Vector3(x,1.12f,1.13f),.07f);
                }
                for(int k=0;k<3;k++)Box(wood,0,.59f,.62f+k*.16f,2.48f,.10f,.13f);
                for(int k=0;k<2;k++)Box(wood,0,.94f+k*.17f,1.13f,2.48f,.13f,.085f);
                Box(snow,-.83f,.67f,.84f,.55f,.05f,.40f);
                // Illegible timetable panel: decorative trace, not an unearned route report.
                Box(enamel,-.5f,1.53f,1.52f,.68f,.79f,.045f);
                for(int i=0;i<4;i++)Box(iron,-.5f,1.78f-i*.14f,1.49f,i==2?.29f:.48f,.025f,.02f);
                Beam(iron,new Vector3(-2.32f,.03f,-.45f),new Vector3(-2.32f,1.94f,-.45f),.09f);
                enamel.Box(new Vector3(-2.32f,1.55f,-.45f),new Vector3(.67f,.58f,.06f),Quaternion.Euler(0,-8,-4));
                // A small, entirely empty luggage sled still stands beside the abandoned stop.
                foreach(float x in new[]{2.18f,2.88f}){
                    Beam(wood,new Vector3(x,.13f,-.83f),new Vector3(x,.13f,.88f),.095f);
                    Beam(wood,new Vector3(x,.13f,-.83f),new Vector3(x,.37f,-1.13f),.095f);
                }
                for(int k=0;k<5;k++)Box(wood,2.53f,.28f,-.65f+k*.32f,.92f,.09f,.13f);
                foreach(float x in new[]{2.06f,3f})Beam(iron,new Vector3(x,.3f,.67f),new Vector3(x,.87f,.73f),.055f);
                Beam(iron,new Vector3(2.06f,.87f,.73f),new Vector3(3,.87f,.73f),.06f);
                Box(snow,2.53f,.35f,.47f,.76f,.045f,.47f);
                // Open case with a hollow base; the lid and handle imply departure, not a loot container.
                Box(wood,.66f,.10f,-.47f,.65f,.08f,.44f);
                foreach(float x in new[]{.36f,.96f})Box(wood,x,.19f,-.47f,.055f,.18f,.44f);
                foreach(float z in new[]{-.66f,-.28f})Box(wood,.66f,.19f,z,.60f,.18f,.055f);
                wood.Box(new Vector3(.66f,.40f,-.20f),new Vector3(.65f,.43f,.06f),Quaternion.Euler(-15,0,0));
                Beam(iron,new Vector3(.55f,.26f,-.71f),new Vector3(.77f,.26f,-.71f),.03f);
                Save(wood,"旧木与空行李橇",Load(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Save(iron,"旧框架",Load(AtlasTraceAssets.Folder+"/Rust.mat"));
                Save(enamel,"折面屋顶与旧牌",Load(RoadsideWorkArt.Folder+"/OldEnamel.mat"));
                Save(snow,"檐顶与长凳积雪",p.landscape.snow);
                Save(glass,"残留玻璃",Load("Assets/Art/WinterCityIdentity/灰蓝采光玻璃.mat"));
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Save(AtlasMesh m,string name,Material mat){
                    var go=m.Build(name,root.transform,mat);if(!go)return;var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>rule.radius||v.y<-.03f))throw new InvalidDataException("候车亭超出原占地："+name);
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+name+".asset");var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                Material Load(string asset){var m=AssetDatabase.LoadAssetAtPath<Material>(asset);if(!m)throw new InvalidDataException("候车亭材质缺失："+asset);return m;}
            }finally{Object.DestroyImmediate(root);}
        }
        static void Box(AtlasMesh m,float x,float y,float z,float w,float h,float d)=>m.Box(new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.identity);
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,(b-a).magnitude),Quaternion.LookRotation(b-a));
        static void Double(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c){m.Triangle(a,b,c);m.Triangle(c,b,a);}
    }
}
