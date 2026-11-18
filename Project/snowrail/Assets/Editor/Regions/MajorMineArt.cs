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
            else if(cfg.artRevision<5){cfg.mine.modules[3].prefab=Portal(p);EditorUtility.SetDirty(cfg.mine);}
            cfg.artRevision=5;
            cfg.settlementSpacing=75;EditorUtility.SetDirty(cfg);
            p.expansion=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        // Source-only refresh: existing saved scenes reference these meshes directly.
        public static void RefreshExterior(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            if(!p||!p.expansion||!p.expansion.mine)throw new InvalidDataException("缺少已接入的大矿场配置。");
            p.expansion.mine.modules[3].prefab=Portal(p);p.expansion.artRevision=5;
            EditorUtility.SetDirty(p.expansion.mine);EditorUtility.SetDirty(p.expansion);AssetDatabase.SaveAssets();
        }
        internal static void RefreshCoalYard(RegionAtlasProfile profile){Portal(profile);AssetDatabase.SaveAssets();}
        static GameObject Portal(RegionAtlasProfile p){
            var root=new GameObject("六边大矿洞与装煤场");
            var rock=new AtlasMesh();var timber=new AtlasMesh();var steel=new AtlasMesh();var coal=new AtlasMesh();var snow=new AtlasMesh();var dark=new AtlasMesh();
            try{
                // A broad, low six-sided adit in a rock shoulder, not a freestanding vertical gate.
                var mouth=new[]{new Vector2(-1.8f,.12f),new Vector2(1.8f,.12f),new Vector2(2.2f,1.25f),
                    new Vector2(1.25f,2.35f),new Vector2(-1.25f,2.35f),new Vector2(-2.2f,1.25f)};
                var rim=new[]{new Vector2(-3.6f,0),new Vector2(3,0),new Vector2(3.5f,1.7f),
                    new Vector2(1.5f,3.45f),new Vector2(-1.9f,3.65f),new Vector2(-3.5f,1.6f)};
                var rear=new[]{new Vector2(-3.6f,0),new Vector2(3,0),new Vector2(3.3f,.65f),
                    new Vector2(1.5f,1.5f),new Vector2(-1.9f,1.6f),new Vector2(-3.3f,.65f)};
                Vector3 Front(Vector2 v,float z)=>new Vector3(-1.8f+v.x,v.y,z);
                Vector3 Inner(int i)=>Front(mouth[i],-.3f);
                Vector3 Back(int i)=>Front(new Vector2(mouth[i].x*.78f,.12f+(mouth[i].y-.12f)*.84f),1.35f);
                for(int i=0;i<6;i++){
                    int j=(i+1)%6;
                    var a=Front(rim[i],0);var b=Front(rim[j],0);var c=Front(rear[j],2.5f);var d=Front(rear[i],2.5f);
                    rock.Quad(a,Inner(i),Inner(j),b);
                    rock.Quad(a,b,c,d);
                    rock.Quad(Inner(i),Back(i),Back(j),Inner(j));
                    dark.Triangle(new Vector3(-1.8f,1,1.36f),Back(j),Back(i));
                    if(i!=0)Beam(timber,Inner(i)-Vector3.forward*.07f,Inner(j)-Vector3.forward*.07f,.15f);
                    if(i>=2&&i<=4){
                        // Broken snow cap sits on the actual sloping outcrop instead of a rectangular roof.
                        var sa=Vector3.Lerp(a,d,.12f)+Vector3.up*.055f;
                        var sb=Vector3.Lerp(b,c,.12f)+Vector3.up*.055f;
                        snow.Quad(sa,sb,c+Vector3.up*.055f,d+Vector3.up*.055f);
                    }
                }
                // Mine tram rails stop at the visible mouth; no playable interior.
                foreach(float x in new[]{-2.22f,-1.38f})Beam(steel,new Vector3(x,.18f,-3.25f),new Vector3(x,.18f,1.2f),.075f);
                for(int i=0;i<9;i++)timber.Box(new Vector3(-1.8f,.13f,-3.1f+i*.5f),new Vector3(1.4f,.12f,.14f),Quaternion.identity);
                CoalYardGeometry.Cart(steel,coal,new Vector3(-1.8f,.62f,-1.5f));
                // Elevated sorting chute connects the mouth to an open coal bunker.
                Beam(steel,new Vector3(.15f,1.5f,.7f),new Vector3(3.8f,2.35f,.7f),.24f);
                foreach(float x in new[]{.4f,2.6f,3.8f}){
                    Beam(steel,new Vector3(x,.08f,.25f),new Vector3(x,1.6f+x*.18f,.25f),.11f);
                    Beam(steel,new Vector3(x,.08f,1.15f),new Vector3(x,1.6f+x*.18f,1.15f),.11f);
                }
                foreach(float z in new[]{.18f,1.22f})Beam(steel,new Vector3(.1f,1.64f,z),new Vector3(4.1f,2.55f,z),.09f);
                // A visible belt and braced frame carry coal above the rear wall, then a
                // downward chute turns into the bunker. These are exterior shapes only.
                var beltStart=new Vector3(.15f,1.72f,.7f);var beltEnd=new Vector3(4.1f,2.62f,.7f);
                Tray(coal,beltStart,beltEnd,.72f,.10f);
                for(int i=0;i<7;i++){
                    var at=Vector3.Lerp(beltStart,beltEnd,i/6f);
                    Beam(steel,at+new Vector3(0,-.12f,-.44f),at+new Vector3(0,-.12f,.44f),.10f);
                    if(i%2==1)Mound(coal,at+Vector3.up*.06f,.16f,.16f);
                }
                foreach(float z in new[]{.25f,1.15f}){
                    Beam(steel,new Vector3(.4f,.15f,z),new Vector3(2.6f,1.85f,z),.075f);
                    Beam(steel,new Vector3(2.6f,.15f,z),new Vector3(3.8f,2.12f,z),.075f);
                }
                var chuteStart=new Vector3(4.1f,2.57f,.68f);var chuteEnd=new Vector3(4.1f,1.18f,-1.25f);
                Tray(steel,chuteStart,chuteEnd,.80f,.10f);
                foreach(float side in new[]{-.42f,.42f})
                    Tray(steel,chuteStart+new Vector3(side,.14f,0),chuteEnd+new Vector3(side,.14f,0),.08f,.28f);
                Tray(coal,chuteStart+Vector3.up*.065f,chuteEnd+Vector3.up*.065f,.62f,.025f);
                steel.Box(new Vector3(3.8f,2.49f,1.46f),new Vector3(.48f,.36f,.38f),Quaternion.identity);
                snow.Box(new Vector3(3.8f,2.69f,1.46f),new Vector3(.44f,.045f,.34f),Quaternion.identity);
                foreach(float x in new[]{2.4f,5.5f})timber.Box(new Vector3(x,.65f,-1.5f),new Vector3(.16f,1.3f,3),Quaternion.identity);
                timber.Box(new Vector3(3.95f,.65f,0),new Vector3(3.2f,1.3f,.16f),Quaternion.identity);
                for(int row=0;row<3;row++)for(int i=0;i<3;i++)Mound(coal,new Vector3(2.95f+i*.85f,.08f,-2.4f+row*.85f),.62f,.55f+(i+row)%2*.23f);
                snow.Box(new Vector3(5.5f,1.34f,-1.4f),new Vector3(.2f,.08f,2.6f),Quaternion.identity);
                foreach(var spill in new[]{new Vector3(3,.05f,-3.05f),new Vector3(3.5f,.05f,-3.1f),new Vector3(4.4f,.05f,-3.05f)})
                    Mound(coal,spill,.12f,.10f);
                // A loading canopy and empty weighing platform; stock quantities are deliberately not encoded by meshes.
                foreach(float x in new[]{-5.8f,-4.6f})foreach(float z in new[]{-2.1f,-.7f})Beam(timber,new Vector3(x,0,z),new Vector3(x,2.2f,z),.12f);
                timber.Box(new Vector3(-5.2f,2.23f,-1.4f),new Vector3(1.65f,.12f,1.9f),Quaternion.Euler(0,0,7));
                snow.Box(new Vector3(-5.2f,2.31f,-1.4f),new Vector3(1.6f,.06f,1.8f),Quaternion.Euler(0,0,7));
                steel.Box(new Vector3(-5.2f,.15f,-1.4f),new Vector3(1.25f,.3f,1.5f),Quaternion.identity);
                Save(rock,"六边矿口与岩壁",p.landscape.rock);Save(timber,"矿口支护与煤仓",p.landscape.timber);
                Save(steel,"运煤栈桥与矿车",p.bridges.steel);Save(coal,"煤堆",CoalMaterial());Save(dark,"封闭的暗矿口",p.impact.ash);Save(snow,"矿场覆雪",p.landscape.snow);
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/MajorMineExterior.prefab");
                void Save(AtlasMesh m,string name,Material mat){
                    var go=m.Build(name,root.transform,mat);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh.vertices.Any(v=>v.y<-.1f||new Vector2(v.x,v.z-5).magnitude>13.5f))throw new InvalidDataException("大矿场外观越出占地："+name);
                    string path=Folder+"/"+name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(existing){
                        // Upload changed geometry as well as serializing it; CopySerialized can leave the
                        // loaded mesh's render buffers showing the previous shape during this capture.
                        existing.Clear();existing.indexFormat=mesh.indexFormat;existing.vertices=mesh.vertices;
                        existing.triangles=mesh.triangles;existing.normals=mesh.normals;existing.bounds=mesh.bounds;
                        Object.DestroyImmediate(mesh);go.GetComponent<MeshFilter>().sharedMesh=existing;EditorUtility.SetDirty(existing);
                    }
                    else AssetDatabase.CreateAsset(mesh,path);
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Tray(AtlasMesh m,Vector3 a,Vector3 b,float width,float thickness)=>m.Box((a+b)*.5f,new Vector3(width,thickness,(a-b).magnitude),Quaternion.LookRotation(b-a));
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(a-b).magnitude),Quaternion.LookRotation(b-a));
        static void Mound(AtlasMesh m,Vector3 p,float r,float h)=>CoalYardGeometry.Heap(m,p,r,h);
        static Material CoalMaterial(){
            string path=Folder+"/Anthracite.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("缺少沙盘URP材质。");
                mat=new Material(shader){name="Anthracite"};mat.SetColor("_BaseColor",new Color(.075f,.085f,.095f));mat.SetFloat("_Smoothness",.12f);AssetDatabase.CreateAsset(mat,path);}
            return mat;
        }
    }
}
