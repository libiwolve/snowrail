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
        public const string Output="../../美术/地区远征-人为痕迹第二批-2026-11-14";
        public const string ProfilePath=Art+"/Atlas.asset";
        [MenuItem("Snowrail/沙盘/历史版本/打开原地区沙盘")]
        public static void Open()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(Local+"/latest.txt"))EditorSceneManager.OpenScene(File.ReadAllText(Local+"/latest.txt"));else Build();
        }
        public static void SelectProfile(){Selection.activeObject=CreateProfile();}
        public static void Build()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var p=CreateProfile();using(var lease=new PcgGenerationAssetLease(p))BuildRetained(p,Local,Output,Capture);
        }
        internal static void BuildRetained(RegionAtlasProfile p,string local,string output,Action captured)
        {
            p.Validate();var plan=RegionAtlasPlanner.Build(p);
            if(ImpactSceneCapture.OnlyImpact&&plan.impacts.Length==0)throw new InvalidOperationException("当前种子无军事遗址连接落点，保留上版场景。");
            if(SanctuarySceneCapture.OnlySanctuary&&plan.sanctuaries.Length==0)throw new InvalidOperationException("本种子无符合桃花源条件的干燥盆地，未生成替代场景。");
            string inputs=JsonUtility.ToJson(plan)+File.ReadAllText(AssetDatabase.GetAssetPath(p))+File.ReadAllText(AssetDatabase.GetAssetPath(p.landscape));
            if(p.nature.terrainMode==AtlasTerrainMode.WatershedRanges)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.watershed));
            foreach(var s in new[]{p.city,p.town,p.village,p.dwelling,p.miningVillage})inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(s));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.routeRules))+File.ReadAllText(AssetDatabase.GetAssetPath(p.lakeIce));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.nature))+File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.climate))+File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.biome))+File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.resources))+File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.settlement));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.spring)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.sanctuary)).ToString();
            // Saved farm references must participate immediately, just like settlement combinations below.
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.sanctuary.farm));
            foreach(var module in p.sanctuary.farm.modules)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(module.prefab));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.impact)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.reports)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.reports));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.routeDamage));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.routeDamage)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.terminusStop)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.forest)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.scenery))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.scenery)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.bridges))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.bridges)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.overpasses))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.overpasses));
            if(p.enableTunnels)inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.tunnels)).ToString();
            if(p.enableRailNetwork)foreach(var settings in new Object[]{p.networkLayout,p.networkHazards,p.networkMineSiding,p.wildHouseholds})
                inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(settings)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.expansion))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.expansion));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.fishTrade)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.commodityTrade)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.mineSiding));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.iceFish)).ToString();
            if(p.expansion.mine)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.expansion.mine));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.turnouts))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.turnouts)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.railEarthworks));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.linePoles))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.linePoles));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.fallout))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.fallout));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.supplyArt))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.supplyArt));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.glacier))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.glacier)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.settlementArt)).ToString();
            // Saved combination references must participate immediately, even before the dependency cache refreshes.
            foreach(var rule in p.settlementArt.rules)foreach(var variant in rule.variants){
                inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(variant));
                foreach(var module in variant.modules)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(module.prefab));
            }
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.settlementEdges)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.traces));
            foreach(var rule in p.traces.rules){inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(rule));foreach(var prefab in rule.variants)inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(prefab)).ToString();}
            foreach(var resource in p.nature.resources.resources)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(resource));
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(inputs))).Replace("-","").Substring(0,12);
            BuildSavedPlan(p,plan,local,output,captured);
        }
        internal static void BuildSavedPlan(RegionAtlasProfile p,RegionAtlasPlan plan,string local,string output,Action captured,string cacheKey=null,bool buildInitialRegions=true)
        {
            p.Validate();
            string folder=local+"/"+plan.worldId+(string.IsNullOrEmpty(cacheKey)?"":"-"+cacheKey);
            Directory.CreateDirectory(output);
            if(File.Exists(folder+"/Expedition.unity")){EditorSceneManager.OpenScene(folder+"/Expedition.unity");File.WriteAllText(local+"/latest.txt",folder+"/Expedition.unity");captured();return;}
            if(Directory.Exists(folder))folder+="-"+DateTime.Now.ToString("HHmmss");
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            File.WriteAllText(folder+"/Atlas.json",JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(folder+"/Atlas.json");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("[PCG] 地区远征 · 四区样段 / 16区骨架");var world=root.AddComponent<RegionAtlasWorld>();world.profile=p;world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(folder+"/Atlas.json");
            world.fogMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Fog.mat");
            var initial=new List<AtlasInitialRegion>();var field=new RegionAtlasField(plan,p);
            foreach(int index in buildInitialRegions?new[]{0,1,p.regionColumns,p.regionColumns+1}:Array.Empty<int>()){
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
            if(p.enableRailNetwork)SandboxPlayTools.Attach(journey);
            var sun=new GameObject("工作日光").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.05f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(48,-35,0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.63f,.70f,.76f);RenderSettings.fog=false;
            var startLine=plan.UsesRailNetwork?AtlasNetworkNavigation.Build(plan.railNetwork,Array.Empty<AtlasNetworkChoice>(),p.routeRules.stopBeforeGap).points:plan.legs[0].approach;
            float head=plan.UsesRailNetwork?journey.spacing*(journey.cars.Length-1)+journey.bogieHalf+1:7;
            for(int i=0;i<journey.cars.Length;i++){float arc=head-i*journey.spacing;var position=AtlasRailGeometry.At(startLine,arc);
                var heading=AtlasRailGeometry.At(startLine,arc+.1f)-AtlasRailGeometry.At(startLine,arc-.1f);
                position.y+=.06f;journey.cars[i].SetPositionAndRotation(position,Quaternion.LookRotation(heading));}
            if(p.enableRailNetwork)view.FrameSandbox(plan,field,journey.cars[0].position,view.nearSize,true);
            else Frame(map,p);
            window.transform.SetPositionAndRotation(journey.cars[0].position+Vector3.up*.85f,journey.cars[0].rotation);
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),folder+"/Expedition.unity"))throw new IOException("无法保存地区场景："+folder);
            File.WriteAllText(local+"/latest.txt",folder+"/Expedition.unity");
            File.WriteAllText(Path.Combine(output,"build.txt"),$"scene={folder}/Expedition.unity\nworld={plan.worldId}\nregions={plan.regions.Length}\ninitialRegions=0,1,{p.regionColumns},{p.regionColumns+1}\ninitialCells={4*plan.cellColumns*plan.cellRows}\nplanSites={plan.sites.Length}\n");
            captured();
        }
        static void Frame(Camera camera,RegionAtlasProfile p)=>RegionSceneCapture.Frame(camera,new Vector3(p.Width,4,p.Depth),Mathf.Max(p.Width/(16f/9),p.Depth*.87f)*1.08f);
        public static void Capture()
        {
            if(!Object.FindObjectOfType<RegionAtlasWorld>())EditorSceneManager.OpenScene(File.ReadAllText(Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var camera=Camera.main;
            if(RegionSceneCapture.OnlyDeparture){RegionSceneCapture.CaptureDepartureInScene();return;}
            if(RegionSceneCapture.OnlyJourney){RegionSceneCapture.CaptureJourneyInScene();return;}
            if(FrozenReachCapture.OnlyReach){FrozenReachCapture.Capture(world,camera);return;}
            if(CottageWearAssets.Capturing){CottageWearAssets.Capture(world,plan,camera);return;}
            if(FreightRemainsArt.Capturing){FreightRemainsArt.Capture(world,plan,camera);return;}
            if(MiningHeadframeArt.Capturing){MiningHeadframeCapture.Capture(world,plan,camera);return;}
            if(ForestryYardArt.Capturing){ForestryYardCapture.Capture(world,plan,camera);return;}
            if(FisheryYardArt.Capturing){FisheryYardCapture.Capture(world,plan,camera);return;}
            if(SanctuaryCropArt.Capturing){SanctuaryCropCapture.Capture(world,plan,camera);return;}
            if(GaugeStationArt.Capturing){GaugeStationCapture.Capture(world,plan,camera);return;}
            if(MaintenanceShelterArt.Capturing){MaintenanceShelterCapture.Capture(world,plan,camera);return;}
            if(StationHeadingCapture.Capturing){StationHeadingCapture.Capture(world,plan,camera);return;}
            if(SnowRescueArt.Capturing){SnowRescueCapture.Capture(world,plan,camera);return;}
            if(ForestLookoutArt.Capturing){ForestLookoutCapture.Capture(world,plan,camera);return;}
            if(OverpassCapture.Capturing){OverpassCapture.Capture(world,plan,camera);return;}
            if(FishTradeArt.Capturing){SettlementExpansionCapture.Capture(world,plan,camera,true);return;}
            if(TimberTradeArt.Capturing){TimberTradeCapture.Capture(world,plan,camera);return;}
            if(MineSidingCapture.Capturing){MineSidingCapture.Capture(world,plan,camera);return;}
            if(IceFishArt.Capturing){IceFishCapture.Capture(world,plan,camera);return;}
            if(WindCedarArt.Capturing){WindCedarCapture.Capture(world,plan,camera);return;}
            if(MajorMineArt.Capturing){SettlementExpansionCapture.Capture(world,plan,camera);return;}
            if(LinePoleCapture.OnlyPoles){LinePoleCapture.After(world,plan,camera);return;}
            if(FalloutCapture.OnlyFallout){FalloutCapture.Capture(world,plan,camera);return;}
            if(SuspendedFisheryArt.OnlySupply){SuspendedFisheryArt.Capture(world,plan,camera);return;}
            if(LandmarkScaleCapture.OnlyLandmarks){LandmarkScaleCapture.Capture(world,plan,camera);return;}
            if(ForestPatchCapture.OnlyPatches){ForestPatchCapture.Capture(world,camera);return;}
            if(LaterJourneyCapture.OnlyLater){LaterJourneyCapture.Capture(world,camera);return;}
            if(CoalProspectArt.Capturing){CoalProspectArt.Capture(world,plan,camera);return;}
            if(MilitaryDispatchArt.Capturing){MilitaryDispatchArt.Capture(world,plan,camera);return;}
            if(ReportSceneCapture.OnlyReports){ReportSceneCapture.Capture(world,plan,camera);return;}
            if(SceneryCapture.OnlyScenery){SceneryCapture.Capture(world,plan,camera);return;}
            if(ConfluenceTraceCapture.OnlyConfluence){ConfluenceTraceCapture.Capture(world,plan,camera);return;}
            if(BridgeSceneCapture.OnlyBridges){BridgeSceneCapture.Capture(world,plan,camera);return;}
            if(TurnoutSceneArt.OnlyTurnouts){TurnoutSceneArt.Capture(world,plan,camera);return;}
            if(RailEarthworkCapture.OnlyEarthworks){RailEarthworkCapture.Capture(world,plan,camera);return;}
            if(BuriedHouseArt.OnlyHouses){BuriedHouseArt.Capture(world,plan,camera);return;}
            if(EvacuationCampArt.OnlyCamps){EvacuationCampArt.Capture(world,plan,camera);return;}
            if(RoadsideWorkArt.OnlyWork){RoadsideWorkArt.Capture(world,plan,camera);return;}
            if(SettlementFringeCapture.OnlyFringe){SettlementFringeCapture.Capture(world,plan,camera);return;}
            if(GlacierSceneCapture.OnlyGlacier){GlacierSceneCapture.Capture(world,plan,camera);return;}
            if(WayfindingSceneCapture.OnlyWayfinding){WayfindingSceneCapture.Capture(world,plan,camera);return;}
            if(ForestSceneCapture.OnlyForest){ForestSceneCapture.Capture(world,plan,camera);return;}
            if(SettlementArtCapture.OnlySettlements){SettlementArtCapture.Capture(world,plan,camera);return;}
            if(SettlementEdgeCapture.OnlyEdges){SettlementEdgeCapture.Capture(world,plan,camera);return;}
            if(SettlementEntranceArt.Capturing){SettlementEntranceArt.Capture(world,plan,camera);return;}
            if(StrandedBoatArt.Capturing){StrandedBoatArt.Capture(world,plan,camera);return;}
            if(RelayRuinArt.Capturing){RelayRuinArt.Capture(world,plan,camera);return;}
            if(QuietTraceArt.Capturing){QuietTraceArt.Capture(world,plan,camera);return;}
            if(BuildingWearCapture.OnlyWear){BuildingWearCapture.Capture(world,plan,camera);return;}
            if(RouteDamageCapture.OnlyDamage){RouteDamageCapture.Capture(world,plan,camera);return;}
            if(ImpactSceneCapture.OnlyImpact){ImpactSceneCapture.Capture(world,plan,camera);return;}
            if(SanctuarySceneCapture.OnlySanctuary){SanctuarySceneCapture.Capture(world,plan,camera);return;}
            if(SpringSceneCapture.OnlySpring){SpringSceneCapture.Capture(world,plan,camera);return;}
            Frame(camera,p);RegionSceneCapture.Capture(camera,Path.Combine(Output,"01-四地区全图-制作视图.png"));
            foreach(var scale in new[]{"City","Town","Village","Dwelling"}){
                var site=plan.sites.FirstOrDefault(s=>s.scale==scale&&(s.regionIndex==0||s.regionIndex==1||s.regionIndex==p.regionColumns||s.regionIndex==p.regionColumns+1));if(site==null)continue;RegionSceneCapture.Frame(camera,site.position,scale=="City"?24:18);
                RegionSceneCapture.Capture(camera,Path.Combine(Output,"02-聚落-"+scale+".png"));}
            RegionSceneCapture.Frame(camera,plan.legs[0].fork,24);RegionSceneCapture.Capture(camera,Path.Combine(Output,"03-林区岔口.png"));
            var lake=plan.nature.cells.FirstOrDefault(c=>c.lake&&c.position.x<2*p.Width&&c.position.z<2*p.Depth);
            if(lake!=null){RegionSceneCapture.Frame(camera,lake.position,35);RegionSceneCapture.Capture(camera,Path.Combine(Output,"07-汇水生成的冰湖.png"));}
            var river=plan.nature.cells.Where(c=>c.river&&c.position.x>30&&c.position.z>30&&c.position.x<2*p.Width-30&&c.position.z<2*p.Depth-30)
                .OrderByDescending(c=>c.neighbours.Count(i=>plan.nature.cells[i].river&&plan.nature.cells[i].downstream==c.id))
                .ThenByDescending(c=>c.flow).FirstOrDefault();
            if(river!=null){RegionSceneCapture.Frame(camera,river.position,48);RegionSceneCapture.Capture(camera,Path.Combine(Output,"10-河流汇合.png"));}
            var first=plan.legs[0];if(first.southBreak>0){RegionSceneCapture.Frame(camera,first.southBreakPosition,24);RegionSceneCapture.Capture(camera,Path.Combine(Output,"08-无法穿越的断轨.png"));}
            RegionSceneCapture.Frame(camera,first.spur[first.spur.Length-1],19);RegionSceneCapture.Capture(camera,Path.Combine(Output,"09-旧货场尽头.png"));
            foreach(var rule in p.traces.rules){
                var trace=plan.traces.FirstOrDefault(t=>t.ruleId==rule.id&&(t.regionIndex==0||t.regionIndex==1||t.regionIndex==p.regionColumns||t.regionIndex==p.regionColumns+1));
                if(trace==null)continue;RegionSceneCapture.Frame(camera,trace.position+Vector3.up*.5f,8);
                RegionSceneCapture.Capture(camera,Path.Combine(Output,"痕迹-"+rule.id+".png"));
            }
            Frame(camera,p);EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }
        static Transform[] Cars(Transform root,RegionExpeditionProfile art,string folder)
        {
            var cars=new Transform[3];var mat=AssetDatabase.LoadAssetAtPath<Material>(RegionSceneCapture.Art+"/TrainBody.mat");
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
                p.landscape=Object.Instantiate(AssetDatabase.LoadAssetAtPath<RegionExpeditionProfile>(RegionSceneCapture.ProfilePath));p.landscape.name="地区自然环境与时长";
                AssetDatabase.CreateAsset(p.landscape,Art+"/Landscape.asset");
                const string city="Assets/Art/WinterCityVariedV03/Modules/";const string town="Assets/Art/TerraceTown9445/Modules/";
                p.city=Site("City","密集山口旧城",11,
                    Module(city+"8层寒地住宅.prefab",new Vector3(-2.3f,0,1),.55f),Module(city+"4层寒地住宅.prefab",new Vector3(2.2f,0,2.4f),.55f,60),
                    Module(city+"3层寒地住宅.prefab",new Vector3(-2,0,-3.4f),.6f),Module(city+"集中供热厂.prefab",new Vector3(3.7f,0,-2.7f),.38f));
                p.town=Object.Instantiate(p.landscape.timberTown);p.town.name="林业供热镇";AssetDatabase.CreateAsset(p.town,Art+"/Town.asset");
                p.village=Site("Village","煤矿村",8,Module(RegionSceneCapture.Art+"/RoofCluster.prefab",new Vector3(-2,0,0),.75f),
                    Module("Assets/Art/WinterCoalMineExterior/煤矿竖井与提升架.prefab",new Vector3(2.5f,0,-1),.35f),Module("Assets/Art/WinterCoalMineExterior/露天煤棚与矿车.prefab",new Vector3(2,0,3),.4f));
                p.dwelling=Site("Dwelling","林间散居",4,Module(town+"dwelling2.prefab",Vector3.zero,.7f),Module(town+"FirewoodShelter.prefab",new Vector3(2,0,0),.65f));
                var shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader)throw new InvalidOperationException("缺少迷雾材质着色器。");
                var fog=new Material(shader);fog.SetColor("_BaseColor",new Color(.58f,.66f,.72f));AssetDatabase.CreateAsset(fog,Art+"/Fog.mat");
                EnsureRouteAssets(p);var plan=RegionAtlasPlanner.Build(p);
                p.landscape.normalSpeed=plan.ReferenceTravelDistance/p.typicalStopSeconds;EditorUtility.SetDirty(p.landscape);
                AssetDatabase.CreateAsset(p,ProfilePath);AssetDatabase.SaveAssets();return p;
            }
        }
        static void EnsureRouteAssets(RegionAtlasProfile p)
        {
            if(!p.routeDamage)p.routeDamage=AssetDatabase.LoadAssetAtPath<AtlasRouteDamageProfile>(Art+"/RouteDamage/Settings.asset");
            if(!p.reports)p.reports=AssetDatabase.LoadAssetAtPath<AtlasReportProfile>(Art+"/RouteReports/Settings.asset");
            if(!p.forest)p.forest=AssetDatabase.LoadAssetAtPath<AtlasForestProfile>(Art+"/Forest/Settings.asset");
            if(!p.scenery)p.scenery=AssetDatabase.LoadAssetAtPath<AtlasSceneryProfile>(Art+"/Scenery/Settings.asset");
            if(!p.bridges)p.bridges=AssetDatabase.LoadAssetAtPath<AtlasBridgeProfile>(Art+"/Bridges/Settings.asset");
            if(!p.turnouts)p.turnouts=AssetDatabase.LoadAssetAtPath<AtlasTurnoutProfile>(Art+"/Turnouts/Settings.asset");
            if(!p.railEarthworks)p.railEarthworks=AssetDatabase.LoadAssetAtPath<AtlasRailEarthworkProfile>(Art+"/RailEarthworks.asset");
            if(!p.linePoles)p.linePoles=AssetDatabase.LoadAssetAtPath<AtlasLinePoleProfile>(Art+"/LinePoles.asset");
            if(!p.fallout)p.fallout=AssetDatabase.LoadAssetAtPath<AtlasFalloutProfile>(Art+"/Fallout.asset");
            if(!p.supplyArt)p.supplyArt=AssetDatabase.LoadAssetAtPath<AtlasSupplyArtProfile>(Art+"/SuspendedSupply/Settings.asset");
            if(!p.settlementFringe)p.settlementFringe=AssetDatabase.LoadAssetAtPath<AtlasSettlementFringeProfile>(Art+"/SettlementFringe.asset");
            if(!p.glacier)p.glacier=AssetDatabase.LoadAssetAtPath<AtlasGlacierProfile>(Art+"/Glacier/Settings.asset");
            if(!p.settlementArt)p.settlementArt=AssetDatabase.LoadAssetAtPath<AtlasSettlementArtProfile>(Art+"/SettlementArt/Settings.asset");
            if(!p.settlementEdges)p.settlementEdges=AssetDatabase.LoadAssetAtPath<AtlasSettlementEdgeProfile>(Art+"/SettlementEdges/Settings.asset");
            if(!p.impact)p.impact=AssetDatabase.LoadAssetAtPath<AtlasImpactProfile>(Art+"/Impact/Settings.asset");
            if(!p.sanctuary)p.sanctuary=AssetDatabase.LoadAssetAtPath<AtlasSanctuaryProfile>(Art+"/Sanctuary/Settings.asset");
            if(!p.spring)p.spring=AssetDatabase.LoadAssetAtPath<AtlasSpringProfile>(Art+"/GreatSpring.asset");
            EnsureNatureAssets(p);
            AtlasTraceAssets.Ensure(p);
            if(!p.routeRules){p.routeRules=AssetDatabase.LoadAssetAtPath<RegionRouteRules>(Art+"/RouteRules.asset");
                if(!p.routeRules){p.routeRules=ScriptableObject.CreateInstance<RegionRouteRules>();AssetDatabase.CreateAsset(p.routeRules,Art+"/RouteRules.asset");}}
            if(!p.lakeIce){p.lakeIce=AssetDatabase.LoadAssetAtPath<Material>(Art+"/LakeIce.mat");
                if(!p.lakeIce){p.lakeIce=new Material(Shader.Find("Universal Render Pipeline/Lit"));p.lakeIce.SetColor("_BaseColor",new Color(.67f,.80f,.84f));p.lakeIce.SetFloat("_Smoothness",.48f);AssetDatabase.CreateAsset(p.lakeIce,Art+"/LakeIce.mat");}}
            EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
        }
        static T CopySettings<T>(string source,string name) where T:ScriptableObject
        {string path=Art+"/"+name+".asset";var existing=AssetDatabase.LoadAssetAtPath<T>(path);if(existing)return existing;
            var original=AssetDatabase.LoadAssetAtPath<T>(source);if(!original)throw new InvalidOperationException("找不到既有配置："+source);
            var copy=Object.Instantiate(original);AssetDatabase.CreateAsset(copy,path);return copy;}
        static void EnsureNatureAssets(RegionAtlasProfile p)
        {
            if(!p.nature){p.nature=AssetDatabase.LoadAssetAtPath<AtlasNatureProfile>(Art+"/Nature.asset");if(!p.nature){p.nature=ScriptableObject.CreateInstance<AtlasNatureProfile>();
                p.nature.climate=CopySettings<Snowrail.Map.PCG.PcgClimateSettings>("Assets/Settings/PcgSettings/PcgClimate.asset","Climate");
                p.nature.climate.valleyTemp=-12;p.nature.climate.lakeOpenRings=0;EditorUtility.SetDirty(p.nature.climate);
                p.nature.biome=CopySettings<Snowrail.Map.PCG.PcgBiomeSettings>("Assets/Settings/PcgSettings/PcgBiome.asset","Biomes");
                p.nature.resources=CopySettings<Snowrail.Map.PCG.PcgResourceSettings>("Assets/Settings/PcgSettings/PcgResource.asset","Resources");
                p.nature.settlement=CopySettings<Snowrail.Map.PCG.PcgSettlementSettings>("Assets/Settings/PcgSettings/PcgSettlement.asset","Habitability");
                AssetDatabase.CreateAsset(p.nature,Art+"/Nature.asset");}}
            EditorUtility.SetDirty(p.nature);
            if(!p.miningVillage){p.miningVillage=p.village;
                p.village=AssetDatabase.LoadAssetAtPath<CompactSiteProfile>(Art+"/RuralVillage.asset");
                if(!p.village)p.village=Site("RuralVillage","资源型村庄",8,Module(RegionSceneCapture.Art+"/RoofCluster.prefab",Vector3.zero,.9f),
                    Module("Assets/Art/TerraceTown9445/Modules/FirewoodShelter.prefab",new Vector3(3,0,1),.65f));}
        }
    }
}
