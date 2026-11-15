using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class MajorMineArt
    {
        public const string Folder=RegionAtlasScene.Art+"/SettlementExpansion";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasSettlementExpansionProfile>(Folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasSettlementExpansionProfile>();
                var mine=ScriptableObject.CreateInstance<CompactSiteProfile>();mine.identity="煤脉大矿场 · 地区燃料产地";mine.radius=14;
                var city=p.settlementArt.rules.Single(r=>r.scale=="City"&&r.livelihood=="coal").variants[0];
                var modules=city.modules.Take(3).Select(m=>new CompactSiteModule{prefab=m.prefab,offset=m.offset+Vector3.forward*1.5f,yaw=m.yaw,scale=m.scale}).ToList();
                modules.Add(new CompactSiteModule{prefab=Portal(p),offset=new Vector3(0,0,-5),scale=1});
                var heat=city.modules[4];modules.Add(new CompactSiteModule{prefab=heat.prefab,offset=new Vector3(-6,heat.offset.y,3),scale=heat.scale,yaw=0});
                mine.modules=modules.ToArray();AssetDatabase.CreateAsset(mine,Folder+"/MajorMine.asset");cfg.mine=mine;
                AssetDatabase.CreateAsset(cfg,Folder+"/Settings.asset");
            }
            else if(cfg.artRevision<2){cfg.mine.modules[3].prefab=Portal(p);EditorUtility.SetDirty(cfg.mine);}
            cfg.artRevision=2;
            cfg.settlementSpacing=75;EditorUtility.SetDirty(cfg);
            p.expansion=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Portal(RegionAtlasProfile p){
            var root=new GameObject("六边大矿洞与装煤场");
            var rock=new AtlasMesh();var timber=new AtlasMesh();var steel=new AtlasMesh();var coal=new AtlasMesh();var snow=new AtlasMesh();var dark=new AtlasMesh();
            try{
                // A six-sided mouth embedded in its own compact rock apron; a shallow dark backing closes the exterior.
                var center=new Vector3(-1.8f,2.75f,.2f);
                for(int i=0;i<6;i++){
                    float a=(i*60+30)*Mathf.Deg2Rad,b=((i+1)*60+30)*Mathf.Deg2Rad;
                    Vector3 V(float angle,float radius,float z)=>center+new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius*(radius<2?1.5f:1),z);
                    rock.Quad(V(a,2.5f,0),V(a,1.65f,-.05f),V(b,1.65f,-.05f),V(b,2.5f,0));
                    rock.Quad(V(b,2.5f,0),V(a,2.5f,0),V(a,2.65f,1.9f),V(b,2.65f,1.9f));
                    rock.Quad(V(a,1.65f,-.05f),V(b,1.65f,-.05f),V(b,1.65f,.8f),V(a,1.65f,.8f));
                    dark.Triangle(center+Vector3.forward*.85f,V(b,1.65f,.85f),V(a,1.65f,.85f));
                    Beam(timber,V(a,1.72f,-.15f),V(b,1.72f,-.15f),.16f);
                }
                // Low polygon snow cap follows the upper rock faces, keeping the portal readable.
                snow.Box(new Vector3(-1.8f,5.12f,1.1f),new Vector3(2.5f,.14f,1.6f),Quaternion.identity);
                // Mine tram rails stop at the visible mouth; no playable interior.
                foreach(float x in new[]{-2.22f,-1.38f})Beam(steel,new Vector3(x,.12f,-3.25f),new Vector3(x,.12f,.5f),.075f);
                for(int i=0;i<7;i++)timber.Box(new Vector3(-1.8f,.08f,-3.1f+i*.5f),new Vector3(1.4f,.12f,.14f),Quaternion.identity);
                Cart(new Vector3(-1.8f,.35f,-1.5f));
                // Elevated sorting chute connects the mouth to an open coal bunker.
                Beam(steel,new Vector3(.15f,1.5f,.7f),new Vector3(3.8f,2.35f,.7f),.24f);
                foreach(float x in new[]{.4f,2.6f,3.8f}){
                    Beam(steel,new Vector3(x,.08f,.25f),new Vector3(x,1.6f+x*.18f,.25f),.11f);
                    Beam(steel,new Vector3(x,.08f,1.15f),new Vector3(x,1.6f+x*.18f,1.15f),.11f);
                }
                foreach(float z in new[]{.18f,1.22f})Beam(steel,new Vector3(.1f,1.64f,z),new Vector3(4.1f,2.55f,z),.09f);
                steel.Box(new Vector3(4.1f,1.9f,.7f),new Vector3(.75f,.25f,1),Quaternion.Euler(0,0,-45));
                foreach(float x in new[]{2.4f,5.5f})timber.Box(new Vector3(x,.65f,-1.5f),new Vector3(.16f,1.3f,3),Quaternion.identity);
                timber.Box(new Vector3(3.95f,.65f,0),new Vector3(3.2f,1.3f,.16f),Quaternion.identity);
                for(int row=0;row<3;row++)for(int i=0;i<3;i++)Mound(coal,new Vector3(2.95f+i*.85f,.08f,-2.4f+row*.85f),.62f,.55f+(i+row)%2*.23f);
                snow.Box(new Vector3(5.5f,1.34f,-1.4f),new Vector3(.2f,.08f,2.6f),Quaternion.identity);
                // A loading canopy and empty weighing platform; stock quantities are deliberately not encoded by meshes.
                foreach(float x in new[]{-5.8f,-4.6f})foreach(float z in new[]{-2.1f,-.7f})Beam(timber,new Vector3(x,0,z),new Vector3(x,2.2f,z),.12f);
                timber.Box(new Vector3(-5.2f,2.23f,-1.4f),new Vector3(1.65f,.12f,1.9f),Quaternion.Euler(0,0,7));
                snow.Box(new Vector3(-5.2f,2.31f,-1.4f),new Vector3(1.6f,.06f,1.8f),Quaternion.Euler(0,0,7));
                steel.Box(new Vector3(-5.2f,.15f,-1.4f),new Vector3(1.25f,.3f,1.5f),Quaternion.identity);
                Save(rock,"六边矿口与岩壁",p.landscape.rock);Save(timber,"矿口支护与煤仓",p.landscape.timber);
                Save(steel,"运煤栈桥与矿车",p.bridges.steel);Save(coal,"煤堆",p.impact.ash);Save(dark,"封闭的暗矿口",p.impact.ash);Save(snow,"矿场覆雪",p.landscape.snow);
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/MajorMineExterior.prefab");
                void Cart(Vector3 pos){
                    steel.Box(pos,new Vector3(1.1f,.12f,1.35f),Quaternion.identity);
                    foreach(float x in new[]{-.53f,.53f})steel.Box(pos+new Vector3(x,.42f,0),new Vector3(.08f,.75f,1.35f),Quaternion.identity);
                    foreach(float z in new[]{-.64f,.64f})steel.Box(pos+new Vector3(0,.42f,z),new Vector3(1.1f,.75f,.08f),Quaternion.identity);
                    Mound(coal,pos+Vector3.up*.43f,.49f,.4f);
                }
                void Save(AtlasMesh m,string name,Material mat){
                    var go=m.Build(name,root.transform,mat);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh.vertices.Any(v=>v.y<-.1f||new Vector2(v.x,v.z-5).magnitude>13.5f))throw new InvalidDataException("大矿场外观越出占地："+name);
                    string path=Folder+"/"+name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);go.GetComponent<MeshFilter>().sharedMesh=existing;EditorUtility.SetDirty(existing);}
                    else AssetDatabase.CreateAsset(mesh,path);
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(a-b).magnitude),Quaternion.LookRotation(b-a));
        static void Mound(AtlasMesh m,Vector3 p,float r,float h){for(int i=0;i<6;i++){float a=i*Mathf.PI/3,b=(i+1)*Mathf.PI/3;m.Triangle(p+Vector3.up*h,p+new Vector3(Mathf.Cos(b)*r,0,Mathf.Sin(b)*r),p+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r));}}
    }
}
