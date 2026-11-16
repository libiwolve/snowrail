using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class RelayRuinArt
    {
        const string Folder=RegionAtlasScene.Art+"/HumanTraces/RelayRuins";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var rule=p.traces.rules.Single(r=>r.id=="silent-relay");
            rule.variants=new[]{Make(p,rule,0),Make(p,rule,1)};
            EditorUtility.SetDirty(rule);AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(RegionAtlasProfile p,AtlasTraceRule rule,int variant){
            string stem="BrokenRelay-"+variant,path=Folder+"/"+stem+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject(variant==0?"失联高地 · 残缺碟天线":"失联高地 · 倒伏天线");
            var steel=new AtlasMesh();var rust=new AtlasMesh();var panel=new AtlasMesh();var snow=new AtlasMesh();var stone=new AtlasMesh();
            try{
                float[] angles={30,150,270};float height=variant==0?3.7f:2.6f;
                Vector3 Leg(int i,float y){
                    float radius=Mathf.Lerp(.85f,.27f,y/height),a=angles[i]*Mathf.Deg2Rad;
                    return new Vector3(radius*Mathf.Cos(a)-.3f,y,radius*Mathf.Sin(a));
                }
                for(int i=0;i<3;i++){
                    stone.Box(Leg(i,0)+Vector3.up*.12f,new Vector3(.48f,.24f,.48f),Quaternion.Euler(0,angles[i],0));
                    snow.Box(Leg(i,0)+Vector3.up*.25f,new Vector3(.38f,.035f,.35f),Quaternion.Euler(0,angles[i],0));
                    Beam(steel,Leg(i,.24f),Leg(i,height),.10f);
                    for(int j=0;j<3;j++){
                        float y0=.35f+j*(height-.5f)/3,y1=.35f+(j+1)*(height-.5f)/3;
                        Beam(steel,Leg(i,y0),Leg((i+1)%3,y1),.055f);
                        Beam(steel,Leg(i,y1),Leg((i+1)%3,y1),.055f);
                    }
                }
                // Ladder and broken upper mast: useful silhouette at ordinary sandbox scale.
                foreach(float x in new[]{-.56f,-.15f})Beam(rust,new Vector3(x,.22f,.75f),new Vector3(x,height-.15f,.37f),.045f);
                for(int i=0;i<9;i++){
                    float t=i/9f;
                    Beam(rust,new Vector3(-.56f,.4f+t*(height-.6f),.73f-t*.33f),new Vector3(-.15f,.4f+t*(height-.6f),.73f-t*.33f),.045f);
                }
                Beam(rust,new Vector3(-.3f,height,0),new Vector3(.60f,height+.55f,-.12f),.12f);
                Beam(rust,new Vector3(.50f,height+.48f,-.12f),new Vector3(.9f,height+.41f,.6f),.055f);
                Vector3 dish=variant==0?new Vector3(.12f,2.65f,.55f):new Vector3(1.45f,.63f,.75f);
                var rotation=variant==0?Quaternion.Euler(-24,20,-9):Quaternion.Euler(-68,-20,16);
                const int sides=12;const float radius=.92f;
                Vector3 V(float r,float a){
                    float rad=a*Mathf.Deg2Rad;
                    return dish+rotation*new Vector3(r*Mathf.Cos(rad),r*Mathf.Sin(rad),.32f*(r/radius)*(r/radius));
                }
                // A faceted shallow bowl with two missing sectors, not a solid round sign.
                for(int i=0;i<sides;i++){
                    if(i==(variant==0?1:7)||i==(variant==0?2:8))continue;
                    float a=i*360f/sides,b=(i+1)*360f/sides;
                    Double(panel,V(0,0),V(radius*.48f,a),V(radius*.48f,b));
                    Quad(panel,V(radius*.48f,a),V(radius,a),V(radius,b),V(radius*.48f,b));
                    Beam(steel,V(radius,a),V(radius,b),.045f);
                    Beam(rust,V(0,0)-rotation*Vector3.forward*.07f,V(radius,a)-rotation*Vector3.forward*.07f,.03f);
                }
                var feed=dish+rotation*Vector3.forward*.85f;
                foreach(float a in new[]{90f,210f,330f})Beam(steel,V(radius*.86f,a),feed,.035f);
                steel.Box(feed,new Vector3(.16f,.12f,.15f),rotation);
                Beam(steel,new Vector3(-.3f,1.9f,0),dish-rotation*Vector3.forward*.1f,.10f);
                // Open equipment cabinet: empty trays visible through its missing front.
                var cabinet=new Vector3(-1.8f,0,-.9f);
                foreach(float x in new[]{-.49f,.49f})panel.Box(cabinet+new Vector3(x,.74f,0),new Vector3(.07f,1.45f,.68f),Quaternion.identity);
                panel.Box(cabinet+new Vector3(0,.75f,-.31f),new Vector3(.98f,1.44f,.06f),Quaternion.identity);
                for(int i=0;i<3;i++)steel.Box(cabinet+new Vector3(0,.15f+i*.44f,0),new Vector3(.9f,.045f,.61f),Quaternion.identity);
                panel.Box(cabinet+new Vector3(0,1.49f,0),new Vector3(1.05f,.08f,.75f),Quaternion.identity);
                snow.Box(cabinet+new Vector3(-.09f,1.56f,.03f),new Vector3(.81f,.06f,.63f),Quaternion.identity);
                panel.Box(cabinet+new Vector3(.90f,.70f,.66f),new Vector3(.89f,1.18f,.06f),Quaternion.Euler(8,-55,-8));
                snow.Box(cabinet+new Vector3(.90f,1.32f,.66f),new Vector3(.66f,.04f,.06f),Quaternion.Euler(8,-55,-8));
                // Snapped feed cable and a fallen antenna boom.
                Beam(rust,new Vector3(-.30f,1.95f,0),new Vector3(-.9f,.32f,-.45f),.035f);
                Beam(rust,new Vector3(-.9f,.32f,-.45f),new Vector3(-1.1f,.08f,-.7f),.035f);
                Beam(rust,new Vector3(-1.45f,.08f,-.4f),new Vector3(-1.9f,.08f,.25f),.035f);
                Beam(steel,new Vector3(.65f,.13f,-2),new Vector3(2.8f,.17f,-1.50f),.08f);
                for(int i=0;i<4;i++){
                    var c=Vector3.Lerp(new Vector3(.65f,.13f,-2),new Vector3(2.8f,.17f,-1.5f),i/4f);
                    Beam(steel,c+new Vector3(0,0,-.35f),c+new Vector3(0,0,.35f),.04f);
                }
                snow.Box(new Vector3(1.5f,.22f,-1.8f),new Vector3(.73f,.06f,.17f),Quaternion.Euler(0,-13,0));
                Save(steel,"残留塔架",p.bridges.steel);
                Save(rust,"锈蚀支撑与断线",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat"));
                Save(panel,"缺口碟面与空柜",Panel());
                Save(stone,"六边坡上旧基座",p.landscape.rock);Save(snow,"少量残雪",p.landscape.snow);
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Save(AtlasMesh m,string name,Material material){
                    var go=m.Build(name,root.transform,material);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>rule.radius||v.y<-.04f))
                        throw new InvalidDataException("中继站超出原占地："+name);
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+stem+"-"+name+".asset");
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static Material Panel(){
            string path=Folder+"/WeatheredMetal.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",new Color(.47f,.50f,.48f));AssetDatabase.CreateAsset(m,path);return m;
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(b-a).magnitude),Quaternion.LookRotation(b-a));
        static void Double(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c){m.Triangle(a,b,c);m.Triangle(c,b,a);}
        static void Quad(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d){Double(m,a,b,c);Double(m,a,c,d);}
        public static void Current(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera cam){
            var traces=plan.traces.Where(t=>t.ruleId=="silent-relay").ToArray();
            var trace=traces.First(t=>world.initialRegions.Any(r=>r.index==t.regionIndex));
            string folder="../../美术/地区远征-失联中继站/"+plan.worldId;Directory.CreateDirectory(folder);
            world.persist=false;world.Initialize();cam.cullingMask&=~(1<<31);
            var temporary=new System.Collections.Generic.List<GameObject>();
            try{
            foreach(var region in plan.regions){
                if(world.initialRegions.Any(r=>r.index==region.index)||trace.position.x+50<region.origin.x||
                    trace.position.x-50>region.origin.x+plan.Width||trace.position.z+50<region.origin.z||
                    trace.position.z-50>region.origin.z+plan.Depth)continue;
                var root=new GameObject("中继站相邻地区取景 "+region.id);temporary.Add(root);
                var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(region.index),world.Field,root.transform);
                while(build.MoveNext()){}
            }
            var block=world.initialRegions.Single(r=>r.index==trace.regionIndex);
            var model=block.visual.transform.Find(trace.name+" ["+trace.id+"]").gameObject;
            var focus=trace.position+Vector3.up*1.5f;
            RegionSceneCapture.Frame(cam,focus,23);RegionSceneCapture.Capture(cam,folder+"/高地中继站.png");
            cam.orthographicSize=4.2f;cam.aspect=16f/9;
            cam.transform.position=focus+Quaternion.Euler(0,trace.yaw,0)*new Vector3(6,5,9);cam.transform.LookAt(focus);
            RegionSceneCapture.Capture(cam,folder+"/现在.png");model.SetActive(false);
            var old=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AtlasTraceAssets.Folder+"/silent-relay-"+trace.variant+".prefab"));
            try{old.transform.SetPositionAndRotation(trace.position,Quaternion.Euler(0,trace.yaw,0));
                RegionSceneCapture.Capture(cam,folder+"/之前.png");
            }finally{Object.DestroyImmediate(old);model.SetActive(true);}
            world.persist=false;world.Initialize();
            foreach(var t in traces){
                int width=plan.regionColumns*plan.cellColumns;
                foreach(int id in t.footprintCells){
                    var cell=world.LoadFacts(t.regionIndex).cells[id/width%plan.cellRows*plan.cellColumns+id%width%plan.cellColumns];
                    if(cell.water||cell.tree||cell.traceId!=t.id)throw new InvalidDataException("中继站原占地不一致");
                }
                if(!RegionAtlasExploration.TryCapture(world,t.position,5,Vector2.zero,Vector2.up,1,"relay-art",0,out var ctx,out string error))
                    throw new InvalidDataException(error);
                var extra=AtlasTraceContext.Capture(world,ctx);
                if(extra.traces.Single(x=>x.id==t.id).relatedSiteId!=t.relatedSiteId)throw new InvalidDataException("中继站地点关系丢失");
                File.WriteAllText(folder+"/"+t.id+"-hooks.json",JsonUtility.ToJson(extra,true));
            }
            File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+string.Join("\n",traces.Select(t=>t.id+" region="+t.regionIndex+" variant="+t.variant))+
                "\nPASS model bounds, existing dry/treeless footprint, trace handoff. Photos use the actual initial-region instance; no route replay.");
            }finally{
                foreach(var root in temporary){
                    foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }
                    Object.DestroyImmediate(root);
                }
            }
        }
    }
}
