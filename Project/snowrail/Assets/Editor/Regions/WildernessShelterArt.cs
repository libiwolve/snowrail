using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class WildernessShelterArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/WildernessShelters";
        public const string Original="Assets/Art/TerraceTown9445/Modules/FirewoodShelter.prefab";
        internal static GameObject Make(RegionAtlasProfile p,GameObject original,int variant)
        {
            string stem="WayShelter-"+variant,path=Folder+"/"+stem+".prefab";
            var root=new GameObject("荒野村歇脚棚 · "+variant);
            var wood=new AtlasMesh();var metal=new AtlasMesh();var snow=new AtlasMesh();
            try{
                // Open frontage exposes a resting bench and empty baggage rack at map scale.
                foreach(float x in new[]{-1.35f,1.35f})foreach(float z in new[]{-.72f,.72f}){
                    float height=z>0?2.35f:1.92f;
                    Beam(wood,new Vector3(x,0,z),new Vector3(x,height,z),.13f);
                    if(z>0)Beam(wood,new Vector3(x,height-.5f,z),new Vector3(x*.60f,height,z),.09f);
                }
                for(int k=0;k<7;k++){
                    float x=-1.14f+k*.38f,h=k==1&&variant==1?1.35f:1.88f;
                    wood.Box(new Vector3(x,h*.5f,.76f),new Vector3(.31f,h,.09f),Quaternion.identity);
                }
                foreach(float z in new[]{-.72f,.72f})Beam(wood,new Vector3(-1.45f,z>0?2.35f:1.92f,z),new Vector3(1.45f,z>0?2.35f:1.92f,z),.12f);
                for(int k=0;k<4;k++){
                    float x=-1.16f+k*.77f;
                    Beam(wood,new Vector3(x,1.94f,-.93f),new Vector3(x,2.43f,.99f),.08f);
                    if(k==(variant==0?3:0))continue;
                    metal.Box(new Vector3(x,2.20f,.02f),new Vector3(.72f,.07f,2.04f),Quaternion.Euler(-14,0,0));
                    snow.Box(new Vector3(x-.05f,2.27f,.17f),new Vector3(.54f,.065f,1.42f),Quaternion.Euler(-14,0,0));
                }
                // A broad low bench is the primary cue; no sacks implying guaranteed food stocks.
                for(int k=0;k<3;k++)wood.Box(new Vector3(-.42f,.5f,.16f+k*.15f),new Vector3(1.50f,.09f,.12f),Quaternion.identity);
                foreach(float x in new[]{-1.02f,.18f})wood.Box(new Vector3(x,.25f,.32f),new Vector3(.11f,.5f,.44f),Quaternion.identity);
                wood.Box(new Vector3(-.42f,.90f,.65f),new Vector3(1.52f,.18f,.08f),Quaternion.identity);
                foreach(float x in new[]{.63f,1.18f})foreach(float z in new[]{.1f,.6f})Beam(wood,new Vector3(x,.04f,z),new Vector3(x,1.31f,z),.07f);
                foreach(float y in new[]{.22f,.70f,1.22f})for(int k=0;k<3;k++)wood.Box(new Vector3(.90f,y,.17f+k*.17f),new Vector3(.65f,.07f,.12f),Quaternion.identity);
                // Split firewood under one end; a short empty towing sled rests across the front.
                for(int k=0;k<4;k++)wood.Box(new Vector3(-.95f+k*.18f,.13f,.27f),new Vector3(.14f,.18f,.58f),Quaternion.Euler(0,k*3,0));
                foreach(float x in new[]{-.38f,.38f}){
                    Beam(metal,new Vector3(x,.10f,-1.15f),new Vector3(x,.10f,-.49f),.065f);
                    Beam(metal,new Vector3(x,.10f,-1.15f),new Vector3(x,.25f,-1.37f),.065f);
                }
                for(int k=0;k<3;k++)wood.Box(new Vector3(0,.23f,-1.06f+k*.22f),new Vector3(.9f,.08f,.14f),Quaternion.identity);
                snow.Box(new Vector3(.12f,.3f,-.83f),new Vector3(.38f,.04f,.25f),Quaternion.identity);
                // Small unlit stove pipe is only a silhouette, with no smoke or light gameplay.
                metal.Box(new Vector3(-1.08f,.365f,-.23f),new Vector3(.35f,.73f,.30f),Quaternion.identity);
                Beam(metal,new Vector3(-1.08f,.73f,-.23f),new Vector3(-1.08f,1.6f,-.23f),.09f);
                Attach(wood,"旧木棚与歇脚长凳",p.landscape.timber);Attach(metal,"旧棚顶与空橇",p.impact.rust);Attach(snow,"棚檐残雪",p.landscape.snow);
                var from=SettlementArtAssets.Bounds(root);var to=SettlementArtAssets.Bounds(original);
                // Keep the existing footprint and footing, with a lower shelter roof below the house silhouette.
                var scale=new Vector3(to.size.x/from.size.x,to.size.y*.8f/from.size.y,to.size.z/from.size.z);
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=f.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>to.min+Vector3.Scale(v-from.min,scale)).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                    string meshPath=Folder+"/"+stem+"-"+f.name+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if(saved){saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.triangles=mesh.triangles;saved.normals=mesh.normals;saved.bounds=mesh.bounds;Object.DestroyImmediate(mesh);f.sharedMesh=saved;EditorUtility.SetDirty(saved);}
                    else AssetDatabase.CreateAsset(mesh,meshPath);
                    var owner=f.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Attach(AtlasMesh m,string name,Material mat){if(!mat)throw new InvalidDataException("歇脚棚缺少材质。");m.Build(name,root.transform,mat);}
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(a-b).magnitude),Quaternion.LookRotation(b-a));
    }
}
