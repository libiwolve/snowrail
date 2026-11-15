using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class RoadsideWorkArt
    {
        internal const string Folder=RegionAtlasScene.Art+"/HumanTraces/RoadsideWork";
        public static bool OnlyWork{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            foreach(string id in new[]{"logging-sled","rail-shelter"}){
                var rule=profile.traces.rules.Single(r=>r.id==id);
                for(int i=0;i<2;i++)rule.variants[i]=Make(profile,rule,i);
                EditorUtility.SetDirty(rule);
            }
            AssetDatabase.SaveAssets();OnlyWork=true;try{RegionAtlasScene.Build();}finally{OnlyWork=false;}
        }
        internal static GameObject Make(RegionAtlasProfile p,AtlasTraceRule rule,int variant,bool refresh=false){
            string stem=rule.id+"-"+variant,path=Folder+"/"+stem+".prefab";
            var found=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(found&&!refresh)return found;
            var root=new GameObject(rule.displayName+" · "+variant);
            var wood=new AtlasMesh();var iron=new AtlasMesh();var ends=new AtlasMesh();var snow=new AtlasMesh();var paint=new AtlasMesh();
            try{
                if(rule.id=="logging-sled")Logging(wood,iron,ends,snow,variant);else Shelter(wood,iron,paint,snow,variant);
                Build(wood,"旧木构",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Build(iron,"锈铁",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat"));
                Build(ends,"原木端面",Material("CutWood",new Color(.43f,.36f,.25f)));
                Build(snow,"残雪",p.landscape.snow);
                Build(paint,"旧漆牌",Material("OldEnamel",new Color(.30f,.38f,.38f)));
                foreach(var mf in root.GetComponentsInChildren<MeshFilter>())foreach(var v in mf.sharedMesh.vertices)
                    if(new Vector2(v.x,v.z).magnitude>rule.radius)throw new InvalidDataException(stem+" 超出原占地");
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Build(AtlasMesh m,string name,Material mat){var go=m.Build(name,root.transform,mat);if(!go)return;
                    var mesh=go.GetComponent<MeshFilter>().sharedMesh;string meshPath=Folder+"/"+stem+"-"+name+".asset";
                    var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if(saved){saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.triangles=mesh.triangles;
                        saved.normals=mesh.normals;saved.bounds=mesh.bounds;Object.DestroyImmediate(mesh);go.GetComponent<MeshFilter>().sharedMesh=saved;EditorUtility.SetDirty(saved);}
                    else AssetDatabase.CreateAsset(mesh,meshPath);
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);}
            }finally{Object.DestroyImmediate(root);}
        }
        static void Logging(AtlasMesh wood,AtlasMesh iron,AtlasMesh ends,AtlasMesh snow,int variant){
            // Bare runners curl upward; one side rail has snapped rather than forming a perfect crate.
            foreach(float x in new[]{-.8f,.8f}){
                wood.Box(new Vector3(x,.14f,0),new Vector3(.19f,.24f,3.5f),Quaternion.identity);
                Beam(wood,new Vector3(x,.14f,-1.7f),new Vector3(x,.43f,-2.05f),.19f);
            }
            for(int k=0;k<5;k++)wood.Box(new Vector3(0,.34f,-1.35f+k*.66f),new Vector3(2.05f,.14f,.22f),Quaternion.identity);
            foreach(float z in new[]{-1.1f,1.15f})foreach(float x in new[]{-1.02f,1.02f})
                Beam(wood,new Vector3(x,.3f,z),new Vector3(x+(.08f*x),x<0?1.05f:.64f,z),.13f);
            if(variant==0){
                Log(new Vector3(-.38f,.71f,0),.30f,3.25f,Quaternion.Euler(0,-3,0));
                Log(new Vector3(.29f,.69f,.08f),.28f,3.05f,Quaternion.Euler(0,4,0));
                Log(new Vector3(-.05f,1.20f,.15f),.29f,2.8f,Quaternion.Euler(0,3,0));
                snow.Box(new Vector3(-.35f,1.015f,.2f),new Vector3(.23f,.065f,2.15f),Quaternion.Euler(0,-3,0));
                snow.Box(new Vector3(-.05f,1.49f,.15f),new Vector3(.22f,.05f,2.1f),Quaternion.Euler(0,3,0));
            }else{
                // Empty transport sled beside interrupted crosscut work, within the old worksite footprint.
                for(int z=0;z<2;z++){
                    float at=-.60f+z*1.45f;
                    Beam(wood,new Vector3(-2.4f,.06f,at),new Vector3(-1.32f,1.05f,at),.11f);
                    Beam(wood,new Vector3(-1.28f,.06f,at),new Vector3(-2.36f,1.05f,at),.11f);
                }
                Beam(wood,new Vector3(-1.84f,.44f,-.60f),new Vector3(-1.84f,.44f,.85f),.09f);
                Log(new Vector3(-1.84f,.91f,-.05f),.26f,1.85f,Quaternion.identity);
                Log(new Vector3(-1.84f,.26f,1.47f),.26f,.63f,Quaternion.Euler(0,-12,0));
                snow.Box(new Vector3(-1.84f,1.175f,-.34f),new Vector3(.21f,.045f,.75f),Quaternion.identity);
                snow.Box(new Vector3(.2f,.43f,.58f),new Vector3(.54f,.04f,.28f),Quaternion.identity);
                LoggingSawGeometry.Add(wood,iron,new Vector3(-1.84f,.89f,.90f));
            }
            // Hand winch with flanged drum, spokes, crank and a severed cable on the snow.
            var winch=new Vector3(2.2f,.64f,.2f);var axis=Quaternion.Euler(0,90,0);
            Cylinder(iron,winch,.25f,1.0f,axis);Cylinder(iron,winch+Vector3.left*.54f,.48f,.10f,axis);Cylinder(iron,winch+Vector3.right*.54f,.48f,.10f,axis);
            foreach(float x in new[]{1.62f,2.78f}){
                Beam(iron,new Vector3(x,.08f,-.35f),new Vector3(x,.66f,.2f),.13f);
                Beam(iron,new Vector3(x,.66f,.2f),new Vector3(x,.08f,.75f),.13f);
                wood.Box(new Vector3(x,.07f,.2f),new Vector3(.26f,.14f,1.42f),Quaternion.identity);
            }
            Beam(iron,new Vector3(2.85f,.64f,.2f),new Vector3(3.1f,.64f,.2f),.09f);
            Beam(iron,new Vector3(3.1f,.64f,.2f),new Vector3(3.1f,1.01f,.2f),.09f);
            Beam(iron,new Vector3(3.1f,1.01f,.2f),new Vector3(3.35f,1.01f,.2f),.09f);
            Beam(iron,winch+new Vector3(0,0,-.24f),new Vector3(2,.07f,-1.1f),.035f);
            Beam(iron,new Vector3(2,.07f,-1.1f),new Vector3(1.35f,.07f,-1.65f),.035f);
            Beam(iron,new Vector3(.35f,.12f,-2.0f),new Vector3(.80f,.07f,-2.35f),.035f);
            // Low sawn stump and broken offcuts; no new tree or harvestable resource identity.
            Cylinder(wood,new Vector3(-1.65f,.28f,-2.6f),.37f,.56f,Quaternion.Euler(90,0,0));
            Cylinder(ends,new Vector3(-1.65f,.565f,-2.6f),.31f,.015f,Quaternion.Euler(90,0,0));
            wood.Box(new Vector3(.3f,.12f,2.15f),new Vector3(1.35f,.18f,.22f),Quaternion.Euler(0,-22,7));
            Drift(snow,new Vector3(-.85f,-.04f,1.65f),.72f,.23f);
            void Log(Vector3 p,float r,float length,Quaternion q){
                Cylinder(wood,p,r,length,q);
                foreach(float side in new[]{-1f,1f})Cylinder(ends,p+q*Vector3.forward*(side*(length*.5f+.008f)),r*.81f,.012f,q);
            }
        }
        static void Shelter(AtlasMesh wood,AtlasMesh iron,AtlasMesh paint,AtlasMesh snow,int variant){
            // Narrow shelter with one missing roof panel: bench and belongings remain visible from above.
            foreach(float x in new[]{-1.5f,1.5f})foreach(float z in new[]{-.8f,.8f}){
                float h=variant==1&&x>0&&z<0?1.15f:2.08f;
                Beam(iron,new Vector3(x,0,z),new Vector3(x,h,z),.12f);
            }
            Beam(iron,new Vector3(-1.5f,2.1f,.8f),new Vector3(1.5f,2.1f,.8f),.12f);
            Beam(iron,new Vector3(-1.5f,2.1f,-.8f),new Vector3(variant==0?1.5f:.5f,2.1f,-.8f),.12f);
            for(int k=0;k<3;k++){
                float x=-1.14f+k*1.05f;
                if(k==2)continue;
                iron.Box(new Vector3(x,2.15f,variant==1?.25f:0),new Vector3(.99f,.09f,variant==1?1.5f:2.25f),Quaternion.Euler(6,0,k==0?-3:0));
                snow.Box(new Vector3(x-.05f,2.24f,.25f),new Vector3(.78f,.065f,1.35f),Quaternion.Euler(6,0,k==0?-3:0));
            }
            foreach(float x in new[]{-.9f,.9f}){
                iron.Box(new Vector3(x,.28f,.40f),new Vector3(.12f,.55f,.45f),Quaternion.identity);
                Beam(iron,new Vector3(x,.25f,.67f),new Vector3(x,1.05f,.73f),.075f);
            }
            for(int k=0;k<3;k++)wood.Box(new Vector3(0,.59f,.17f+k*.16f),new Vector3(2.5f,.11f,.13f),Quaternion.identity);
            for(int k=0;k<2;k++)wood.Box(new Vector3(k==0?-.1f:-.4f,.9f+k*.18f,.76f),new Vector3(k==0?2.5f:1.9f,.14f,.10f),Quaternion.identity);
            // Splintered back boards and empty window openings, not opaque glass boxes.
            for(int k=0;k<5;k++){
                float x=-1.3f+k*.58f,h=k==3?.48f:.85f;
                wood.Box(new Vector3(x,h*.5f,1.02f),new Vector3(.48f,h,.10f),Quaternion.identity);
            }
            Beam(iron,new Vector3(-1.5f,1.1f,1.02f),new Vector3(1.5f,1.1f,1.02f),.06f);
            Beam(iron,new Vector3(.2f,1.1f,1.02f),new Vector3(.2f,2.08f,1.02f),.06f);
            iron.Box(new Vector3(1.8f,.14f,-1.6f),new Vector3(.95f,.10f,1.55f),Quaternion.Euler(0,24,5));
            snow.Box(new Vector3(1.75f,.25f,-1.5f),new Vector3(.6f,.07f,.95f),Quaternion.Euler(0,24,5));
            // Faded sign is deliberately illegible at map scale; no invented route advice.
            var sign=new Vector3(-2.2f,1.55f,-.7f);
            Beam(iron,new Vector3(-2.2f,0,-.7f),sign+Vector3.up*.45f,.09f);
            paint.Box(sign,new Vector3(.8f,.65f,.07f),Quaternion.Euler(0,-10,-8));
            wood.Box(sign+new Vector3(.02f,-.12f,-.045f),new Vector3(.47f,.035f,.02f),Quaternion.Euler(0,-10,-8));
            // Half-open empty case near the bench, visibly abandoned rather than a treasure chest.
            var bag=new Vector3(.9f,.14f,-.65f);
            wood.Box(bag,new Vector3(.68f,.18f,.45f),Quaternion.Euler(0,12,0));
            wood.Box(bag+new Vector3(0,.24f,.26f),new Vector3(.68f,.45f,.08f),Quaternion.Euler(-18,12,0));
            Beam(iron,bag+new Vector3(-.12f,.16f,-.22f),bag+new Vector3(.12f,.16f,-.22f),.045f);
            Drift(snow,new Vector3(-.75f,-.06f,1.20f),.85f,.35f);
            Drift(snow,new Vector3(-1.35f,-.04f,-.8f),.55f,.22f);
        }
        static Material Material(string id,Color color){string path=Folder+"/"+id+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);AssetDatabase.CreateAsset(m,path);return m;}
        static void Cylinder(AtlasMesh m,Vector3 p,float r,float length,Quaternion q){
            var front=p+q*Vector3.forward*length*.5f;var back=p-q*Vector3.forward*length*.5f;
            for(int k=0;k<6;k++){float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
                var u=q*new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,0);var v=q*new Vector3(Mathf.Cos(b)*r,Mathf.Sin(b)*r,0);
                m.Quad(back+u,back+v,front+v,front+u);m.Triangle(front,front+u,front+v);m.Triangle(back,back+v,back+u);}
        }
        static void Drift(AtlasMesh m,Vector3 p,float r,float h){for(int k=0;k<6;k++){float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
            m.Triangle(p+Vector3.up*h,p+new Vector3(Mathf.Cos(b)*r,0,Mathf.Sin(b)*r),p+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r));}}
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-沿途旧作业点/"+plan.worldId;Directory.CreateDirectory(folder);
            string result=plan.worldId+"\n";
            foreach(string id in new[]{"logging-sled","rail-shelter"}){
                var t=plan.traces.First(x=>x.ruleId==id&&world.initialRegions.Any(r=>r.index==x.regionIndex));
                var focus=t.position+Vector3.up*.7f;camera.orthographic=true;camera.orthographicSize=4.7f;camera.aspect=16f/9;
                camera.transform.position=focus+Quaternion.Euler(0,t.yaw,0)*new Vector3(7,7,-10);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,Path.Combine(folder,id+"-近景.png"));
                RegionSceneCapture.Frame(camera,t.position,16);RegionSceneCapture.Capture(camera,Path.Combine(folder,id+"-沙盘.png"));
                result+=t.id+" region="+t.regionIndex+" variant="+t.variant+" total="+plan.traces.Count(x=>x.ruleId==id)+"\n";
            }
            File.WriteAllText(Path.Combine(folder,"result.txt"),result+"Actual initial-region placements; art only, original rules and hooks retained.");
        }
    }
}
