using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class RegionAtlasScene
    {
        public const string Art="Assets/Art/RegionAtlasV02",Local="Assets/LocalRegionAtlasV02";
        public const string Output="../../美术/地区远征-冰湖与断路-2026-11-14";
        public const string ProfilePath=Art+"/Atlas.asset";
        [MenuItem("Snowrail/地区远征第二版/打开四区远征与16区骨架")]
        public static void Open()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(Local+"/latest.txt"))EditorSceneManager.OpenScene(File.ReadAllText(Local+"/latest.txt"));else Build();
        }
        [MenuItem("Snowrail/地区远征第二版/选择远征骨架配置")]
        public static void SelectProfile(){Selection.activeObject=CreateProfile();}
        [MenuItem("Snowrail/地区远征第二版/生成新的四区远征版本")]
        public static void Build()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var p=CreateProfile();using(var lease=new PcgGenerationAssetLease(p))BuildRetained(p);
        }
        static void BuildRetained(RegionAtlasProfile p)
        {
            p.Validate();var plan=RegionAtlasPlanner.Build(p);
            string inputs=JsonUtility.ToJson(plan)+File.ReadAllText(ProfilePath)+File.ReadAllText(AssetDatabase.GetAssetPath(p.landscape));
            foreach(var s in new[]{p.city,p.town,p.village,p.dwelling})inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(s));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.routeRules))+File.ReadAllText(AssetDatabase.GetAssetPath(p.lakeIce));
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(inputs))).Replace("-","").Substring(0,12);
            string folder=Local+"/"+plan.worldId;
            Directory.CreateDirectory(Output);
            if(File.Exists(folder+"/Expedition.unity")){EditorSceneManager.OpenScene(folder+"/Expedition.unity");File.WriteAllText(Local+"/latest.txt",folder+"/Expedition.unity");Capture();return;}
            if(Directory.Exists(folder))folder+="-"+DateTime.Now.ToString("HHmmss");
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            File.WriteAllText(folder+"/Atlas.json",JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(folder+"/Atlas.json");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("[PCG] 地区远征 · 四区样段 / 16区骨架");var world=root.AddComponent<RegionAtlasWorld>();world.profile=p;world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(folder+"/Atlas.json");
            world.fogMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Fog.mat");
            var initial=new List<AtlasInitialRegion>();var field=new RegionAtlasField(plan,p);
            foreach(int index in new[]{0,1,p.regionColumns,p.regionColumns+1}){
                var data=field.Generate(index);string path=folder+"/"+plan.regions[index].id+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);
                var regionRoot=new GameObject(plan.regions[index].name+" ["+plan.regions[index].id+"]");regionRoot.transform.SetParent(root.transform,false);
                var build=RegionAtlasVisuals.Build(plan,p,data,field,regionRoot.transform);while(build.MoveNext()){}
                int n=0;foreach(var owner in regionRoot.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    var mesh=owner.GetComponent<MeshFilter>().sharedMesh;AssetDatabase.CreateAsset(mesh,folder+"/Meshes/"+index+"-"+n+++".asset");owner.transient=false;}
                initial.Add(new AtlasInitialRegion{index=index,document=AssetDatabase.LoadAssetAtPath<TextAsset>(path),visual=regionRoot});
                Debug.Log("已生成地区 "+index+" / 初始四区");
            }
            world.initialRegions=initial.ToArray();
            var journey=new GameObject("远征列车").AddComponent<RegionAtlasJourney>();journey.transform.SetParent(root.transform,false);journey.world=world;journey.cars=Cars(journey.transform,p.landscape,folder);
            var map=new GameObject("沙盘主相机").AddComponent<Camera>();map.tag="MainCamera";map.orthographic=true;map.farClipPlane=4000;map.clearFlags=CameraClearFlags.SolidColor;map.backgroundColor=new Color(.64f,.72f,.77f);
            var window=new GameObject("实时车窗预览").AddComponent<Camera>();window.rect=new Rect(.73f,.02f,.26f,.27f);window.depth=1;window.nearClipPlane=.03f;window.farClipPlane=500;window.fieldOfView=65;window.cullingMask=~(1<<31);window.clearFlags=CameraClearFlags.SolidColor;window.backgroundColor=map.backgroundColor;
            var view=map.gameObject.AddComponent<RegionAtlasView>();view.journey=journey;view.mapCamera=map;view.windowCamera=window;
            var sun=new GameObject("工作日光").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.05f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(48,-35,0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.63f,.70f,.76f);RenderSettings.fog=false;
            for(int i=0;i<journey.cars.Length;i++){var position=plan.legs[0].entry+Vector3.right*(7-i*journey.spacing);position.y+=.06f;journey.cars[i].SetPositionAndRotation(position,Quaternion.LookRotation(Vector3.right));}
            Frame(map,p);window.transform.SetPositionAndRotation(journey.cars[0].position+Vector3.up*.85f,journey.cars[0].rotation);
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),folder+"/Expedition.unity");File.WriteAllText(Local+"/latest.txt",folder+"/Expedition.unity");
            File.WriteAllText(Path.Combine(Output,"build.txt"),$"scene={folder}/Expedition.unity\nworld={plan.worldId}\nregions={plan.regions.Length}\ninitialRegions=0,1,{p.regionColumns},{p.regionColumns+1}\ninitialCells={4*plan.cellColumns*plan.cellRows}\nplanSites={plan.sites.Length}\n");
            Capture();
        }
        static void Frame(Camera camera,RegionAtlasProfile p)=>RegionExpeditionScene.Frame(camera,new Vector3(p.Width,4,p.Depth),Mathf.Max(p.Width/(16f/9),p.Depth*.87f)*1.08f);
        public static void Capture()
        {
            if(!Object.FindObjectOfType<RegionAtlasWorld>())EditorSceneManager.OpenScene(File.ReadAllText(Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var camera=Camera.main;
            Frame(camera,p);RegionExpeditionScene.Capture(camera,Path.Combine(Output,"01-四地区全图-制作视图.png"));
            foreach(var scale in new[]{"City","Town","Village","Dwelling"}){
                var site=plan.sites.First(s=>s.scale==scale);RegionExpeditionScene.Frame(camera,site.position,scale=="City"?24:18);
                RegionExpeditionScene.Capture(camera,Path.Combine(Output,"02-聚落-"+scale+".png"));}
            RegionExpeditionScene.Frame(camera,plan.legs[0].fork,24);RegionExpeditionScene.Capture(camera,Path.Combine(Output,"03-林区岔口.png"));
            RegionExpeditionScene.Frame(camera,new Vector3(p.Width*.48f,1,p.Depth*1.73f),40);RegionExpeditionScene.Capture(camera,Path.Combine(Output,"07-冻结湖面.png"));
            var first=plan.legs[0];RegionExpeditionScene.Frame(camera,AtlasRailGeometry.At(first.south,first.southBreak),24);RegionExpeditionScene.Capture(camera,Path.Combine(Output,"08-无法穿越的断轨.png"));
            RegionExpeditionScene.Frame(camera,first.spur[first.spur.Length-1],19);RegionExpeditionScene.Capture(camera,Path.Combine(Output,"09-旧货场尽头.png"));
            Frame(camera,p);EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }
        static Transform[] Cars(Transform root,RegionExpeditionProfile art,string folder)
        {
            var cars=new Transform[3];var mat=AssetDatabase.LoadAssetAtPath<Material>(RegionExpeditionScene.Art+"/TrainBody.mat");
            for(int i=0;i<3;i++){var car=new GameObject(i==0?"头车":"车厢 "+i).transform;car.SetParent(root,false);cars[i]=car;
                var body=new RegionMesh();body.Box(new Vector3(0,.43f,0),new Vector3(.68f,.65f,1.45f),Quaternion.identity);body.Save("Body",car,mat,folder+"/Meshes/Car"+i+".asset");
                var roof=new RegionMesh();roof.Box(new Vector3(0,.79f,0),new Vector3(.72f,.08f,1.5f),Quaternion.identity);roof.Save("覆雪车顶",car,art.snow,folder+"/Meshes/Roof"+i+".asset");
                foreach(float z in new[]{-.6f,.6f}){var t=new GameObject(z<0?"Bogie_R":"Bogie_F").transform;t.SetParent(car,false);t.localPosition=new Vector3(0,0,z);}}
            return cars;
        }
        static CompactSiteModule Module(string path,Vector3 offset,float scale,float yaw=0)
        {var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)throw new InvalidOperationException("缺少既有美术模型："+path);return new CompactSiteModule{prefab=prefab,offset=offset,scale=scale,yaw=yaw};}
        static CompactSiteProfile Site(string key,string identity,float radius,params CompactSiteModule[] modules)
        {
            var result=ScriptableObject.CreateInstance<CompactSiteProfile>();result.identity=identity;result.radius=radius;result.modules=modules;AssetDatabase.CreateAsset(result,Art+"/"+key+".asset");return result;
        }
        public static RegionAtlasProfile CreateProfile()
        {
            var existing=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(ProfilePath);if(existing){EnsureRouteAssets(existing);return existing;}
            Directory.CreateDirectory(Art);AssetDatabase.Refresh();var p=ScriptableObject.CreateInstance<RegionAtlasProfile>();
            using(var lease=new PcgGenerationAssetLease(p)){
                p.landscape=Object.Instantiate(AssetDatabase.LoadAssetAtPath<RegionExpeditionProfile>(RegionExpeditionScene.ProfilePath));p.landscape.name="地区自然环境与时长";
                AssetDatabase.CreateAsset(p.landscape,Art+"/Landscape.asset");
                const string city="Assets/Art/WinterCityVariedV03/Modules/";const string town="Assets/Art/TerraceTown9445/Modules/";
                p.city=Site("City","密集山口旧城",11,
                    Module(city+"8层寒地住宅.prefab",new Vector3(-2.3f,0,1),.55f),Module(city+"4层寒地住宅.prefab",new Vector3(2.2f,0,2.4f),.55f,60),
                    Module(city+"3层寒地住宅.prefab",new Vector3(-2,0,-3.4f),.6f),Module(city+"集中供热厂.prefab",new Vector3(3.7f,0,-2.7f),.38f));
                p.town=Object.Instantiate(p.landscape.timberTown);p.town.name="林业供热镇";AssetDatabase.CreateAsset(p.town,Art+"/Town.asset");
                p.village=Site("Village","煤矿村",8,Module(RegionExpeditionScene.Art+"/RoofCluster.prefab",new Vector3(-2,0,0),.75f),
                    Module("Assets/Art/WinterCoalMineExterior/煤矿竖井与提升架.prefab",new Vector3(2.5f,0,-1),.35f),Module("Assets/Art/WinterCoalMineExterior/露天煤棚与矿车.prefab",new Vector3(2,0,3),.4f));
                p.dwelling=Site("Dwelling","林间散居",4,Module(town+"dwelling2.prefab",Vector3.zero,.7f),Module(town+"FirewoodShelter.prefab",new Vector3(2,0,0),.65f));
                var shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader)throw new InvalidOperationException("缺少迷雾材质着色器。");
                var fog=new Material(shader);fog.SetColor("_BaseColor",new Color(.58f,.66f,.72f));AssetDatabase.CreateAsset(fog,Art+"/Fog.mat");
                EnsureRouteAssets(p);var plan=RegionAtlasPlanner.Build(p);var route=plan.Route(Enumerable.Repeat(true,plan.legs.Length).ToArray());var spline=new Snowrail.Train.TrainRailSpline(route,1,1,0,0,0);
                float a=spline.Project(plan.sites[0].position),b=spline.Project(plan.sites[1].position);
                p.landscape.normalSpeed=(b-a)/p.typicalStopSeconds;EditorUtility.SetDirty(p.landscape);
                AssetDatabase.CreateAsset(p,ProfilePath);AssetDatabase.SaveAssets();return p;
            }
        }
        static void EnsureRouteAssets(RegionAtlasProfile p)
        {
            if(!p.routeRules){p.routeRules=AssetDatabase.LoadAssetAtPath<RegionRouteRules>(Art+"/RouteRules.asset");
                if(!p.routeRules){p.routeRules=ScriptableObject.CreateInstance<RegionRouteRules>();AssetDatabase.CreateAsset(p.routeRules,Art+"/RouteRules.asset");}}
            if(!p.lakeIce){p.lakeIce=AssetDatabase.LoadAssetAtPath<Material>(Art+"/LakeIce.mat");
                if(!p.lakeIce){p.lakeIce=new Material(Shader.Find("Universal Render Pipeline/Lit"));p.lakeIce.SetColor("_BaseColor",new Color(.67f,.80f,.84f));p.lakeIce.SetFloat("_Smoothness",.48f);AssetDatabase.CreateAsset(p.lakeIce,Art+"/LakeIce.mat");}}
            EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
        }
    }
}
