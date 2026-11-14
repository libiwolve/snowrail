using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class AtlasTraceAssets
    {
        public const string Folder=RegionAtlasScene.Art+"/HumanTraces";
        public static void Ensure(RegionAtlasProfile atlas)
        {
            if(atlas.traces)return;
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var settings=AssetDatabase.LoadAssetAtPath<AtlasTraceProfile>(Folder+"/Distribution.asset");
            if(!settings){
                settings=ScriptableObject.CreateInstance<AtlasTraceProfile>();
                settings.rules=new[]{
                    Rule(atlas,"abandoned-cart","被搬空的弃车",AtlasTraceCondition.Transport,5.4f,
                        "运输中断后，货物被搬走，只剩损坏的车架和空箱。","cargo-record","missing-convoy"),
                    Rule(atlas,"snow-buried-house","雪下的屋顶",AtlasTraceCondition.SnowRunout,5.2f,
                        "陡坡脚下的旧屋被雪堆吞没，只露出屋脊、烟囱和一截门框。","buried-door","former-resident"),
                    Rule(atlas,"evacuation-camp","熄灭的撤离营地",AtlasTraceCondition.SettlementFringe,4.8f,
                        "离开聚落的人曾在这里停留，炉火已灭，帐篷撕开，行李被遗下。","evacuation-direction","camp-log"),
                    Rule(atlas,"stranded-boat","岸上的废船",AtlasTraceCondition.FishingShore,5.4f,
                        "靠近渔业聚落的岸边遗下了渔船、破网架与空鱼箱。","fishing-route","shore-cache"),
                    Rule(atlas,"silent-relay","失联的中继站",AtlasTraceCondition.ExposedRidge,4.2f,
                        "旧聚落附近的高地曾承担通讯，天线折断，电池柜空了。","frequency-note","last-transmission"),
                    Rule(atlas,"unnamed-graves","无名墓地",AtlasTraceCondition.Memorial,4.4f,
                        "聚落外围的一小片墓地已无人照料，木牌歪倒，只剩模糊的刻痕。","names-and-dates","settlement-history")
                };
                AssetDatabase.CreateAsset(settings,Folder+"/Distribution.asset");
            }
            atlas.traces=settings;EditorUtility.SetDirty(atlas);AssetDatabase.SaveAssets();
        }
        public static void InstallSecondBatch()
        {
            var atlas=RegionAtlasScene.CreateProfile();
            var additions=new[]{
                Rule(atlas,"logging-sled","林缘运材遗址",AtlasTraceCondition.ForestWorksite,4.8f,
                    "林场运输停止后，运材橇和生锈绞盘留在林缘，几根没运走的原木已经覆雪。","logging-route","work-crew-ledger"),
                Rule(atlas,"water-intake","停摆的取水泵房",AtlasTraceCondition.WaterIntake,4.6f,
                    "聚落旧取水点只剩缺顶泵房、锈管和冻结的接水槽，供水早已停止。","water-maintenance-log","supply-interruption"),
                Rule(atlas,"rail-shelter","风雪候车亭",AtlasTraceCondition.RailShelter,4.6f,
                    "旧候车亭的玻璃碎了，长凳仍在，牌板和行李箱被留在雪中。","old-stop-name","last-departure")
            };
            var current=atlas.traces.rules.ToList();
            foreach(var rule in additions)if(!current.Any(r=>r.id==rule.id))current.Add(rule);
            atlas.traces.rules=current.ToArray();EditorUtility.SetDirty(atlas.traces);AssetDatabase.SaveAssets();
            AtlasTraceReview.BuildAndReview();
        }
        static AtlasTraceRule Rule(RegionAtlasProfile atlas,string id,string label,AtlasTraceCondition condition,float radius,string story,params string[] hooks)
        {
            string path=Folder+"/"+id+".asset";var rule=AssetDatabase.LoadAssetAtPath<AtlasTraceRule>(path);if(rule)return rule;
            rule=ScriptableObject.CreateInstance<AtlasTraceRule>();rule.id=id;rule.displayName=label;rule.condition=condition;
            rule.priority=condition==AtlasTraceCondition.ExposedRidge||condition==AtlasTraceCondition.FishingShore?3:condition==AtlasTraceCondition.SnowRunout?2:0;
            rule.radius=radius;rule.scenario=story;rule.explorationHooks=hooks;rule.probability=.9f;
            rule.railDistance=new Vector2(8,100);rule.settlementDistance=new Vector2(27,160);
            if(condition==AtlasTraceCondition.Transport)rule.railDistance=new Vector2(8,35);
            if(condition==AtlasTraceCondition.SnowRunout){rule.minimumUphillRelief=4;rule.maximumSlope=1.2f;rule.settlementDistance.y=240;}
            if(condition==AtlasTraceCondition.ExposedRidge){rule.minimumAltitude=18;rule.maximumSlope=.65f;rule.railDistance.y=150;}
            if(condition==AtlasTraceCondition.FishingShore){rule.maximumWaterDistance=2;rule.settlementDistance.y=110;rule.railDistance.y=160;}
            if(condition==AtlasTraceCondition.Memorial)rule.settlementDistance.y=80;
            if(condition==AtlasTraceCondition.ForestWorksite){rule.priority=3;rule.minimumForest=.2f;rule.settlementDistance.y=180;rule.railDistance.y=130;}
            if(condition==AtlasTraceCondition.WaterIntake){rule.priority=3;rule.maximumWaterDistance=3;rule.settlementDistance=new Vector2(25,110);rule.railDistance.y=160;}
            if(condition==AtlasTraceCondition.RailShelter){rule.priority=1;rule.railDistance=new Vector2(8,24);rule.settlementDistance.y=130;}
            rule.variants=new GameObject[2];for(int v=0;v<2;v++)rule.variants[v]=Prefab(atlas,rule,v);
            AssetDatabase.CreateAsset(rule,path);return rule;
        }
        static Material Material(string id,Color color)
        {
            string path=Folder+"/"+id+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat)return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetColor("_BaseColor",color);
            AssetDatabase.CreateAsset(mat,path);return mat;
        }
        static GameObject Prefab(RegionAtlasProfile atlas,AtlasTraceRule rule,int variant)
        {
            string path=Folder+"/"+rule.id+"-"+variant+".prefab";var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject(rule.displayName);
            var wood=new AtlasMesh();var iron=new AtlasMesh();var cloth=new AtlasMesh();var snow=new AtlasMesh();var stone=new AtlasMesh();
            var timber=Material("WeatheredWood",new Color(.29f,.25f,.20f));
            var rust=Material("Rust",new Color(.34f,.19f,.12f));
            var canvas=Material("FadedCanvas",new Color(.35f,.39f,.33f));
            try{
                switch(rule.condition){
                    case AtlasTraceCondition.ForestWorksite:
                        foreach(float x in new[]{-1f,1f})wood.Box(new Vector3(x,.15f,0),new Vector3(.18f,.3f,3.6f),Quaternion.identity);
                        for(int i=0;i<4;i++)wood.Box(new Vector3(0,.37f,-1.3f+i*.85f),new Vector3(2.3f,.16f,.22f),Quaternion.identity);
                        for(int i=0;i<3;i++)Cylinder(wood,new Vector3((i-1)*.63f,.75f,0),.3f,3.1f,Quaternion.Euler(0,variant*9-4,0));
                        if(variant==1)Cylinder(wood,new Vector3(0,1.28f,.1f),.29f,2.8f,Quaternion.identity);
                        Cylinder(iron,new Vector3(2.2f,.55f,.2f),.38f,1.3f,Quaternion.Euler(0,90,0));
                        foreach(float x in new[]{1.55f,2.85f})iron.Box(new Vector3(x,.3f,.2f),new Vector3(.15f,.7f,.95f),Quaternion.identity);
                        Beam(iron,new Vector3(2.2f,.6f,.2f),new Vector3(2.1f,.12f,2.1f),.045f);
                        snow.Box(new Vector3(0,variant==1?1.57f:1.05f,.2f),new Vector3(.4f,.07f,2.4f),Quaternion.identity);break;
                    case AtlasTraceCondition.WaterIntake:
                        stone.Box(new Vector3(-1,.8f,0),new Vector3(.24f,1.6f,2.8f),Quaternion.identity);
                        stone.Box(new Vector3(0,.55f,1.3f),new Vector3(2,.95f,.25f),Quaternion.identity);
                        stone.Box(new Vector3(1,.32f,.6f),new Vector3(.24f,.65f,1.35f),Quaternion.identity);
                        wood.Box(new Vector3(-.1f,1.7f,.6f),new Vector3(2.4f,.15f,1.4f),Quaternion.Euler(0,0,9+variant*8));
                        snow.Box(new Vector3(-.1f,1.8f,.6f),new Vector3(2.3f,.07f,1.3f),Quaternion.Euler(0,0,9+variant*8));
                        Cylinder(iron,new Vector3(0,.55f,0),.3f,1.1f,Quaternion.Euler(90,0,0));
                        Beam(iron,new Vector3(0,.5f,0),new Vector3(.1f,.28f,-2.7f),.18f);
                        Cylinder(iron,new Vector3(.4f,.8f,-.2f),.35f,.08f,Quaternion.Euler(0,90,0));
                        stone.Box(new Vector3(2,.14f,-1.6f),new Vector3(1.1f,.18f,1.9f),Quaternion.identity);
                        foreach(float x in new[]{1.45f,2.55f})stone.Box(new Vector3(x,.35f,-1.6f),new Vector3(.12f,.5f,1.9f),Quaternion.identity);
                        snow.Box(new Vector3(2,.3f,-1.6f),new Vector3(.95f,.05f,1.8f),Quaternion.identity);break;
                    case AtlasTraceCondition.RailShelter:
                        foreach(float x in new[]{-1.5f,1.5f})foreach(float z in new[]{-.8f,.8f})Beam(iron,new Vector3(x,0,z),new Vector3(x,2,z),.12f);
                        iron.Box(new Vector3(0,2.05f,.1f),new Vector3(3.5f,.13f,2.4f),Quaternion.Euler(0,0,variant*6));
                        snow.Box(new Vector3(.2f,2.14f,.15f),new Vector3(2.7f,.08f,2.1f),Quaternion.Euler(0,0,variant*6));
                        wood.Box(new Vector3(0,.55f,.4f),new Vector3(2.6f,.15f,.5f),Quaternion.identity);
                        foreach(float x in new[]{-1,1})iron.Box(new Vector3(x,.28f,.4f),new Vector3(.12f,.55f,.35f),Quaternion.identity);
                        wood.Box(new Vector3(0,1.1f,.8f),new Vector3(2.7f,.6f,.1f),Quaternion.identity);
                        iron.Box(new Vector3(-1.5f,1.45f,-.8f),new Vector3(.65f,.65f,.07f),Quaternion.Euler(0,0,12));
                        wood.Box(new Vector3(2.2f,.25f,-.6f),new Vector3(.8f,.5f,.55f),Quaternion.Euler(0,28,0));
                        Beam(iron,new Vector3(2.1f,.53f,-.6f),new Vector3(2.4f,.53f,-.6f),.06f);break;
                    case AtlasTraceCondition.Transport:
                        Existing(root,"Assets/Art/WinterHumanTraces/被搬空的破推车.prefab",4.7f);
                        Crate(wood,new Vector3(2.1f,.1f,-1),variant);
                        wood.Box(new Vector3(-1,.1f,2.2f),new Vector3(.18f,.15f,1.5f),Quaternion.Euler(0,38,0));break;
                    case AtlasTraceCondition.FishingShore:
                        Existing(root,"Assets/Art/WinterHumanTraces/废弃小捕捞船.prefab",5.5f);
                        Crate(wood,new Vector3(2,.12f,1.2f),variant);
                        Beam(wood,new Vector3(-2,0,-1.8f),new Vector3(-1.7f,1.9f,-1.8f),.12f);
                        Beam(wood,new Vector3(1,0,-1.8f),new Vector3(.8f,1.5f,-1.8f),.12f);
                        Beam(wood,new Vector3(-1.7f,1.6f,-1.8f),new Vector3(.8f,1.4f,-1.8f),.08f);
                        break;
                    case AtlasTraceCondition.SnowRunout:
                        Mound(snow,new Vector3(0,-.22f,0),3.6f,.72f);
                        wood.Box(new Vector3(-.95f,.76f,0),new Vector3(2.25f,.22f,3.4f),Quaternion.Euler(0,0,29));
                        wood.Box(new Vector3(.88f,.69f,.15f),new Vector3(2.05f,.18f,2.9f),Quaternion.Euler(0,0,-33));
                        snow.Box(new Vector3(-.95f,.9f,-.1f),new Vector3(2.15f,.12f,3.15f),Quaternion.Euler(0,0,29));
                        stone.Box(new Vector3(.8f,1.2f,.9f),new Vector3(.55f,2.1f,.55f),Quaternion.Euler(0,8,variant==0?5:-9));
                        Beam(wood,new Vector3(-1.4f,0,-2.5f),new Vector3(-1.4f,.8f,-2.5f),.17f);
                        Beam(wood,new Vector3(-.1f,0,-2.5f),new Vector3(-.1f,.65f,-2.5f),.17f);
                        Beam(wood,new Vector3(-1.4f,.8f,-2.5f),new Vector3(-.1f,.65f,-2.5f),.17f);break;
                    case AtlasTraceCondition.SettlementFringe:
                        Beam(wood,new Vector3(-1.5f,0,-1),new Vector3(-1.2f,1.7f,-1),.12f);
                        Beam(wood,new Vector3(1.3f,0,-1),new Vector3(1.3f,1.7f,-1),.12f);
                        Beam(wood,new Vector3(-1.2f,1.7f,-1),new Vector3(1.3f,1.7f,-1),.1f);
                        DoubleQuad(cloth,new Vector3(-1.2f,1.7f,-1),new Vector3(1.3f,1.7f,-1),new Vector3(1.7f,.1f,.9f),new Vector3(-1.7f,.1f,.9f));
                        DoubleQuad(cloth,new Vector3(-1.2f,1.7f,-1),new Vector3(.2f,1.5f,-1),new Vector3(.5f,.05f,-2.3f),new Vector3(-1.7f,.05f,-2.3f));
                        for(int i=0;i<6;i++){float a=i*Mathf.PI/3;stone.Box(new Vector3(Mathf.Cos(a)*.55f,.12f,2+Mathf.Sin(a)*.55f),new Vector3(.35f,.22f,.25f),Quaternion.Euler(0,i*60,0));}
                        iron.Box(new Vector3(0,.1f,2),new Vector3(.55f,.12f,.5f),Quaternion.identity);
                        Crate(wood,new Vector3(2.4f,.1f,-.3f),variant);break;
                    case AtlasTraceCondition.ExposedRidge:
                        for(int i=0;i<3;i++){
                            float a=i*Mathf.PI*2/3;Beam(iron,new Vector3(Mathf.Cos(a)*.7f,0,Mathf.Sin(a)*.7f),new Vector3(.12f,2.6f,0),.12f);
                        }
                        Beam(iron,new Vector3(.12f,2.6f,0),new Vector3(1.9f,3.15f,.4f),.15f);
                        Beam(iron,new Vector3(1.2f,2.94f,-.6f),new Vector3(1.1f,2.94f,1.3f),.09f);
                        iron.Box(new Vector3(-1.6f,.65f,-.9f),new Vector3(.9f,1.3f,.7f),Quaternion.Euler(0,15,0));
                        iron.Box(new Vector3(-2,.1f,-1.6f),new Vector3(.8f,.08f,.9f),Quaternion.Euler(0,variant*35+18,0));
                        wood.Box(new Vector3(1,.2f,-2),new Vector3(1.6f,.25f,.6f),Quaternion.Euler(0,-20,0));break;
                    case AtlasTraceCondition.Memorial:
                        for(int i=0;i<3+variant;i++){
                            float x=(i%2)*1.9f-1,z=(i/2)*2.2f-1.2f;
                            Mound(snow,new Vector3(x,-.12f,z),.8f,.3f);
                            wood.Box(new Vector3(x,.53f,z+.65f),new Vector3(.42f,1.25f,.14f),Quaternion.Euler(0,i*13,9+i*7));
                            iron.Box(new Vector3(x,.82f,z+.55f),new Vector3(.26f,.18f,.025f),Quaternion.Euler(0,i*13,0));
                        }break;
                }
                if(variant==1)Mound(snow,new Vector3(-1.8f,-.14f,1.1f),1.2f,.32f);
                Build(wood,"旧木构",timber);Build(iron,"锈铁",rust);Build(cloth,"撕裂篷布",canvas);Build(snow,"六边积雪",atlas.landscape.snow);Build(stone,"石与烟囱",atlas.landscape.rock);
                var bounds=new Bounds(Vector3.zero,Vector3.zero);foreach(var renderer in root.GetComponentsInChildren<Renderer>())bounds.Encapsulate(renderer.bounds);
                if(new Vector2(Mathf.Max(Mathf.Abs(bounds.min.x),Mathf.Abs(bounds.max.x)),Mathf.Max(Mathf.Abs(bounds.min.z),Mathf.Abs(bounds.max.z))).magnitude>rule.radius)
                    throw new InvalidOperationException("痕迹模型超出配置占地："+rule.id+" "+bounds);
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Build(AtlasMesh mesh,string name,Material mat){
                    var go=mesh.Build(name,root.transform,mat);if(!go)return;
                    AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh,Folder+"/"+rule.id+"-"+variant+"-"+name+".asset");
                    Object.DestroyImmediate(go.GetComponent<AtlasGeneratedMeshOwner>());
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Existing(GameObject root,string path,float width)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!source)throw new InvalidOperationException("缺少旧痕迹模型："+path);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(source,root.transform);go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;var renderers=go.GetComponentsInChildren<Renderer>();
            var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
            float scale=width/Mathf.Max(bounds.size.x,bounds.size.z);go.transform.localScale*=scale;
            go.transform.localPosition=-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale;
        }
        static void Cylinder(AtlasMesh mesh,Vector3 center,float radius,float length,Quaternion rotation){
            var front=center+rotation*Vector3.forward*length*.5f;var back=center-rotation*Vector3.forward*length*.5f;
            for(int i=0;i<8;i++){float a=i*Mathf.PI/4,b=(i+1)*Mathf.PI/4;
                var u=rotation*new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,0);
                var v=rotation*new Vector3(Mathf.Cos(b)*radius,Mathf.Sin(b)*radius,0);
                mesh.Quad(back+u,back+v,front+v,front+u);mesh.Triangle(front,front+u,front+v);mesh.Triangle(back,back+v,back+u);
            }
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        static void Crate(AtlasMesh m,Vector3 p,int v){
            m.Box(p,new Vector3(.9f,.12f,.75f),Quaternion.Euler(0,v*27,0));
            foreach(float x in new[]{-.4f,.4f})m.Box(p+new Vector3(x,.35f,0),new Vector3(.1f,.6f,.75f),Quaternion.identity);
            m.Box(p+new Vector3(0,.35f,.32f),new Vector3(.8f,.6f,.1f),Quaternion.identity);
        }
        static void DoubleQuad(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d){m.Quad(a,b,c,d);m.Quad(d,c,b,a);}
        static void Mound(AtlasMesh m,Vector3 p,float radius,float height){
            for(int i=0;i<6;i++){float a=i*Mathf.PI/3,b=(i+1)*Mathf.PI/3;
                m.Triangle(p+Vector3.up*height,p+new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius),p+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));}
        }
    }
}
