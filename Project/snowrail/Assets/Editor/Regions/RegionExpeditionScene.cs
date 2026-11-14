using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Regions;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class RegionExpeditionScene
    {
        public const string Art="Assets/Art/RegionExpeditionV02";
        public const string Local="Assets/LocalRegionExpeditionV02";
        public const string Output="../../美术/地区远征第二版-2026-11-14";
        public const string ProfilePath=Art+"/TwoRegions.asset";
        [MenuItem("Snowrail/地区远征第二版/打开双地区沙盘")]
        public static void Open()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行再打开地区沙盘。");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(Local+"/latest.txt")){EditorSceneManager.OpenScene(File.ReadAllText(Local+"/latest.txt"));return;}
            Build();
        }
        [MenuItem("Snowrail/地区远征第二版/选择地区与行车配置")]
        public static void SelectProfile(){Selection.activeObject=CreateProfile();}
        [MenuItem("Snowrail/地区远征第二版/按当前配方生成新版本")]
        public static void Build()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var profile=CreateProfile();
            using(var lease=new PcgGenerationAssetLease(profile))BuildRetained(profile);
        }
        static void BuildRetained(RegionExpeditionProfile profile)
        {
            profile.Validate();
            var generator=new RegionExpeditionGenerator(profile);var plan=generator.Generate();
            string document=JsonUtility.ToJson(plan);
            // Hash saved inputs directly; the AssetDatabase dependency hash may still be stale after a recipe edit.
            string input=document+File.ReadAllText(ProfilePath);
            foreach(var site in new[]{profile.departure,profile.timberTown,profile.miningTown,profile.destination})input+=File.ReadAllText(AssetDatabase.GetAssetPath(site));
            string hash;using(var sha=System.Security.Cryptography.SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(input))).Replace("-","").Substring(0,12);
            string id="v"+plan.version+"-"+profile.seed+"-"+hash;
            string folder=Local+"/"+id;
            if(File.Exists(folder+"/RegionJourney.unity")){EditorSceneManager.OpenScene(folder+"/RegionJourney.unity");CaptureSaved();return;}
            if(Directory.Exists(folder))folder+="-"+DateTime.Now.ToString("HHmmss");
            Directory.CreateDirectory(folder);Directory.CreateDirectory(folder+"/Meshes");Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            File.WriteAllText(folder+"/World.json",document);AssetDatabase.ImportAsset(folder+"/World.json");
            string curveRelative="RegionExpeditions/"+id+".json";
            WriteCurves(plan,curveRelative);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("[PCG] 地区远征第二版");var world=root.AddComponent<RegionExpeditionWorld>();world.profile=profile;world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(folder+"/World.json");world.worldId=id;world.curveFile=curveRelative;
            var terrain=new GameObject("[Generated] 两个标准地区").transform;terrain.SetParent(root.transform,false);
            RegionSceneGeometry.Terrain(plan,profile,terrain,folder+"/Meshes");
            RegionSceneGeometry.Rails(plan,profile,terrain,folder+"/Meshes");
            RegionSceneGeometry.Sites(plan,profile,terrain);
            int trees=RegionSceneGeometry.Forest(plan,profile,terrain,folder+"/Meshes");
            var baseMesh=new RegionMesh();baseMesh.Box(new Vector3(profile.Width,-1.8f,profile.Depth*.5f),new Vector3(profile.Width*2+8,1.5f,profile.Depth+8),Quaternion.identity);
            baseMesh.Save("木制沙盘底座",root.transform,profile.timber,folder+"/Meshes/Base.asset");
            var journey=new GameObject("列车 · 复用现有运动").AddComponent<RegionJourneyAdapter>();journey.transform.SetParent(root.transform,false);journey.world=world;
            journey.cars=CreateCars(journey.transform,profile,folder);
            var camera=new GameObject("沙盘相机").AddComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.farClipPlane=2000;camera.backgroundColor=new Color(.64f,.72f,.77f);camera.clearFlags=CameraClearFlags.SolidColor;
            var window=new GameObject("同世界车窗").AddComponent<Camera>();window.rect=new Rect(.73f,.02f,.26f,.27f);window.depth=1;window.farClipPlane=500;window.nearClipPlane=.03f;window.fieldOfView=65;window.backgroundColor=camera.backgroundColor;window.clearFlags=CameraClearFlags.SolidColor;
            var view=camera.gameObject.AddComponent<RegionJourneyView>();view.journey=journey;view.mapCamera=camera;view.windowCamera=window;
            var light=new GameObject("工作日光").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.05f;light.shadows=LightShadows.Soft;light.transform.rotation=Quaternion.Euler(48,-35,0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.63f,.70f,.76f);RenderSettings.fog=false;
            Frame(camera,new Vector3(profile.Width,4,profile.Depth*.5f),Mathf.Max(profile.Depth*.57f,profile.Width/(16f/9))*1.08f);
            var first=new TrainRailSpline(plan.Route(true),1,1,0,0,0);
            for(int i=0;i<journey.cars.Length;i++){first.Sample(7-i*journey.spacing,out var p,out var t);journey.cars[i].SetPositionAndRotation(p+Vector3.up*RailCurveContract.RailTopOffset,Quaternion.LookRotation(t));}
            window.transform.position=journey.cars[0].position+Vector3.up*.85f;window.transform.rotation=journey.cars[0].rotation;
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),folder+"/RegionJourney.unity");
            File.WriteAllText(Local+"/latest.txt",folder+"/RegionJourney.unity");
            File.WriteAllText(Path.Combine(Output,"build.txt"),$"Scene={folder}/RegionJourney.unity\nWorld={id}\nCells={plan.columns*plan.rows*2}\nTrees={trees}\nSites={plan.sites.Length}\nEdges={plan.edges.Length}\n");
            CaptureSaved();
            Debug.Log("地区第二版已保存："+folder+"/RegionJourney.unity");
        }
        public static void CaptureSaved()
        {
            if(!Object.FindObjectOfType<RegionExpeditionWorld>())EditorSceneManager.OpenScene(File.ReadAllText(Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionExpeditionWorld>();var profile=world.profile;var plan=world.Plan;var camera=Camera.main;
            RegionExpeditionReview.Validate(plan,profile);
            Capture(camera,Path.Combine(Output,"01-双地区全图.png"));
            Frame(camera,plan.sites[1].position,18);Capture(camera,Path.Combine(Output,"02-微缩林材镇.png"));
            Frame(camera,new Vector3(profile.Width,2,profile.Depth*.77f),24);Capture(camera,Path.Combine(Output,"03-跨区林带与铁路.png"));
            Frame(camera,new Vector3(profile.Width*.32f,2,profile.Depth*.5f),22);Capture(camera,Path.Combine(Output,"04-路线岔口.png"));
            Frame(camera,new Vector3(profile.Width,4,profile.Depth*.5f),Mathf.Max(profile.Depth*.57f,profile.Width/(16f/9))*1.08f);
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }
        internal static void Frame(Camera c,Vector3 focus,float size){c.orthographic=true;c.orthographicSize=size;c.aspect=16f/9;c.transform.position=focus+new Vector3(0,1.5f,-1).normalized*size*3;c.transform.LookAt(focus);}
        internal static void Capture(Camera c,string path)
        {
            var rt=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32);var previous=c.targetTexture;var active=RenderTexture.active;var rectangle=c.rect;
            try{c.rect=new Rect(0,0,1,1);c.targetTexture=rt;c.Render();RenderTexture.active=rt;var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());Object.DestroyImmediate(image);}
            finally{c.targetTexture=previous;c.rect=rectangle;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);}
        }
        static Transform[] CreateCars(Transform parent,RegionExpeditionProfile p,string folder)
        {
            var cars=new Transform[3];var bodyMat=Material(Art+"/TrainBody.mat",new Color(.24f,.31f,.34f));
            for(int i=0;i<3;i++){
                var car=new GameObject(i==0?"头车":"车厢 "+i).transform;car.SetParent(parent,false);cars[i]=car;
                var body=new RegionMesh();body.Box(new Vector3(0,.43f,0),new Vector3(.68f,.65f,1.45f),Quaternion.identity);body.Save("Body",car,bodyMat,folder+"/Meshes/Car"+i+".asset");
                var roof=new RegionMesh();roof.Box(new Vector3(0,.79f,0),new Vector3(.72f,.08f,1.5f),Quaternion.identity);roof.Save("覆雪车顶",car,p.snow,folder+"/Meshes/Roof"+i+".asset");
                foreach(float z in new[]{-.6f,.6f}){var bogie=new GameObject(z<0?"Bogie_R":"Bogie_F").transform;bogie.SetParent(car,false);bogie.localPosition=new Vector3(0,0,z);}
            }
            return cars;
        }
        internal static void WriteCurves(RegionExpeditionPlan plan,string file)
        {
            var curves=new RailCurve[4];int index=0;
            foreach(bool north in new[]{true,false})foreach(bool reverse in new[]{false,true}){
                var points=plan.Route(north);if(reverse)Array.Reverse(points);var spline=new TrainRailSpline(points,1,1,0,0,0);var flat=new float[points.Length*3];var tangents=new float[points.Length*2];
                for(int i=0;i<points.Length;i++){flat[3*i]=points[i].x;flat[3*i+1]=points[i].y;flat[3*i+2]=points[i].z;
                    var tangent=(points[Mathf.Min(points.Length-1,i+1)]-points[Mathf.Max(0,i-1)]).normalized;tangents[i*2]=tangent.x;tangents[i*2+1]=tangent.z;}
                curves[index++]=new RailCurve{pathId=(north?"north":"south")+(reverse?"-return":"-out"),p=flat,t=tangents,length=spline.Length,step=spline.Length/(points.Length-1)};
            }
            var doc=new RailCurveFile{schemaVersion=2,map="region-expedition-v2",cols=plan.columns*2,rows=plan.rows,cellW=plan.radius*Mathf.Sqrt(3),rootOffset=new float[3],railTopOffset=RailCurveContract.RailTopOffset,step=.8f,blend=1,curves=curves,pHash=RailCurveContract.HashPackage(curves)};
            string path="Assets/StreamingAssets/"+file;Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,JsonUtility.ToJson(doc));AssetDatabase.ImportAsset(path);
        }
        static Material Material(string path,Color color)
        {
            var existing=AssetDatabase.LoadAssetAtPath<Material>(path);if(existing)return existing;
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("缺少 URP Lit。");
            var m=new Material(shader);m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.12f);AssetDatabase.CreateAsset(m,path);return m;
        }
        static GameObject Prefab(string path){var p=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!p)throw new InvalidOperationException("缺少复用模型："+path);return p;}
        static CompactSiteModule Module(string path,Vector3 offset,float scale,float yaw=0)=>new CompactSiteModule{prefab=Prefab(path),offset=offset,scale=scale,yaw=yaw};
        static CompactSiteProfile Compact(string name,string identity,float radius,params CompactSiteModule[] modules)
        {
            string path=Art+"/"+name+".asset";var p=AssetDatabase.LoadAssetAtPath<CompactSiteProfile>(path);if(p)return p;
            p=ScriptableObject.CreateInstance<CompactSiteProfile>();p.identity=identity;p.radius=radius;p.modules=modules;AssetDatabase.CreateAsset(p,path);return p;
        }
        public static RegionExpeditionProfile CreateProfile()
        {
            var existing=AssetDatabase.LoadAssetAtPath<RegionExpeditionProfile>(ProfilePath);if(existing)return existing;
            Directory.CreateDirectory(Art);AssetDatabase.Refresh();
            var p=ScriptableObject.CreateInstance<RegionExpeditionProfile>();
            using(var lease=new PcgGenerationAssetLease(p)){
            p.snow=Material(Art+"/Snow.mat",new Color(.85f,.90f,.92f));p.rock=Material(Art+"/Rock.mat",new Color(.56f,.63f,.65f));p.water=Material(Art+"/Ice.mat",new Color(.29f,.51f,.59f));
            p.railBed=Material(Art+"/RailBed.mat",new Color(.49f,.52f,.52f));p.railSteel=Material(Art+"/RailSteel.mat",new Color(.19f,.24f,.27f));p.sleepers=Material(Art+"/Sleepers.mat",new Color(.36f,.31f,.26f));p.timber=Material(Art+"/Timber.mat",new Color(.23f,.19f,.16f));
            p.treeTemplates=new[]{Prefab("Assets/Art/WinterFringe/Cedar0.prefab"),Prefab("Assets/Art/WinterFringe/Cedar1.prefab"),Prefab("Assets/Art/WinterBirch/Birch0.prefab")};
            const string town="Assets/Art/TerraceTown9445/Modules/";
            p.departure=Compact("Departure","铁路起始镇",6,Module(town+"station.prefab",new Vector3(-2,0,0),.65f),Module(town+"dwelling0.prefab",new Vector3(2,0,2),.8f),Module(town+"warehouse.prefab",new Vector3(2,0,-2),.6f));
            p.timberTown=Compact("TimberTown","林业与公共锅炉",6,Module("Assets/Art/WinterTimberBoiler/中央六边锅炉.prefab",Vector3.zero,.22f),Module(town+"dwelling1.prefab",new Vector3(-3,0,1),.8f,60),Module("Assets/Art/MapPhaseOne/TimberStack.prefab",new Vector3(3,0,-1),.65f));
            p.miningTown=Compact("MiningTown","煤村与作业库",6,Module(town+"workshop.prefab",new Vector3(-2,0,0),.75f),Module(town+"dwelling2.prefab",new Vector3(2,0,2),.8f),Module(town+"generator.prefab",new Vector3(3,0,-2),.7f));
            p.destination=Compact("Destination","东侧铁路汇合镇",7,Module(town+"station.prefab",new Vector3(-3,0,0),.7f),Module("Assets/Art/WinterCityVariedV03/Modules/3层寒地住宅.prefab",new Vector3(2,0,2),.5f),Module(town+"warehouse.prefab",new Vector3(2,0,-3),.7f));
            AssetDatabase.CreateAsset(p,ProfilePath);AssetDatabase.SaveAssets();return p;}
        }
        public static void RefineCompactSites()
        {
            var p=CreateProfile();using(var lease=new PcgGenerationAssetLease(p)){
                const string town="Assets/Art/TerraceTown9445/Modules/";
                string groupPath=Art+"/RoofCluster.prefab";var cluster=AssetDatabase.LoadAssetAtPath<GameObject>(groupPath);
                if(!cluster){var root=new GameObject("紧凑屋顶簇");
                    Vector3[] positions={new Vector3(-2.6f,0,1.2f),new Vector3(1.6f,0,2.6f),new Vector3(-1.6f,0,4.4f)};
                    for(int i=0;i<3;i++){var go=(GameObject)PrefabUtility.InstantiatePrefab(Prefab(town+"dwelling"+i+".prefab"),root.transform);go.transform.localPosition=positions[i];go.transform.localScale=Vector3.one*.65f;go.transform.localRotation=Quaternion.Euler(0,i*60,0);}
                    cluster=PrefabUtility.SaveAsPrefabAsset(root,groupPath);Object.DestroyImmediate(root);}
                p.timberTown.radius=7.5f;p.timberTown.modules=new[]{new CompactSiteModule{prefab=cluster,scale=1},
                    Module("Assets/Art/WinterTimberBoiler/中央六边锅炉.prefab",new Vector3(0,0,-1.8f),.5f),Module("Assets/Art/MapPhaseOne/TimberStack.prefab",new Vector3(3.8f,0,-.8f),1.5f)};
                p.miningTown.modules[1]=new CompactSiteModule{prefab=cluster,offset=new Vector3(0,0,1),scale=.85f};p.miningTown.radius=7.5f;
                EditorUtility.SetDirty(p.timberTown);EditorUtility.SetDirty(p.miningTown);AssetDatabase.SaveAssets();}
            Build();
        }
    }
}
