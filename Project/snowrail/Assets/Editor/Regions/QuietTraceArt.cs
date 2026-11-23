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
    public static class QuietTraceArt
    {
        const string Folder=RegionAtlasScene.Art+"/HumanTraces/QuietRemains";
        static readonly string[] Rules={"abandoned-cart","unnamed-graves"};
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            foreach(string id in Rules){
                var rule=profile.traces.rules.Single(r=>r.id==id);
                rule.variants=new[]{Make(profile,rule,0),Make(profile,rule,1)};
                EditorUtility.SetDirty(rule);
            }
            AssetDatabase.SaveAssets();Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(RegionAtlasProfile p,AtlasTraceRule rule,int variant){
            string stem=rule.id+"-"+variant,path=Folder+"/"+stem+".prefab";
            var found=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(found)return found;
            var root=new GameObject(rule.displayName+" · 旧损"+variant);
            var wood=new AtlasMesh();var iron=new AtlasMesh();var snow=new AtlasMesh();var stone=new AtlasMesh();var marks=new AtlasMesh();
            try{
                if(rule.id=="abandoned-cart")Cart(wood,iron,snow,variant);else Graves(wood,iron,snow,stone,marks,variant);
                Save(wood,"旧木与残架",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Save(iron,"锈铁",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat"));
                Save(snow,"覆雪",p.landscape.snow);Save(stone,"旧石",p.scenery.exposedRock);Save(marks,"模糊刻痕",p.bridges.steel);
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Save(AtlasMesh m,string name,Material mat){
                    var go=m.Build(name,root.transform,mat);if(!go)return;
                    var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>rule.radius||v.y<-.045f))
                        throw new InvalidDataException(stem+" 模型超出原占地："+name);
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+stem+"-"+name+".asset");
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Cart(AtlasMesh wood,AtlasMesh iron,AtlasMesh snow,int variant){
            var lean=Quaternion.Euler(0,0,variant==0?-9:7);
            Vector3 P(float x,float y,float z)=>new Vector3(0,variant==0?.70f:.94f,0)+lean*new Vector3(x,y,z);
            foreach(float x in new[]{-.68f,.68f}){
                Beam(wood,P(x,-.10f,-1.65f),P(x,-.10f,1.55f),.18f);
                Beam(wood,P(x,-.08f,1.45f),P(x*.8f,-.39f,3.20f),.12f);
            }
            for(int i=0;i<7;i++){
                if(i==4)continue;
                wood.Box(P(0,.04f,-1.4f+i*.45f),new Vector3(1.8f,.12f,.34f),lean);
            }
            foreach(float x in new[]{-.98f,.98f})foreach(float z in new[]{-1.3f,1.3f})
                Beam(wood,P(x,.05f,z),P(x,x<0?.78f:.44f,z),.10f);
            for(int i=0;i<3;i++){
                float y=.24f+i*.22f;
                wood.Box(P(-1,y,i==2?-.3f:0),new Vector3(.10f,.16f,i==2?2.05f:2.75f),lean);
                if(i<2)wood.Box(P(1,y,-.77f),new Vector3(.10f,.16f,1.20f),lean);
            }
            wood.Box(P(0,.27f,-1.45f),new Vector3(1.9f,.38f,.10f),lean);
            Beam(iron,P(-1.2f,-.12f,-.2f),P(1.24f,-.12f,-.2f),.13f);
            Wheel(P(-1.24f,-.05f,-.2f),lean*Quaternion.Euler(0,90,0),false);
            // One detached wheel lies beside the broken axle rather than propping the load up.
            Wheel(new Vector3(2.15f,.16f,.15f),Quaternion.Euler(82,0,10),true);
            snow.Box(P(-.35f,.13f,.45f),new Vector3(.64f,.06f,1.16f),lean);
            snow.Box(P(-1,.91f,-.36f),new Vector3(.12f,.06f,1.45f),lean);
            wood.Box(new Vector3(1.8f,.08f,1.8f),new Vector3(.24f,.13f,1.5f),Quaternion.Euler(0,-30,0));
            wood.Box(new Vector3(-1.75f,.08f,1.9f),new Vector3(.17f,.12f,.85f),Quaternion.Euler(0,24,0));
            // A broken empty crate; no closed reward chest.
            var crate=new Vector3(-2.1f,.10f,-1.5f);
            wood.Box(crate,new Vector3(.84f,.14f,.82f),Quaternion.Euler(0,-12,0));
            foreach(float x in new[]{-.42f,.42f})wood.Box(crate+new Vector3(x,.24f,0),new Vector3(.07f,.45f,.82f),Quaternion.Euler(0,-12,0));
            wood.Box(crate+new Vector3(0,.24f,-.40f),new Vector3(.84f,.45f,.08f),Quaternion.Euler(0,-12,0));
            snow.Box(crate+new Vector3(-.12f,.1f,.08f),new Vector3(.40f,.05f,.55f),Quaternion.Euler(0,-12,0));
            Beam(iron,P(.2f,.14f,1.1f),P(.5f,.15f,1.4f),.02f);
            Beam(iron,P(.5f,.15f,1.4f),new Vector3(.9f,.1f,2.1f),.02f);
            void Wheel(Vector3 center,Quaternion turn,bool broken){
                const int segments=12;const float radius=.62f;
                Vector3 V(float r,float a)=>center+turn*new Vector3(r*Mathf.Cos(a),r*Mathf.Sin(a),0);
                for(int k=0;k<segments;k++){
                    if(broken&&(k==1||k==2))continue;
                    float a=k*Mathf.PI*2/segments,b=(k+1)*Mathf.PI*2/segments;
                    Beam(iron,V(radius,a),V(radius,b),.065f);
                    if(k%2==0)Beam(wood,center,V(radius-.02f,a),.065f);
                }
                iron.Box(center,new Vector3(.18f,.18f,.20f),turn);
            }
        }
        static void Graves(AtlasMesh wood,AtlasMesh iron,AtlasMesh snow,AtlasMesh stone,AtlasMesh marks,int variant){
            for(int i=0;i<3+variant;i++){
                float x=i%2==0?-1.20f:1.1f,z=i/2*2.15f-1.10f;
                var center=new Vector3(x,0,z);
                Drift(snow,center,new Vector2(.64f,.91f),.19f+i*.025f);
                float yaw=-8+i*8,lean=i==2?23:6+i*3;
                var q=Quaternion.Euler(0,yaw,lean);
                var p=center+new Vector3(.05f,.66f,.68f);
                if(i==3){
                    // A fallen marker, partly swallowed by the last drift.
                    wood.Box(center+new Vector3(.38f,.12f,.40f),new Vector3(.39f,.10f,1.02f),Quaternion.Euler(0,31,0));
                    snow.Box(center+new Vector3(.4f,.21f,.4f),new Vector3(.3f,.05f,.55f),Quaternion.Euler(0,31,0));
                }else{
                    var size=new Vector3(i==1?.47f:.32f,1.12f,.13f);
                    (i==1?stone:wood).Box(p,size,q);
                    for(int k=0;k<3;k++){
                        var a=p+q*new Vector3(-.09f,.23f-k*.1f,.071f);
                        marks.Box(a,new Vector3(k==2?.075f:.18f,.018f,.012f),q);
                    }
                    snow.Box(p+q*new Vector3(-.02f,.58f,0),new Vector3(size.x*.8f,.055f,.16f),q);
                }
                // A few old boundary stones are visible under the snow, not a uniform ring.
                for(int k=0;k<3;k++){
                    float angle=(45+k*110+i*13)*Mathf.Deg2Rad;
                    stone.Box(center+new Vector3(Mathf.Cos(angle)*.56f,.07f,Mathf.Sin(angle)*.79f),
                        new Vector3(.21f,.13f,.20f),Quaternion.Euler(0,30+k*60,0));
                }
            }
            foreach(float x in new[]{-2.25f,2.25f}){
                Beam(wood,new Vector3(x,.04f,-1.8f),new Vector3(x+.08f,.70f,-1.8f),.095f);
                Beam(wood,new Vector3(x,.07f,2.1f),new Vector3(x-.12f,.56f,2.1f),.085f);
            }
            Beam(wood,new Vector3(-2.25f,.45f,-1.8f),new Vector3(-2.2f,.36f,-.35f),.075f);
            Beam(wood,new Vector3(2.25f,.38f,2.1f),new Vector3(2.2f,.25f,.7f),.07f);
            Beam(wood,new Vector3(-1.85f,.09f,2.3f),new Vector3(-.35f,.08f,2.65f),.09f);
            // An old empty candle hood, without a flame or usable item promise.
            iron.Box(new Vector3(.1f,.12f,-2.1f),new Vector3(.18f,.24f,.17f),Quaternion.Euler(0,15,9));
            snow.Box(new Vector3(.1f,.25f,-2.1f),new Vector3(.19f,.035f,.17f),Quaternion.Euler(0,15,9));
        }
        static void Drift(AtlasMesh m,Vector3 p,Vector2 radius,float height){
            var top=p+Vector3.up*height;
            for(int i=0;i<6;i++){
                float a=(30+i*60)*Mathf.Deg2Rad,b=(30+(i+1)*60)*Mathf.Deg2Rad;
                var x=p+new Vector3(radius.x*Mathf.Cos(a),.02f,radius.y*Mathf.Sin(a));
                var y=p+new Vector3(radius.x*Mathf.Cos(b),.02f,radius.y*Mathf.Sin(b));
                m.Triangle(top,y,x);
            }
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(b-a).magnitude),Quaternion.LookRotation(b-a));
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-弃车与墓地/"+plan.worldId;Directory.CreateDirectory(folder);
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            var temp=new Dictionary<int,GameObject>();
            try{
                foreach(string id in Rules){
                    var trace=plan.traces.First(t=>t.ruleId==id&&world.initialRegions.Any(r=>r.index==t.regionIndex));
                    foreach(var r in plan.regions){
                        if(world.initialRegions.Any(i=>i.index==r.index)||temp.ContainsKey(r.index)||
                            trace.position.x+48<r.origin.x||trace.position.x-48>r.origin.x+plan.Width||
                            trace.position.z+48<r.origin.z||trace.position.z-48>r.origin.z+plan.Depth)continue;
                        var root=new GameObject("沿途残迹相邻取景 "+r.id);temp.Add(r.index,root);
                        var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(r.index),world.Field,root.transform);
                        while(build.MoveNext()){}
                    }
                    var block=world.initialRegions.Single(r=>r.index==trace.regionIndex);
                    var model=block.visual.transform.Find(trace.name+" ["+trace.id+"]").gameObject;
                    var focus=trace.position+Vector3.up*.5f;
                    RegionSceneCapture.Frame(camera,focus,23);RegionSceneCapture.Capture(camera,folder+"/"+id+"-荒野.png");
                    camera.orthographicSize=4.4f;camera.aspect=16f/9;
                    camera.transform.position=focus+Quaternion.Euler(0,trace.yaw,0)*new Vector3(7,9,7);camera.transform.LookAt(focus);
                    RegionSceneCapture.Capture(camera,folder+"/"+id+"-现在.png");
                    model.SetActive(false);
                    var old=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AtlasTraceAssets.Folder+"/"+id+"-"+trace.variant+".prefab"));
                    try{old.transform.SetPositionAndRotation(trace.position,Quaternion.Euler(0,trace.yaw,0));
                        RegionSceneCapture.Capture(camera,folder+"/"+id+"-之前.png");
                    }finally{Object.DestroyImmediate(old);model.SetActive(true);}
                }
                foreach(var t in plan.traces.Where(t=>Rules.Contains(t.ruleId))){
                    int width=plan.cellColumns*plan.regionColumns;
                    foreach(int cell in t.footprintCells){
                        var f=world.LoadFacts(t.regionIndex).cells[cell/width%plan.cellRows*plan.cellColumns+cell%width%plan.cellColumns];
                        if(f.water||f.tree||f.traceId!=t.id)throw new InvalidDataException("旧痕迹占地改变："+t.id);
                    }
                    if(!RegionAtlasExploration.TryCapture(world,t.position,5,Vector2.zero,Vector2.up,1,"quiet-trace-art",0,out var ctx,out string error))
                        throw new InvalidDataException(error);
                    var extra=AtlasTraceContext.Capture(world,ctx);
                    if(extra.traces.Single(x=>x.id==t.id).relatedSiteId!=t.relatedSiteId)throw new InvalidDataException("痕迹归属丢失");
                    File.WriteAllText(folder+"/"+t.id+"-hooks.json",JsonUtility.ToJson(extra,true));
                }
                File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+string.Join("\n",plan.traces.Where(t=>Rules.Contains(t.ruleId))
                    .Select(t=>t.id+" region="+t.regionIndex+" variant="+t.variant))+"\nPASS original dry/treeless footprint, model extents and trace handoff. Static scene captures; no route replay.");
            }finally{
                foreach(var root in temp.Values){
                    foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }
                    Object.DestroyImmediate(root);
                }
            }
        }
    }
}
