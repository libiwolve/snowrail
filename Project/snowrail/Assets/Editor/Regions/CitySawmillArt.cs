using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class CitySawmillArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/CitySawmills";
        internal static GameObject Make(RegionAtlasProfile profile,GameObject original,int variant)
        {
            string stem="Sawmill-"+variant,path=Folder+"/"+stem+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject("城市旧锯木厂 · "+variant);
            var timber=new AtlasMesh();var boards=new AtlasMesh();var iron=new AtlasMesh();var roof=new AtlasMesh();var snow=new AtlasMesh();
            try{
                // An open three-bay mill, with one roof slope missing over the saw line.
                foreach(float z in new[]{-1.25f,0,1.25f}){
                    foreach(float x in new[]{-.72f,.72f}){
                        Beam(timber,new Vector3(x,0,z),new Vector3(x,2.03f,z),.13f);
                        Beam(timber,new Vector3(x,1.55f,z),new Vector3(x*.45f,2.03f,z),.075f);
                        Beam(timber,new Vector3(x,2.03f,z),new Vector3(0,2.5f,z),.10f);
                    }
                    Beam(timber,new Vector3(-.72f,2.03f,z),new Vector3(.72f,2.03f,z),.11f);
                }
                Beam(timber,new Vector3(0,2.5f,-1.4f),new Vector3(0,2.5f,1.4f),.12f);
                for(int bay=0;bay<3;bay++){
                    float z=-.94f+bay*.94f;
                    roof.Box(new Vector3(-.47f,2.27f,z),new Vector3(1.08f,.07f,.90f),Quaternion.Euler(0,0,29));
                    snow.Box(new Vector3(-.50f,2.33f,z+.08f),new Vector3(.84f,.06f,.67f),Quaternion.Euler(0,0,29));
                    if(bay==(variant==0?2:0)){
                        roof.Box(new Vector3(.47f,2.27f,z),new Vector3(1.08f,.07f,.90f),Quaternion.Euler(0,0,-29));
                        snow.Box(new Vector3(.42f,2.34f,z+.04f),new Vector3(.64f,.055f,.65f),Quaternion.Euler(0,0,-29));
                    }
                }
                // Rear wall boards and a short weathered gable leave the work visible from the front.
                for(int i=0;i<8;i++){
                    float z=-1.16f+i*.33f,h=i==2?1.1f:1.65f;
                    timber.Box(new Vector3(-.75f,h*.5f,z),new Vector3(.07f,h,.27f),Quaternion.identity);
                }
                // Narrow log carriage with two rails, an upright saw frame and exposed drive wheel.
                foreach(float x in new[]{-.34f,.34f})Beam(iron,new Vector3(x,.2f,-1.48f),new Vector3(x,.2f,1.50f),.06f);
                for(int i=0;i<5;i++)timber.Box(new Vector3(0,.13f,-1.15f+i*.55f),new Vector3(1.10f,.22f,.14f),Quaternion.identity);
                foreach(float x in new[]{-.46f,.46f})Beam(iron,new Vector3(x,.14f,.22f),new Vector3(x,1.87f,.22f),.10f);
                Beam(iron,new Vector3(-.46f,1.87f,.22f),new Vector3(.46f,1.87f,.22f),.10f);
                foreach(float x in new[]{-.18f,.18f})Beam(iron,new Vector3(x,.67f,.22f),new Vector3(x,1.62f,.22f),.055f);
                Beam(iron,new Vector3(-.18f,1.62f,.22f),new Vector3(.18f,1.62f,.22f),.06f);
                Beam(iron,new Vector3(0,.70f,.22f),new Vector3(0,1.58f,.22f),.028f);
                Log(new Vector3(0,.51f,-.34f),.20f,1.68f);
                for(int i=0;i<6;i++){
                    float a=i*Mathf.PI/3,b=(i+1)*Mathf.PI/3;
                    var c=new Vector3(.73f,.52f,.30f);
                    var u=new Vector3(0,Mathf.Cos(a),Mathf.Sin(a))*.39f;var v=new Vector3(0,Mathf.Cos(b),Mathf.Sin(b))*.39f;
                    Beam(iron,c+u,c+v,.06f);Beam(iron,c,c+u,.035f);
                }
                Beam(iron,new Vector3(.73f,.52f,.30f),new Vector3(.12f,.52f,.30f),.07f);
                // Separate drying stacks distinguish the city yard from a village's loose pile.
                for(int row=0;row<(variant==0?5:4);row++){
                    foreach(float x in new[]{1.16f,1.48f})boards.Box(new Vector3(x,.11f+row*.19f,-.10f),new Vector3(.27f,.13f,2.3f-(row%2)*.16f),Quaternion.identity);
                    foreach(float z in new[]{-.88f,.70f})timber.Box(new Vector3(1.32f,.20f+row*.19f,z),new Vector3(.72f,.06f,.075f),Quaternion.identity);
                }
                snow.Box(new Vector3(1.32f,variant==0?1.02f:.83f,.23f),new Vector3(.53f,.07f,1.3f),Quaternion.identity);
                foreach(float z in new[]{-.78f,.58f})timber.Box(new Vector3(-1.35f,.11f,z),new Vector3(.68f,.2f,.13f),Quaternion.identity);
                foreach(float x in new[]{-1.53f,-1.15f})Log(new Vector3(x,.39f,-.15f),.19f,2.3f);
                if(variant==1)Log(new Vector3(-1.34f,.71f,-.10f),.19f,2.12f);
                snow.Box(new Vector3(-1.36f,variant==0?.60f:.92f,.15f),new Vector3(.22f,.05f,1.4f),Quaternion.identity);
                // Fallen sheet stays beside the rear, inside the production footprint.
                roof.Box(new Vector3(.82f,.08f,1.24f),new Vector3(.7f,.07f,.55f),Quaternion.Euler(2,17,3));
                Build(timber,"旧木框架",profile.landscape.timber);
                Build(boards,"原木切面与板材",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/RoadsideWork/CutWood.mat"));
                Build(iron,"锯架与传动轮",profile.landscape.railSteel);
                Build(roof,"缺损铁皮顶",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat"));
                Build(snow,"屋面残雪",profile.landscape.snow);
                var from=SettlementArtAssets.Bounds(root);var to=SettlementArtAssets.Bounds(original);
                // Keep the old ground footprint. Only the vertical silhouette grows into a small mill shed.
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=f.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>new Vector3(
                        to.min.x+(v.x-from.min.x)*to.size.x/from.size.x,
                        to.min.y+v.y-from.min.y,
                        to.min.z+(v.z-from.min.z)*to.size.z/from.size.z)).ToArray();
                    mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Folder+"/"+stem+"-"+f.name+".asset");
                    var owner=f.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Build(AtlasMesh m,string label,Material mat){if(!mat)throw new InvalidDataException("城市锯木厂缺材质："+label);m.Build(label,root.transform,mat);}
                void Log(Vector3 center,float radius,float length){
                    for(int k=0;k<6;k++){
                        float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
                        var u=new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,0);var v=new Vector3(Mathf.Cos(b)*radius,Mathf.Sin(b)*radius,0);
                        var front=center+Vector3.forward*length*.5f;var back=center-Vector3.forward*length*.5f;
                        timber.Quad(front+u,back+u,back+v,front+v);boards.Triangle(front,front+u,front+v);boards.Triangle(back,back+v,back+u);
                    }
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
