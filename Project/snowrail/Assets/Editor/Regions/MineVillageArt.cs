using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class MineVillageArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/VillageWindlass";
        internal static GameObject Make(RegionAtlasProfile p,GameObject original,int variant)
        {
            string stem="Windlass-"+variant,path=Folder+"/"+stem+".prefab";
            var exists=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(exists)return exists;
            var root=new GameObject("矿村手摇井架 · "+variant);
            var wood=new AtlasMesh();var iron=new AtlasMesh();var stone=new AtlasMesh();var dark=new AtlasMesh();var snow=new AtlasMesh();
            try{
                // A closed hexagonal surface shaft and low hand winding frame, rather than a city-scale tower.
                for(int k=0;k<6;k++){
                    float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
                    var v=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var w=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                    stone.Quad(v*.68f+Vector3.up*.27f,w*.68f+Vector3.up*.27f,w*.94f+Vector3.up*.27f,v*.94f+Vector3.up*.27f);
                    stone.Quad(v*.94f,v*.94f+Vector3.up*.27f,w*.94f+Vector3.up*.27f,w*.94f);
                    stone.Quad(v*.68f+Vector3.up*.27f,v*.68f,w*.68f,w*.68f+Vector3.up*.27f);
                    dark.Triangle(Vector3.up*.04f,w*.68f+Vector3.up*.04f,v*.68f+Vector3.up*.04f);
                }
                foreach(float x in new[]{-1.15f,1.15f}){
                    wood.Box(new Vector3(x,1.05f,0),new Vector3(.19f,2.1f,.20f),Quaternion.identity);
                    foreach(float z in new[]{-.78f,.78f})Beam(wood,new Vector3(x,.1f,z),new Vector3(x,1.53f,0),.12f);
                    stone.Box(new Vector3(x,.08f,0),new Vector3(.43f,.16f,.45f),Quaternion.identity);
                }
                Beam(wood,new Vector3(-1.3f,2.08f,0),new Vector3(1.3f,2.08f,0),.16f);
                // Octagonal drum and spoked handwheel share a horizontal axle; one variant retains a weather cap.
                Cylinder(wood,new Vector3(0,1.57f,0),.27f,1.85f);
                foreach(float x in new[]{-.95f,.95f})Cylinder(iron,new Vector3(x,1.57f,0),.36f,.09f);
                Beam(iron,new Vector3(-1.35f,1.57f,0),new Vector3(1.60f,1.57f,0),.09f);
                var wheel=new Vector3(1.49f,1.57f,0);float radius=.57f;
                for(int k=0;k<8;k++){
                    float a=k*Mathf.PI/4,b=(k+1)*Mathf.PI/4;
                    var v=new Vector3(0,Mathf.Cos(a),Mathf.Sin(a));var w=new Vector3(0,Mathf.Cos(b),Mathf.Sin(b));
                    Beam(iron,wheel+v*radius,wheel+w*radius,.07f);
                    if(k%2==0)Beam(iron,wheel,wheel+v*radius,.055f);
                }
                Beam(wood,wheel+new Vector3(0,0,.48f),wheel+new Vector3(.22f,0,.48f),.10f);
                Beam(dark,new Vector3(-.16f,1.57f,-.25f),new Vector3(-.16f,.2f,-.25f),.04f);
                for(int k=0;k<4;k++)wood.Box(new Vector3(-.47f+k*.30f,.32f,.18f),new Vector3(.24f,.09f,1.2f),Quaternion.identity);
                // Empty ore trough and shovel at the shaft edge, with a few static coal remnants.
                var trough=new Vector3(0,.15f,1.13f);
                wood.Box(trough,new Vector3(1.65f,.12f,.62f),Quaternion.identity);
                foreach(float z in new[]{.82f,1.44f})wood.Box(new Vector3(0,.38f,z),new Vector3(1.7f,.42f,.08f),Quaternion.identity);
                foreach(float x in new[]{-.80f,.80f})wood.Box(new Vector3(x,.38f,1.13f),new Vector3(.08f,.42f,.62f),Quaternion.identity);
                for(int k=0;k<3;k++)CoalYardGeometry.Heap(dark,new Vector3(-.42f+k*.42f,.23f,1.1f),.17f,.18f);
                Beam(wood,new Vector3(-1.55f,.25f,-.35f),new Vector3(-1.32f,1.5f,0),.06f);
                iron.Box(new Vector3(-1.58f,.20f,-.40f),new Vector3(.28f,.32f,.055f),Quaternion.Euler(-15,0,-10));
                if(variant==1){
                    wood.Box(new Vector3(0,2.25f,.07f),new Vector3(2.8f,.12f,.90f),Quaternion.Euler(0,0,4));
                    snow.Box(new Vector3(-.35f,2.34f,.1f),new Vector3(1.9f,.05f,.72f),Quaternion.Euler(0,0,4));
                }else snow.Box(new Vector3(-.55f,2.18f,0),new Vector3(.82f,.06f,.20f),Quaternion.identity);
                snow.Box(new Vector3(.28f,.63f,1.44f),new Vector3(.54f,.06f,.14f),Quaternion.identity);
                Attach(wood,"手摇木架与煤槽",p.landscape.timber);Attach(iron,"轮缘与铁件",p.impact.rust);
                Attach(stone,"六边井圈",p.scenery.exposedRock);Attach(dark,"封闭井面与残煤",AssetDatabase.LoadAssetAtPath<Material>(MajorMineArt.Folder+"/Anthracite.mat"));
                Attach(snow,"井架残雪",p.landscape.snow);
                var before=SettlementArtAssets.Bounds(root);var target=SettlementArtAssets.Bounds(original);
                // Reuse the old XZ envelope and footing; only lower the production silhouette.
                float scale=Mathf.Min(target.size.x/before.size.x,target.size.z/before.size.z);
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=f.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>new Vector3(target.center.x, target.min.y,target.center.z)+(v-new Vector3(before.center.x,before.min.y,before.center.z))*scale).ToArray();
                    mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Folder+"/"+stem+"-"+f.name+".asset");
                    var owner=f.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Attach(AtlasMesh m,string name,Material material){if(!material)throw new InvalidDataException("矿村模型缺少材质："+name);m.Build(name,root.transform,material);}
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(a-b).magnitude),Quaternion.LookRotation(b-a));
        static void Cylinder(AtlasMesh m,Vector3 p,float radius,float length){
            for(int k=0;k<8;k++){
                float a=k*Mathf.PI/4,b=(k+1)*Mathf.PI/4;
                var u=new Vector3(0,Mathf.Cos(a),Mathf.Sin(a))*radius;var v=new Vector3(0,Mathf.Cos(b),Mathf.Sin(b))*radius;
                var front=p+Vector3.right*length*.5f;var back=p-Vector3.right*length*.5f;
                m.Quad(front+u,front+v,back+v,back+u);m.Triangle(front,front+u,front+v);m.Triangle(back,back+v,back+u);
            }
        }
    }
}
