using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgSourceWorldBuilder
    {
        public static PcgLandmarkProfile ResolveLandmarks(PcgWorldPresentation p){
            if(!p)throw new ArgumentNullException(nameof(p));
            var profile=p.landmarks;
            if(!profile){
                Debug.Log("旧配方未指定地标，读取兼容入口："+PcgLandmarkKit.ProfilePath);
                profile=AssetDatabase.LoadAssetAtPath<PcgLandmarkProfile>(PcgLandmarkKit.ProfilePath);
            }
            if(!profile)throw new InvalidOperationException("缺少沿途景观配置，请在表现配方中指定。");
            profile.Validate();return profile;
        }
        public static void Build(PcgWorldPresentation p,string folder,string relative,Action<string> note,string classroomProfilePath=null){
            using(var lease=new PcgGenerationAssetLease(p))BuildRetained(p,folder,relative,note,classroomProfilePath);
        }
        internal static PcgTrainJourneyProfile ClassroomSource(string path,PcgTrainJourneyProfile normal){
            var demo=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(path);
            if(!demo||!normal||!demo.useDemoTiming||demo.cars!=normal.cars||
               demo.departureStationId!=normal.departureStationId||demo.arrivalStationId!=normal.arrivalStationId)
                throw new InvalidDataException("课堂行驶配置必须启用演示时长，并与正常旅程使用同一编组和起终点："+path);
            demo.Validate();return demo;
        }
        static void BuildRetained(PcgWorldPresentation p,string folder,string relative,Action<string> note,string classroomProfilePath){
            if(Directory.Exists(folder)||Directory.Exists("Assets/StreamingAssets/WildernessChunks/"+relative))throw new InvalidOperationException("保留已有生成结果；请打开已保存场景");
            PcgWorldRailEngineering.ValidateProfile(p);
            WinterSettlementHabitation.ValidateSources(p);
            if(p.slopePalette)p.slopePalette.Validate();
            if(p.sandtableBase)p.sandtableBase.Validate();
            if(p.thermalShore&&p.thermalShore.enabled)p.thermalShore.Validate();
            if(p.frozenLakes&&p.frozenLakes.enabled)p.frozenLakes.Validate();
            PcgForestMaterialContract.Validate(p.vegetation,p.groundForestOverviewMaterial,true);
            var fingerprint=PcgGenerationFingerprint.Capture(p,p.sharedSurface,p.groundForestOverviewMaterial,null);
            var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
            var landscape=p.landscape?p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash):null;
            // Validate late-stage source assets before producing hundreds of terrain and forest blocks.
            PcgBridgeInput.Read(p.world,rail,out _);
            if(p.exploration)p.exploration.Validate();
            PcgFrozenCascadeAssets.VerifyPrefab(p.world,map);
            var journeySource=p.normalJourney?p.normalJourney:AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(PcgTrainJourneyScene.ProfilePath);
            if(!journeySource)throw new InvalidOperationException("缺少列车旅程配置。");
            journeySource.Validate();
            foreach(var stop in p.settlementStops??Array.Empty<PcgSettlementRailStop>())
            {
                if(!stop||!p.landscape)throw new InvalidDataException("聚落停靠源或同源地表缺失。");
                stop.Validate(p.world,rail.File.pHash,p.landscape.ContentFingerprint);
            }
            if(journeySource.departureStop&&(!p.settlementStops.Contains(journeySource.departureStop)||!p.settlementStops.Contains(journeySource.arrivalStop)))
                throw new InvalidDataException("正常行车的两个聚落停靠点必须接入同一世界的外观及净空列表。");
            if(classroomProfilePath!=null)ClassroomSource(classroomProfilePath,journeySource);
            var landmarks=ResolveLandmarks(p);
            var surface=new MapProtectedSurface(map,p.sharedSurface,landscape?.Delta);
            PcgPlacePreparation.Apply(p.places,p.world,map,surface,rail.File.pHash,stations.SourceHash,p.landscape);
            PcgBranchPreparation.Apply(p.branches,p.world,map,rail,p.landscape);
            PcgAbandonedRailBuilder.Validate(p,rail);
            // Resolve and validate every landmark before creating scene or chunk outputs.
            var places=PcgLandmarkPlacement.Plan(map,p,landmarks,rail,landscape,surface);
            var traces=PcgHumanTraceBuilder.Plan(p,map,rail,landscape,surface,places.ToArray());
            PcgFishingRemainsBuilder.Validate(p,map);
            if(p.localRadiation){p.localRadiation.Validate();if(p.localRadiation.terrainRevision!=p.world.mapSource.Revision)throw new InvalidOperationException("局部核污染来源不属于当前地图。");}
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            PcgGenerationFingerprint.SaveNew(folder+"/inputs.json",fingerprint);
            var root=new GameObject("白雪长途世界");root.transform.position=p.world.mapSource.RootOffset;
            for(int i=0;i<map.Branches.Count;i++)PcgSourceBranchBuilder.Build(map.Branches[i],surface,root.transform,folder+"/Branches/"+i,relative+"/Branches/"+i);
            var writer=new PcgWhiteWorldStream("雪地与水岸",root.transform,folder+"/Terrain",relative+"/Terrain",p.terrainDetail,p.terrainBudget,p.terrainMaterial,p.terrainMaterial);
            int count=0,size=p.chunkCells;float floor=map.MinHeight-p.world.settings.terrain.skirtDepth;
            for(int row=0;row<map.Rows;row+=size)for(int col=0;col<map.Cols;col+=size){
                string name="Terrain"+count.ToString("D4");
                var near=PcgProtectedTerrainGeometry.Detail(surface,col,row,size,floor,name);
                var far=PcgProtectedTerrainOverview.Build(surface,p.sharedSurface,col,row,size,floor,name+"Overview",out _);
                var halo=PcgProtectedTerrainGeometry.Detail(surface,Mathf.Max(0,col-2),Mathf.Max(0,row-2),size+4,floor,"normal halo");
                var normals=new PcgTerrainNormalField(new[]{halo});Object.DestroyImmediate(halo);
                foreach(var mesh in new[]{near,far}){PcgTerrainMeshAppearance.Apply(mesh,map,p,normals);normals.Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);}
                writer.Add(near,far,name);Object.DestroyImmediate(near);Object.DestroyImmediate(far);count++;
                if(count%100==0){AssetDatabase.SaveAssets();note?.Invoke("地形 "+count);}
            }
            writer.Complete();note?.Invoke("生成白雪林团");
            PcgWorldForest.BuildInto(root.transform,map,p,folder+"/Forest",relative+"/Forest",surface,p.groundForestOverviewMaterial,false,landscape);
            PcgSettlementEdgeBuilder.BuildInto(root.transform,p,map);
            PcgAbandonedRailBuilder.BuildInto(root.transform,p,surface,rail,folder+"/AbandonedRailForest",relative+"/AbandonedRailForest");
            PcgSettlementStopBuilder.BuildInto(root.transform,p,surface,rail.File.pHash,folder+"/StopForest",relative+"/StopForest");
            if(p.turnoutScenery&&p.turnoutScenery.show){
                var vegetation=root.GetComponentsInChildren<MapStreamChunk>().Where(c=>c.forestInstances).ToArray();
                foreach(var branchLayer in root.GetComponentsInChildren<PcgBranchExteriorLayer>())
                    WinterTurnoutPlacement.Build(p,surface,rail,branchLayer,vegetation);
            }
            PcgThermalShoreBuilder.BuildInto(root.transform,p,map,surface,folder+"/ThermalShore");
            PcgFrozenLakeBuilder.BuildInto(root.transform,p.frozenLakes,surface,folder+"/FrozenLakeEdges");
            if(p.tracksideLine){
                var poles=PcgTracksideLineArt.Plan(map,surface,rail,p.tracksideLine);
                var mesh=PcgTracksideLineArt.Build(poles,p.tracksideLine);
                AssetDatabase.CreateAsset(mesh,folder+"/TracksideLine.asset");
                var line=new GameObject("沿轨旧电线");line.transform.SetParent(root.transform,false);
                line.AddComponent<MeshFilter>().sharedMesh=mesh;line.AddComponent<MeshRenderer>().sharedMaterial=p.vegetation.nearMaterial;
            }
            foreach(var appearance in map.Layout.Appearances){
                var town=(GameObject)PrefabUtility.InstantiatePrefab(appearance.prefab,root.transform);
                town.transform.localPosition=appearance.position;town.transform.localRotation=Quaternion.Euler(appearance.rotation);
            }
            var rp=p.railSurface;var tracks=new PcgWhiteWorldStream("钢轨与枕木",root.transform,folder+"/Rail",relative+"/Rail",rp.detail,rp.budget,rp.material,rp.material);
            int rails=0;foreach(var curve in rail.Curves)foreach(var part in PcgRailSurfaceGeometry.Build(curve,rail.RootOffset,rail.RailTopOffset,rp))
                using(part)tracks.Add(part.near,part.overview,"RailSurface"+(rails++).ToString("D3"));
            tracks.Complete();note?.Invoke("生成桥梁与路基");
            PrefabUtility.InstantiatePrefab(PcgWorldRailEngineering.BuildPublished(p,map,rail,folder+"/Engineering",relative+"/Engineering"),root.transform);
            PcgFrozenCascadeAssets.InstantiateVerified(root.transform,p.world,map);
            var landmarkRoot=new GameObject("沿途景观");landmarkRoot.transform.SetParent(root.transform,false);
            var layer=landmarkRoot.AddComponent<PcgLandmarkLayer>();layer.profile=landmarks;layer.terrainRevision=p.world.mapSource.Revision;layer.curveHash=rail.File.pHash;
            foreach(var place in places){
                var model=landmarks.landmarks.Single(r=>r.id==place.id);
                var go=(GameObject)PrefabUtility.InstantiatePrefab(model.fixedAppearance?model.fixedAppearance.prefab:model.prefab,landmarkRoot.transform);
                go.name=place.id;go.transform.localPosition=place.position;go.transform.localRotation=Quaternion.Euler(0,place.yaw,0);
            }
            PcgHumanTraceBuilder.Install(root.transform,p,traces,rail.File.pHash);
            PcgFishingRemainsBuilder.Install(root.transform,p);
            if(p.sandtableBase)PcgSandtableBaseBuilder.Build(p.sandtableBase,root.GetComponentsInChildren<MapStreamChunk>());
            var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.1f;sun.transform.rotation=Quaternion.Euler(35,-35,0);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.72f,.78f);
            var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);
            camera.nearClipPlane=.1f;camera.farClipPlane=6000;camera.orthographic=true;camera.orthographicSize=50;
            var focus=new GameObject("列车附近环境").transform;focus.position=root.transform.position+p.world.settings.siteAppearances[0].position;
            camera.transform.SetPositionAndRotation(focus.position+new Vector3(0,85,-65),Quaternion.LookRotation(new Vector3(0,-85,65)));
            var serviceRoot=new GameObject("地图数据");serviceRoot.transform.position=root.transform.position;
            var service=serviceRoot.AddComponent<PcgMapSystem>();service.enabled=false;service.mapSource=p.world.mapSource;service.generationSettings=p.world.settings;
            var boot=new GameObject("已发布世界").AddComponent<PcgWorldBootstrap>();boot.world=p.world;boot.mapSystem=service;
            boot.localRadiation=p.localRadiation;boot.expectedRadiationFingerprint=p.localRadiation?p.localRadiation.ContentFingerprint:null;
            boot.publishJourneyLocation=p.publishJourneyLocation;
            boot.surfaceProfile=p.sharedSurface;boot.landscape=p.landscape;boot.expectedLandscapeFingerprint=p.landscape?p.landscape.ContentFingerprint:null;
            boot.places=p.places;boot.expectedPlaceFingerprint=p.places?p.places.ContentFingerprint:null;
            boot.settlementStops=p.settlementStops;boot.expectedStopFingerprint=PcgSettlementStopRegions.ContentFingerprint(p.settlementStops);
            boot.exploration=p.exploration;
            boot.branches=p.branches;
            boot.expectedBranchFingerprint=PcgBranchPreparation.ContentFingerprint(p.branches);
            var consumers=new GameObject("列车");consumers.SetActive(false);boot.consumers=consumers;
            boot.expectedTerrainRevision=p.world.mapSource.Revision;boot.expectedCurveHash=rail.File.pHash;boot.expectedStationHash=stations.SourceHash;
            var journey=consumers.AddComponent<PcgTrainJourney>();journey.world=boot;journey.detailFocus=focus;
            journey.profile=journeySource;journey.profile.Validate();
            var follow=camera.gameObject.AddComponent<PcgTrainJourneyCamera>();follow.journey=journey;follow.observer=camera;
            foreach(var s in Object.FindObjectsOfType<MapStreamController>()){s.detail.observers=new[]{camera};s.detail.detailFoci=new[]{focus};if(PrefabUtility.IsPartOfPrefabInstance(s))PrefabUtility.RecordPrefabInstancePropertyModifications(s.detail);}
            AssetDatabase.SaveAssets();PcgGenerationFingerprint.RequireSame(fingerprint,PcgGenerationFingerprint.Capture(p,p.sharedSurface,p.groundForestOverviewMaterial,null));
            if(!EditorSceneManager.SaveScene(scene,folder+"/G1cSnowJourney.unity"))throw new IOException("Cannot save normal scene");
            PcgTrainJourneyProfile demo;
            if(classroomProfilePath!=null)demo=ClassroomSource(classroomProfilePath,journey.profile);
            else{demo=Object.Instantiate(journey.profile);demo.useDemoTiming=true;demo.targetJourneySeconds=90;AssetDatabase.CreateAsset(demo,folder+"/ClassroomTiming.asset");}
            float demoSeconds=demo.targetJourneySeconds;journey.profile=demo;AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene,folder+"/G1cClassroomDemo.unity"))throw new IOException("Cannot save demo scene");
            EditorSceneManager.OpenScene(folder+"/G1cSnowJourney.unity");string proof=PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
            File.WriteAllText(folder+"/complete.txt",proof+"\nGenerated from published map and source art only. Normal and "+demoSeconds+"-second classroom scenes saved. Runtime acceptance separate.");
        }
    }
}

