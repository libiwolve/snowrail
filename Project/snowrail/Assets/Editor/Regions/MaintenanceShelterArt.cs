using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class MaintenanceShelterArt
    {
        public const string Folder=RegionAtlasScene.Art+"/RouteReports/MaintenanceShelter";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            p.reports.shelter=Make(p);EditorUtility.SetDirty(p.reports);AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(RegionAtlasProfile p){
            string path=Folder+"/WeatheredRecordShelter.prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject("覆雪养路记录亭");var wood=new AtlasMesh();var steel=new AtlasMesh();var rust=new AtlasMesh();
            var snow=new AtlasMesh();var paper=new AtlasMesh();var ink=new AtlasMesh();
            try{
                foreach(float x in new[]{-1.12f,1.12f}){
                    Box(wood,x,1.02f,-.35f,.16f,2.04f,.17f);
                    Box(rust,x,.25f,-.35f,.18f,.10f,.19f);
                    Beam(wood,new Vector3(x,1.62f,-.35f),new Vector3(x,2.04f,.30f),.09f);
                }
                // Separate weathered planks leave visible narrow gaps and a missing lower corner.
                for(int i=0;i<9;i++){
                    float x=-.96f+i*.24f;float h=i==8?.80f:1.24f;
                    Box(wood,x,1.78f-h*.5f,-.39f,.215f,h,.10f);
                }
                foreach(float y in new[]{.66f,1.62f})Box(wood,0,y,-.48f,2.28f,.10f,.09f);
                Beam(wood,new Vector3(-1,.67f,-.5f),new Vector3(.93f,1.61f,-.5f),.075f);
                var roof=Quaternion.Euler(-11,0,0);
                for(int i=0;i<5;i++){
                    float x=-1.10f+i*.55f;
                    steel.Box(new Vector3(x,2.12f,-.17f),new Vector3(.56f,.055f,1.28f),roof);
                    rust.Box(new Vector3(x-.24f,2.16f,-.17f),new Vector3(.025f,.04f,1.28f),roof);
                    if(i!=4)snow.Box(new Vector3(x,2.21f,-.25f),new Vector3(.54f,.075f,i==0?.91f:1.12f),roof);
                }
                steel.Box(new Vector3(1.39f,2.08f,.25f),new Vector3(.13f,.04f,.44f),Quaternion.Euler(-11,0,23));
                // Sheltered notice frame; abstract lines never encode the actual blocked branch.
                Box(steel,-.12f,1.29f,-.27f,1.67f,1.03f,.10f);
                foreach(float x in new[]{-.98f,.73f})Box(rust,x,1.29f,-.19f,.045f,1.11f,.075f);
                foreach(float y in new[]{.75f,1.83f})Box(rust,-.12f,y,-.19f,1.76f,.045f,.075f);
                Box(paper,-.45f,1.31f,-.20f,.67f,.77f,.018f);
                paper.Box(new Vector3(.30f,1.22f,-.19f),new Vector3(.52f,.55f,.018f),Quaternion.Euler(0,0,-6));
                foreach(float x in new[]{-.45f,.30f})Box(rust,x,1.66f,-.17f,.18f,.035f,.024f);
                for(int i=0;i<5;i++)Box(ink,-.46f,1.52f-i*.10f,-.183f,i==3?.26f:.48f,.018f,.008f);
                for(int i=0;i<3;i++)Box(ink,.27f,1.33f-i*.09f,-.174f,.34f,.018f,.008f);
                Box(wood,-.12f,.72f,.02f,1.72f,.08f,.48f);
                snow.Box(new Vector3(-.64f,.79f,.13f),new Vector3(.42f,.06f,.19f),Quaternion.identity);
                // An empty tool holder and a cold hand lamp, with no inventory or lighting semantics.
                Box(wood,.85f,.45f,.27f,.45f,.07f,.48f);
                foreach(float x in new[]{.65f,1.05f})Box(wood,x,.24f,.27f,.06f,.44f,.45f);
                Beam(steel,new Vector3(.80f,.06f,.47f),new Vector3(.95f,.75f,.40f),.045f);
                Beam(steel,new Vector3(.87f,.77f,.40f),new Vector3(1.04f,.74f,.40f),.07f);
                Box(steel,.91f,.54f,.15f,.19f,.10f,.19f);
                foreach(float x in new[]{.83f,.99f})Box(steel,x,.69f,.15f,.022f,.22f,.16f);
                Box(steel,.91f,.82f,.15f,.23f,.06f,.23f);
                Beam(steel,new Vector3(.86f,.85f,.15f),new Vector3(.86f,.94f,.15f),.018f);
                Beam(steel,new Vector3(.96f,.85f,.15f),new Vector3(.96f,.94f,.15f),.018f);
                Beam(steel,new Vector3(.86f,.94f,.15f),new Vector3(.96f,.94f,.15f),.018f);
                // Worn low bench stays within the existing clearing.
                for(int i=0;i<3;i++)wood.Box(new Vector3(-.64f,.35f,.54f+i*.16f),new Vector3(.75f,.09f,.13f),Quaternion.Euler(0,9,0));
                foreach(float x in new[]{-.91f,-.37f})Box(wood,x,.17f,.69f,.10f,.32f,.43f);
                snow.Box(new Vector3(-.71f,.42f,.71f),new Vector3(.49f,.055f,.37f),Quaternion.Euler(0,9,0));
                wood.Box(new Vector3(-.60f,.055f,1.18f),new Vector3(.11f,.08f,.62f),Quaternion.Euler(0,58,0));
                Save(wood,"旧板与矮凳",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Save(steel,"铁皮檐与旧工具",p.bridges.steel);Save(rust,"锈夹与框边",p.impact.rust);
                Save(snow,"檐上残雪",p.landscape.snow);Save(paper,"遮檐下的记录",AssetDatabase.LoadAssetAtPath<Material>(RegionAtlasScene.Art+"/RouteReports/OldPaper.mat"));
                Save(ink,"模糊笔划",p.routeDamage.charredWood);
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Save(AtlasMesh m,string name,Material material){
                    if(!material)throw new InvalidDataException("缺少记录亭材质："+name);
                    var go=m.Build(name,root.transform,material);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>p.reports.footprintRadius||v.y<-.01f))throw new InvalidDataException("记录亭超出统一占地："+name);
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+name+".asset");var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Box(AtlasMesh m,float x,float y,float z,float w,float h,float d)=>m.Box(new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.identity);
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
