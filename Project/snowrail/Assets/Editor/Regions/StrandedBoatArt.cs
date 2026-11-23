using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class StrandedBoatArt
    {
        const string Folder=RegionAtlasScene.Art+"/HumanTraces/StrandedBoats";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var rule=p.traces.rules.Single(r=>r.id=="stranded-boat");
            rule.variants=new[]{Make(p,rule,0),Make(p,rule,1)};
            EditorUtility.SetDirty(rule);AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(RegionAtlasProfile p,AtlasTraceRule rule,int variant){
            string stem="FishingWreck-"+variant,path=Folder+"/"+stem+".prefab";
            var found=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(found)return found;
            var root=new GameObject(variant==0?"缺舷旧渔船":"断首捕捞船");
            var hull=new AtlasMesh();var timber=new AtlasMesh();var iron=new AtlasMesh();var snow=new AtlasMesh();var paint=new AtlasMesh();
            try{
                var lean=Quaternion.Euler(0,0,variant==0?-7:-11);
                Vector3 P(float x,float y,float z)=>new Vector3(-.45f,.32f,0)+lean*new Vector3(x,y,z);
                float[] z={-2.6f,-1.8f,-.7f,.65f,1.8f,2.8f};
                float[] width={.48f,.97f,1.1f,1.05f,.7f,.025f};
                for(int i=0;i<z.Length-1;i++)foreach(float side in new[]{-1f,1f}){
                    var a=P(side*width[i]*.48f,.08f,z[i]);var b=P(side*width[i+1]*.48f,.08f,z[i+1]);
                    var c=P(side*width[i+1],.82f,z[i+1]);var d=P(side*width[i],.82f,z[i]);
                    bool broken=side>0&&(i==2||variant==1&&i==3);
                    if(!(variant==1&&i==4))Double(hull,a,b,P(side*width[i+1]*.78f,.40f,z[i+1]),P(side*width[i]*.78f,.40f,z[i]));
                    if(!broken && !(variant==1&&i==4)){
                        Double(paint,P(side*width[i]*.78f,.43f,z[i]),P(side*width[i+1]*.78f,.43f,z[i+1]),c,d);
                        Beam(timber,d,c,.085f);
                        if(i%2==0)Beam(snow,d+Vector3.up*.07f,Vector3.Lerp(d,c,.7f)+Vector3.up*.07f,.10f);
                    }else{
                        // Unequal broken ends, with empty space between: the hull is not a solid bathtub.
                        Beam(timber,d,Vector3.Lerp(d,c,.18f),.09f);
                        Beam(timber,Vector3.Lerp(d,c,.80f),c,.08f);
                    }
                    if(i>0){
                        var rib0=P(0,.12f,z[i]);
                        var rib1=P(side*width[i]*.60f,.22f,z[i]);
                        var rib2=P(side*width[i]*.95f,.82f,z[i]);
                        Beam(timber,rib0,rib1,.09f);Beam(timber,rib1,rib2,.09f);
                    }
                }
                Double(hull,P(-.48f,.82f,-2.6f),P(.48f,.82f,-2.6f),P(.23f,.08f,-2.6f),P(-.23f,.08f,-2.6f));
                for(int k=0;k<4;k++){
                    float x=-.48f+k*.30f;float length=k==2&&variant==1?1.55f:3.8f;
                    timber.Box(P(x,.18f,-.25f),new Vector3(.23f,.065f,length),lean);
                }
                Beam(timber,P(0,.05f,-2.6f),P(0,.05f,variant==0?2.8f:1.9f),.12f);
                snow.Box(P(-.14f,.26f,.5f),new Vector3(.65f,.07f,1.2f),lean);
                snow.Box(P(.3f,.27f,-1.1f),new Vector3(.22f,.08f,.6f),lean);
                // Roofless wheelhouse; the front windows are open frames, not dark painted cubes.
                foreach(float x in new[]{-.55f,.55f})foreach(float zz in new[]{-2.0f,-.85f})
                    Beam(timber,P(x,.35f,zz),P(x,zz< -1?1.75f:1.5f,zz),.105f);
                foreach(float x in new[]{-.55f,.55f}){
                    timber.Box(P(x,.72f,-1.43f),new Vector3(.10f,.65f,1.2f),lean);
                    Beam(timber,P(x,1.12f,-2),P(x,1.12f,-.85f),.07f);
                }
                timber.Box(P(0,.7f,-2),new Vector3(1.1f,.64f,.1f),lean);
                Beam(timber,P(-.55f,1.5f,-.85f),P(.55f,1.5f,-.85f),.08f);
                timber.Box(P(-.22f,1.78f,-1.6f),new Vector3(.67f,.08f,.8f),lean*Quaternion.Euler(0,0,6));
                snow.Box(P(-.28f,1.84f,-1.64f),new Vector3(.51f,.07f,.62f),lean*Quaternion.Euler(0,0,6));
                Beam(iron,P(0,.65f,-1.05f),P(.12f,1.03f,-.96f),.07f);
                // Broken fishing derrick and hanging net over the damaged side.
                Beam(iron,P(-.55f,.33f,.25f),P(-.5f,1.78f,.25f),.085f);
                Beam(iron,P(-.5f,1.78f,.25f),P(.9f,1.43f,1.05f),.075f);
                Beam(iron,P(.9f,1.43f,1.05f),P(1.15f,.45f,1.4f),.025f);
                for(int i=0;i<5;i++){
                    float t=i/4f;
                    Beam(iron,P(1.05f,.72f,.35f+t),P(1.45f,.16f,.35f+t),.018f);
                    if(i<4)Beam(iron,P(1.05f+t*.40f,.72f-t*.56f,.35f),P(1.05f+t*.40f,.72f-t*.56f,1.30f),.018f);
                }
                // Empty fish box, loose oar and fallen boards remain on the dry reserved shore.
                timber.Box(new Vector3(2.25f,.09f,.5f),new Vector3(.9f,.16f,1.05f),Quaternion.Euler(0,14,0));
                foreach(float x in new[]{1.85f,2.65f})timber.Box(new Vector3(x,.3f,.5f),new Vector3(.08f,.4f,1.05f),Quaternion.Euler(0,14,0));
                timber.Box(new Vector3(2.25f,.29f,1),new Vector3(.9f,.36f,.08f),Quaternion.Euler(0,14,0));
                snow.Box(new Vector3(2.15f,.2f,.6f),new Vector3(.4f,.04f,.6f),Quaternion.Euler(0,14,0));
                Beam(timber,new Vector3(-2.5f,.08f,-1.2f),new Vector3(-2.0f,.1f,1.65f),.055f);
                timber.Box(new Vector3(-2.05f,.12f,1.4f),new Vector3(.23f,.07f,.75f),Quaternion.Euler(0,10,0));
                foreach(int i in new[]{0,1,2})
                    timber.Box(new Vector3(.7f+i*.44f,.07f,2.75f+i*.2f),new Vector3(.17f,.10f,1.05f),Quaternion.Euler(0,50+i*13,0));
                Save(hull,"船底锈面",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat"));
                Save(timber,"空舱与骨架",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Save(iron,"断杆与残网",p.bridges.steel);Save(snow,"舱内积雪",p.landscape.snow);
                Save(paint,"剥落旧蓝漆",Paint());
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Save(AtlasMesh mesh,string name,Material material){
                    var go=mesh.Build(name,root.transform,material);var m=go.GetComponent<MeshFilter>().sharedMesh;
                    if(m.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>rule.radius||v.y<-.04f))
                        throw new InvalidDataException("废船模型超出原占地或埋入地面："+name);
                    AssetDatabase.CreateAsset(m,Folder+"/"+stem+"-"+name+".asset");
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static Material Paint(){
            string path=Folder+"/FadedHull.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",new Color(.23f,.35f,.37f));AssetDatabase.CreateAsset(m,path);return m;
        }
        static void Double(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d){m.Quad(a,b,c,d);m.Quad(d,c,b,a);}
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,(b-a).magnitude),Quaternion.LookRotation(b-a));
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera cam){
            var trace=plan.traces.Single(t=>t.ruleId=="stranded-boat");
            string folder="../../美术/地区远征-废船/"+plan.worldId;Directory.CreateDirectory(folder);
            world.persist=false;world.Initialize();cam.cullingMask&=~(1<<31);
            var roots=new List<GameObject>();
            try{
                foreach(var r in plan.regions){
                    if(world.initialRegions.Any(x=>x.index==r.index)||trace.position.x+48<r.origin.x||trace.position.x-48>r.origin.x+plan.Width||
                        trace.position.z+48<r.origin.z||trace.position.z-48>r.origin.z+plan.Depth)continue;
                    var root=new GameObject("废船临时取景 "+r.id);roots.Add(root);
                    var task=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(r.index),world.Field,root.transform);while(task.MoveNext()){}
                }
                var rootOfTrace=roots.Single(r=>r.name.EndsWith(plan.regions[trace.regionIndex].id));
                var model=rootOfTrace.transform.Find(trace.name+" ["+trace.id+"]").gameObject;
                var focus=trace.position+Vector3.up*.7f;
                RegionSceneCapture.Frame(cam,focus,23);RegionSceneCapture.Capture(cam,folder+"/废船与冰岸.png");
                cam.orthographicSize=5;cam.aspect=16f/9;
                cam.transform.position=focus+Quaternion.Euler(0,trace.yaw,0)*new Vector3(7,10,8);cam.transform.LookAt(focus);
                RegionSceneCapture.Capture(cam,folder+"/现在.png");
                model.SetActive(false);
                var old=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AtlasTraceAssets.Folder+"/stranded-boat-"+trace.variant+".prefab"));
                try{
                    old.transform.SetPositionAndRotation(trace.position,Quaternion.Euler(0,trace.yaw,0));
                    RegionSceneCapture.Capture(cam,folder+"/之前.png");
                }finally{Object.DestroyImmediate(old);model.SetActive(true);}
                if(!RegionAtlasExploration.TryCapture(world,trace.position,6,Vector2.zero,Vector2.up,1,"boat-art",0,out var area,out string error))
                    throw new InvalidDataException(error);
                var hook=AtlasTraceContext.Capture(world,area);
                if(hook.traces.Single(t=>t.id==trace.id).relatedSiteId!=trace.relatedSiteId)throw new InvalidDataException("废船失去所属渔业聚落线索");
                File.WriteAllText(folder+"/hooks.json",JsonUtility.ToJson(hook,true));
                File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+trace.id+"; variant="+trace.variant+"; region="+trace.regionIndex+
                    "; original footprint and fishing-route/shore-cache hooks retained. Static scene photos, not a voyage replay.");
            }finally{
                foreach(var root in roots){
                    foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }
                    Object.DestroyImmediate(root);
                }
            }
        }
    }
}
