using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class TownBoilerArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/TownBoilers";
        public const string Original="Assets/Art/WinterTimberBoiler/中央六边锅炉.prefab";
        internal static GameObject Make(RegionAtlasProfile p,int variant)
        {
            string stem="HexBoiler-"+variant;var root=new GameObject("旧六边供暖炉 · "+variant);
            var shell=new AtlasMesh();var rust=new AtlasMesh();var dark=new AtlasMesh();var snow=new AtlasMesh();var stone=new AtlasMesh();
            try{
                // A squat six-sided firebox, wide collar and narrow flue read separately from a house.
                Hex(stone,Vector3.zero,1.06f,.17f);
                Hex(shell,new Vector3(0,.17f,0),.84f,1.30f);
                foreach(float y in new[]{.23f,1.18f})Hex(rust,new Vector3(0,y,0),.88f,.10f);
                Hex(shell,new Vector3(0,1.47f,0),.97f,.13f);
                Hex(shell,new Vector3(0,1.60f,.21f),.25f,1.65f);
                foreach(float y in new[]{1.75f,2.75f,3.19f})Hex(rust,new Vector3(0,y,.21f),.29f,.09f);
                Hex(dark,new Vector3(0,3.285f,.21f),.21f,.01f);
                if(variant==1){
                    foreach(float x in new[]{-.22f,.22f})Beam(rust,new Vector3(x,3.25f,.21f),new Vector3(x,3.55f,.21f),.05f);
                    Hex(shell,new Vector3(0,3.55f,.21f),.43f,.06f);
                    Hex(snow,new Vector3(-.05f,3.61f,.21f),.32f,.04f);
                }
                // Closed fire door, hinges, latch and ash grille; no emissive fire or smoke.
                shell.Box(new Vector3(0,.77f,-.76f),new Vector3(.78f,.86f,.11f),Quaternion.identity);
                dark.Box(new Vector3(0,.78f,-.83f),new Vector3(.62f,.66f,.05f),Quaternion.identity);
                rust.Box(new Vector3(.18f,.77f,-.88f),new Vector3(.29f,.06f,.06f),Quaternion.identity);
                foreach(float y in new[]{.54f,1.02f})rust.Box(new Vector3(-.34f,y,-.85f),new Vector3(.13f,.10f,.08f),Quaternion.identity);
                for(int i=0;i<4;i++)shell.Box(new Vector3(-.22f+i*.145f,.55f,-.88f),new Vector3(.045f,.19f,.035f),Quaternion.identity);
                // Local capped return pipes stay inside this module, without inventing a town-wide heat network.
                float side=variant==0?1:-1;
                var a=new Vector3(.63f*side,.82f,.10f);var b=new Vector3(1.10f*side,.82f,.10f);var c=new Vector3(1.10f*side,.20f,.10f);
                Beam(rust,a,b,.15f);Beam(rust,b,c,.15f);Beam(rust,c,c+Vector3.back*.56f,.15f);
                var wheel=b+Vector3.back*.15f;
                for(int k=0;k<6;k++){
                    float t=k*Mathf.PI/3,u=(k+1)*Mathf.PI/3;
                    var v=new Vector3(Mathf.Cos(t),Mathf.Sin(t),0)*.20f;var w=new Vector3(Mathf.Cos(u),Mathf.Sin(u),0)*.20f;
                    Beam(rust,wheel+v,wheel+w,.045f);if(k%2==0)Beam(rust,wheel,wheel+v,.035f);
                }
                // Snow only on the outer shoulder and plinth, leaving the hexagonal furnace readable.
                for(int k=0;k<3;k++){
                    float a0=(k+variant*2)*Mathf.PI/3;var center=new Vector3(Mathf.Cos(a0)*.70f,1.64f,Mathf.Sin(a0)*.70f);
                    snow.Box(center,new Vector3(.36f,.045f,.20f),Quaternion.Euler(0,-a0*Mathf.Rad2Deg,0));
                }
                snow.Box(new Vector3(-.48f,.20f,.63f),new Vector3(.5f,.05f,.30f),Quaternion.Euler(0,30,0));
                Attach(stone,"六边炉基",p.scenery.exposedRock);Attach(shell,"炉身与烟囱",p.landscape.railSteel);
                Attach(rust,"旧铁箍与管阀",p.impact.rust);Attach(dark,"炉门与烟道",AssetDatabase.LoadAssetAtPath<Material>(MajorMineArt.Folder+"/Anthracite.mat"));Attach(snow,"炉肩残雪",p.landscape.snow);
                var from=SettlementArtAssets.Bounds(root);var to=SettlementArtAssets.Bounds(AssetDatabase.LoadAssetAtPath<GameObject>(Original));
                var scale=new Vector3(to.size.x/from.size.x,to.size.y/from.size.y,to.size.z/from.size.z);
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=f.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>to.min+Vector3.Scale(v-from.min,scale)).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                    string path=Folder+"/"+stem+"-"+f.name+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(saved){saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.triangles=mesh.triangles;saved.normals=mesh.normals;saved.bounds=mesh.bounds;Object.DestroyImmediate(mesh);f.sharedMesh=saved;EditorUtility.SetDirty(saved);}else AssetDatabase.CreateAsset(mesh,path);
                    var owner=f.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+stem+".prefab");
                void Attach(AtlasMesh mesh,string name,Material material){if(!material)throw new InvalidDataException("锅炉缺少材质："+name);mesh.Build(name,root.transform,material);}
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,(a-b).magnitude),Quaternion.LookRotation(b-a));
        static void Hex(AtlasMesh m,Vector3 p,float radius,float height){
            for(int k=0;k<6;k++){
                float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;var u=p+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);var v=p+new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius);var up=Vector3.up*height;
                m.Quad(u,u+up,v+up,v);m.Triangle(p+up,v+up,u+up);m.Triangle(p,u,v);
            }
        }
    }
}
