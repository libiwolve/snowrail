using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class EvacuationCampArt
    {
        public static bool OnlyCamps{get;private set;}
        const string Folder=RegionAtlasScene.Art+"/HumanTraces/EvacuationCamps";
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var rule=p.traces.rules.Single(r=>r.id=="evacuation-camp");
            for(int i=0;i<2;i++)rule.variants[i]=Make(p,rule.radius,i);
            EditorUtility.SetDirty(rule);AssetDatabase.SaveAssets();
            OnlyCamps=true;try{RegionAtlasScene.Build();}finally{OnlyCamps=false;}
        }
        static GameObject Make(RegionAtlasProfile p,float radius,int variant){
            string path=Folder+"/AbandonedCamp-"+variant+".prefab";
            var found=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(found)return found;
            var root=new GameObject(variant==0?"撤离营地 · 裂篷":"撤离营地 · 倒架");
            var poles=new AtlasMesh();var cloth=new AtlasMesh();var iron=new AtlasMesh();var snow=new AtlasMesh();var stone=new AtlasMesh();
            var wood=AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat");
            var fabric=AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/FadedCanvas.mat");
            var rust=AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat");
            try{
                // A long ridge tent, visibly empty through an open front. Variant 1 loses its front pole.
                var front=new Vector3(-.55f,variant==0?1.9f:.62f,-1.5f);
                var back=new Vector3(-.55f,1.82f,1.30f);
                Beam(poles,new Vector3(front.x,0,front.z),front,.105f);Beam(poles,new Vector3(back.x,0,back.z),back,.105f);
                Beam(poles,front,back,.09f);
                var lf=new Vector3(-2.15f,.08f,-1.55f);var lb=new Vector3(-2.1f,.08f,1.4f);
                var rf=new Vector3(1.02f,.08f,-1.55f);var rb=new Vector3(1.05f,.08f,1.4f);
                Quad(cloth,front,back,lb,lf);
                var seam=Vector3.Lerp(front,back,.47f);var torn=Vector3.Lerp(rf,rb,.51f)+Vector3.up*.18f;
                Quad(cloth,front,Vector3.Lerp(front,seam,.72f),Vector3.Lerp(rf,torn,.66f),rf);
                Quad(cloth,Vector3.Lerp(seam,back,.16f),back,rb,Vector3.Lerp(torn,rb,.19f));
                Triangle(cloth,seam+new Vector3(.17f,-.14f,.1f),torn+new Vector3(-.32f,.10f,.05f),torn+new Vector3(.05f,-.08f,.3f));
                Triangle(cloth,front,lf,Vector3.Lerp(lf,rf,.24f));
                Triangle(cloth,back,rb,lb);
                // Torn hems, tie ropes and a loose collapsed pole give direction without simulating wind.
                foreach(var anchor in new[]{lf,lb,rf,rb}){
                    var peg=anchor+new Vector3(anchor.x<-.5f?-.28f:.28f,0,anchor.z<0?-.25f:.25f);
                    Beam(iron,anchor+Vector3.up*.12f,peg+Vector3.up*.03f,.025f);
                    Beam(poles,peg,peg+new Vector3(.05f,.27f,.04f),.065f);
                }
                if(variant==1)Beam(poles,new Vector3(-1.4f,.10f,-2.2f),new Vector3(.05f,.14f,-2.5f),.09f);
                // A low broken windbreak behind the shelter, never a new building.
                for(int i=0;i<4;i++){
                    float x=-2.1f+i*.7f,h=i==1?.38f:.62f;
                    poles.Box(new Vector3(x,h*.5f,2.02f),new Vector3(.62f,h,.12f),Quaternion.Euler(0,0,i==3?-13:0));
                }
                // Cold fire ring at the open side, with a tipped cooking pot and detached handle.
                var fire=new Vector3(1.88f,0,-.25f);
                for(int k=0;k<6;k++){
                    float a=k*Mathf.PI/3;stone.Box(fire+new Vector3(Mathf.Cos(a)*.53f,.1f,Mathf.Sin(a)*.53f),new Vector3(.30f,.20f,.22f),Quaternion.Euler(0,-k*60,0));
                }
                iron.Box(fire+Vector3.up*.035f,new Vector3(.65f,.065f,.65f),Quaternion.identity);
                Beam(poles,fire+new Vector3(-.2f,.10f,-.14f),fire+new Vector3(.21f,.11f,.18f),.095f);
                Pot(iron,new Vector3(2.70f,.17f,.65f));
                // Empty drag sled: runners, bare slats and an open packing crate.
                var sled=new Vector3(1.05f,0,2.13f);
                foreach(float x in new[]{-.32f,.32f}){
                    poles.Box(sled+new Vector3(x,.08f,0),new Vector3(.13f,.16f,1.36f),Quaternion.identity);
                    Beam(poles,sled+new Vector3(x,.08f,-.65f),sled+new Vector3(x,.25f,-.88f),.12f);
                }
                for(int i=0;i<4;i++)poles.Box(sled+new Vector3(0,.21f,-.4f+i*.28f),new Vector3(.8f,.10f,.17f),Quaternion.identity);
                Crate(poles,new Vector3(2.65f,.10f,1.8f));
                poles.Box(new Vector3(2.85f,.10f,2.55f),new Vector3(.72f,.08f,.45f),Quaternion.Euler(0,28,8));
                // Few low hex snowbanks break the tent base without covering its readable silhouette.
                Drift(snow,new Vector3(-1.8f,-.04f,.8f),.75f,.24f);
                Drift(snow,new Vector3(-1.05f,-.04f,1.8f),.8f,.21f);
                Drift(snow,new Vector3(.45f,-.04f,-1.45f),.55f,variant==0?.15f:.26f);
                snow.Box(sled+new Vector3(.08f,.29f,.22f),new Vector3(.45f,.035f,.45f),Quaternion.identity);
                Build(poles,"旧杆与空橇",wood);Build(cloth,"撕裂帐篷",fabric);Build(iron,"冷火塘与旧锅",rust);
                Build(stone,"火塘石圈",p.landscape.rock);Build(snow,"风积雪",p.landscape.snow);
                foreach(var mf in root.GetComponentsInChildren<MeshFilter>())foreach(var v in mf.sharedMesh.vertices)
                    if(new Vector2(v.x,v.z).magnitude>radius)throw new InvalidDataException("营地模型超出原占地");
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Build(AtlasMesh mesh,string name,Material mat){
                    var go=mesh.Build(name,root.transform,mat);if(!go)return;
                    AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh,Folder+"/"+variant+"-"+name+".asset");
                    go.GetComponent<AtlasGeneratedMeshOwner>().transient=false;Object.DestroyImmediate(go.GetComponent<AtlasGeneratedMeshOwner>());
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Pot(AtlasMesh m,Vector3 p){
            for(int k=0;k<8;k++){float a=k*Mathf.PI/4,b=(k+1)*Mathf.PI/4;var u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var v=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                Quad(m,p+u*.23f,p+v*.23f,p+v*.27f+Vector3.up*.25f,p+u*.27f+Vector3.up*.25f);
            }
            m.Box(p+Vector3.down*.025f,new Vector3(.34f,.05f,.34f),Quaternion.identity);
            Beam(m,p+new Vector3(.32f,.13f,0),p+new Vector3(.57f,.14f,.06f),.05f);
        }
        static void Crate(AtlasMesh m,Vector3 p){
            m.Box(p,new Vector3(.7f,.12f,.6f),Quaternion.identity);
            foreach(float x in new[]{-.32f,.32f})m.Box(p+new Vector3(x,.25f,0),new Vector3(.08f,.5f,.6f),Quaternion.identity);
            m.Box(p+new Vector3(0,.25f,.27f),new Vector3(.6f,.5f,.08f),Quaternion.identity);
        }
        static void Drift(AtlasMesh m,Vector3 p,float r,float h){
            for(int k=0;k<6;k++){float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
                m.Triangle(p+Vector3.up*h,p+new Vector3(Mathf.Cos(b)*r,0,Mathf.Sin(b)*r),p+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r));}
        }
        static void Triangle(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c){m.Triangle(a,b,c);m.Triangle(c,b,a);}
        static void Quad(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d){m.Quad(a,b,c,d);m.Quad(d,c,b,a);}
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-撤离营地/"+plan.worldId;Directory.CreateDirectory(folder);
            var trace=plan.traces.First(t=>t.ruleId=="evacuation-camp"&&world.initialRegions.Any(r=>r.index==t.regionIndex));
            var focus=trace.position+Vector3.up*.7f;camera.orthographic=true;camera.orthographicSize=4.8f;camera.aspect=16f/9;
            camera.transform.position=focus+Quaternion.Euler(0,trace.yaw,0)*new Vector3(7,7,-10);camera.transform.LookAt(focus);
            RegionSceneCapture.Capture(camera,Path.Combine(folder,"撤离营地近景.png"));
            RegionSceneCapture.Frame(camera,trace.position,18);RegionSceneCapture.Capture(camera,Path.Combine(folder,"雪原营地.png"));
            File.WriteAllText(Path.Combine(folder,"result.txt"),plan.worldId+"\n"+trace.id+" region="+trace.regionIndex+" variant="+trace.variant+
                "\nactual camps="+plan.traces.Count(t=>t.ruleId=="evacuation-camp")+"; existing placement and hooks retained");
        }
    }
}
