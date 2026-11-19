using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class BuriedHouseArt
    {
        public static bool OnlyHouses{get;private set;}
        const string Folder=RegionAtlasScene.Art+"/HumanTraces/BuriedHouses";
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var rule=p.traces.rules.Single(r=>r.id=="snow-buried-house");
            var wood=AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat");
            var rust=AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat");
            var dark=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/ColdInterior.mat");
            if(!dark){dark=new Material(Shader.Find("Universal Render Pipeline/Lit"));dark.SetColor("_BaseColor",new Color(.13f,.17f,.18f));AssetDatabase.CreateAsset(dark,Folder+"/ColdInterior.mat");}
            for(int v=0;v<2;v++)rule.variants[v]=Make(v,p,wood,rust,dark,rule.radius);
            EditorUtility.SetDirty(rule);AssetDatabase.SaveAssets();
            OnlyHouses=true;try{RegionAtlasScene.Build();}finally{OnlyHouses=false;}
        }
        static GameObject Make(int variant,RegionAtlasProfile p,Material wood,Material rust,Material dark,float radius){
            string path=Folder+"/BuriedHouse-"+variant+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject(variant==0?"雪埋旧屋 · 屋脊尚存":"雪埋旧屋 · 断椽");
            var timbers=new AtlasMesh();var roof=new AtlasMesh();var snow=new AtlasMesh();var masonry=new AtlasMesh();var holes=new AtlasMesh();
            try{
                // A wall and gable still identify a house; its lower storey disappears beneath hex snowbanks.
                timbers.Box(new Vector3(0,.39f,0),new Vector3(3.5f,.78f,3.5f),Quaternion.identity);
                holes.Box(new Vector3(-.55f,.53f,-1.768f),new Vector3(.72f,.90f,.025f),Quaternion.identity);
                foreach(float x in new[]{-.96f,-.14f})Beam(timbers,new Vector3(x,0,-1.81f),new Vector3(x,1.03f,-1.81f),.10f);
                Beam(timbers,new Vector3(-.96f,1.03f,-1.81f),new Vector3(-.14f,1.03f,-1.81f),.10f);
                Double(timbers,new Vector3(-1.75f,.8f,-1.75f),new Vector3(0,2.05f,-1.75f),new Vector3(1.75f,.8f,-1.75f));
                holes.Box(new Vector3(.64f,1.22f,-1.78f),new Vector3(.45f,.38f,.025f),Quaternion.identity);
                timbers.Box(new Vector3(.64f,1.22f,-1.80f),new Vector3(.055f,.40f,.06f),Quaternion.Euler(0,0,-15));
                // Whole left roof; the second version exposes the front-right rafters and dark roof space.
                Panel(roof,snow,-1.95f,0,-1.95f,1.95f,true);
                if(variant==0)Panel(roof,snow,0,1.95f,-1.95f,1.95f,true);
                else{
                    Panel(roof,snow,0,1.95f,.30f,1.95f,true);
                    for(int k=0;k<3;k++){float z=-1.65f+k*.7f;Beam(timbers,new Vector3(0,2.05f,z),new Vector3(1.83f,.83f,z+.08f),.13f);}
                    holes.Box(new Vector3(.85f,.84f,-.82f),new Vector3(1.52f,.05f,1.5f),Quaternion.identity);
                    roof.Box(new Vector3(2.15f,.38f,-.35f),new Vector3(1.2f,.09f,1.25f),Quaternion.Euler(8,30,17));
                }
                Beam(timbers,new Vector3(0,2.05f,-2),new Vector3(0,2.05f,2),.16f);
                // Open chimney mouth and two broken brick shoulders, no smoke or implied occupants.
                var chimney=new Vector3(-.85f,1.45f,.72f);
                masonry.Box(chimney,new Vector3(.52f,2.3f,.55f),Quaternion.Euler(0,0,variant==0?2:-6));
                holes.Box(new Vector3(-.9f,2.63f,.72f),new Vector3(.35f,.025f,.36f),Quaternion.identity);
                foreach(float x in new[]{-1.15f,-.64f})masonry.Box(new Vector3(x,2.65f,.72f),new Vector3(.12f,.22f,.66f),Quaternion.identity);
                masonry.Box(new Vector3(-.9f,2.64f,1),new Vector3(.48f,.20f,.12f),Quaternion.identity);
                Drift(snow,new Vector3(-1.35f,-.08f,.30f),2.38f,1.13f);
                Drift(snow,new Vector3(1.15f,-.08f,1.25f),2.22f,variant==0?1.37f:1.05f);
                Drift(snow,new Vector3(-.3f,-.08f,-2.05f),1.15f,.43f);
                Drift(snow,new Vector3(2.15f,-.08f,-1.3f),1.20f,.36f);
                Beam(timbers,new Vector3(-1.4f,.08f,-2.7f),new Vector3(-2.5f,.14f,-2.55f),.15f);
                timbers.Box(new Vector3(.8f,.16f,-2.55f),new Vector3(.58f,.21f,.30f),Quaternion.Euler(0,-25,0));
                Build(timbers,"残墙与断椽",wood);Build(roof,"旧铁皮屋顶",rust);Build(snow,"六边雪堆",p.landscape.snow);
                Build(masonry,"烟囱砖石",p.landscape.rock);Build(holes,"封闭屋内暗面",dark);
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>())foreach(var vertex in filter.sharedMesh.vertices)
                    if(new Vector2(vertex.x,vertex.z).magnitude>radius)throw new InvalidDataException("雪埋屋超出原占地");
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Build(AtlasMesh mesh,string name,Material mat){
                    var go=mesh.Build(name,root.transform,mat);if(!go)return;
                    AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh,Folder+"/"+variant+"-"+name+".asset");
                    go.GetComponent<AtlasGeneratedMeshOwner>().transient=false;Object.DestroyImmediate(go.GetComponent<AtlasGeneratedMeshOwner>());
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static float RoofY(float x)=>2.05f-Mathf.Abs(x)*.65f;
        static void Panel(AtlasMesh roof,AtlasMesh snow,float x0,float x1,float z0,float z1,bool cover){
            var a=new Vector3(x0,RoofY(x0),z0);var b=new Vector3(x0,RoofY(x0),z1);var c=new Vector3(x1,RoofY(x1),z1);var d=new Vector3(x1,RoofY(x1),z0);
            roof.Quad(a,b,c,d);roof.Quad(d,c,b,a);
            if(!cover)return;
            float inset=.15f;var aa=new Vector3(x0+inset,RoofY(x0+inset)+.09f,z0+.1f);var bb=new Vector3(x0+inset,RoofY(x0+inset)+.09f,z1-.12f);
            var cc=new Vector3(x1-inset,RoofY(x1-inset)+.09f,z1-.12f);var dd=new Vector3(x1-inset,RoofY(x1-inset)+.09f,z0+.1f);
            snow.Quad(aa,bb,cc,dd);
        }
        static void Drift(AtlasMesh mesh,Vector3 center,float radius,float height){
            var top=center+Vector3.up*height;
            for(int i=0;i<6;i++){float a=(30+i*60)*Mathf.Deg2Rad,b=(90+i*60)*Mathf.Deg2Rad;
                var u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var v=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                mesh.Triangle(top,top+v*radius*.42f,top+u*radius*.42f);
                mesh.Quad(top+u*radius*.42f,top+v*radius*.42f,center+v*radius,center+u*radius);
            }
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        static void Double(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c){m.Triangle(a,b,c);m.Triangle(c,b,a);}
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-雪埋旧屋/"+plan.worldId;Directory.CreateDirectory(folder);
            var trace=plan.traces.First(t=>t.ruleId=="snow-buried-house"&&world.initialRegions.Any(r=>r.index==t.regionIndex));
            var focus=trace.position+Vector3.up*.9f;camera.orthographic=true;camera.orthographicSize=5.7f;camera.aspect=16f/9;
            camera.transform.position=focus+Quaternion.Euler(0,trace.yaw,0)*new Vector3(7,6,-10);camera.transform.LookAt(focus);
            RegionSceneCapture.Capture(camera,Path.Combine(folder,"雪埋旧屋近景.png"));
            RegionSceneCapture.Frame(camera,trace.position,19);RegionSceneCapture.Capture(camera,Path.Combine(folder,"坡脚旧屋.png"));
            File.WriteAllText(Path.Combine(folder,"result.txt"),plan.worldId+"\n"+trace.id+" region="+trace.regionIndex+" variant="+trace.variant+
                "\nactual snow-buried houses="+plan.traces.Count(t=>t.ruleId=="snow-buried-house")+"; no new placement or rewards");
        }
    }
}
