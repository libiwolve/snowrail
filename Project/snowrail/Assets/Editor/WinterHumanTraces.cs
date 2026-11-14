using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterHumanTraces
    {
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        const string Folder=WinterHumanTraceModels.Folder;
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-14/human-traces");
        static PcgWorldPresentation World=>AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        static void RequireScene()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.path!=Main||EditorSceneManager.sceneCount!=1)throw new InvalidOperationException("请在单个已保存主沙盘中布置荒野痕迹。");
        }
        [MenuItem("Snowrail/聚落与沿线/建立沿线破推车配置")]
        static void Configure()
        {
            RequireScene();var models=new WinterHumanTraceModels();var cart=models.Cart();models.FishingBoat();
            string path=Folder+"/RouteTraces.asset";var profile=AssetDatabase.LoadAssetAtPath<PcgLandmarkProfile>(path);
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<PcgLandmarkProfile>();profile.name="沿线零散遗留物";
                profile.routeSearchRadius=75;profile.maximumOffset=34;profile.minimumRailClearance=7;
                profile.minimumRouteSeparation=160;profile.maximumGroundRelief=.18f;profile.treeMargin=.8f;
                profile.landmarks=new[]{new PcgLandmarkRequest{id="p1-abandoned-empty-cart",prefab=cart,routeFraction=.34f,leftSide=false,preferredOffset=14}};
                AssetDatabase.CreateAsset(profile,path);
            }
            profile.Validate();var world=World;world.humanTraces=profile;EditorUtility.SetDirty(world);AssetDatabase.SaveAssets();
            Debug.Log("独立沿线痕迹配方已接入，下一步按同源净空摆放。捕捞船源模型已保存，水上位置尚未登记。");
        }
        [Serializable] sealed class PlacementReceipt {public string terrain,curve;public PcgLandmarkPlacement[] placements;}
        [MenuItem("Snowrail/聚落与沿线/将破推车接入现役沙盘")]
        static void Apply()
        {
            RequireScene();var world=World;if(!world.humanTraces)throw new InvalidOperationException("先建立沿线痕迹配置。");
            var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
            var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
            PcgBranchPreparation.Apply(world.branches,world.world,map,rail,world.landscape);
            var current=Object.FindObjectOfType<PcgLandmarkLayer>();
            var existing=current.transform.Cast<Transform>().Select(t=>new PcgLandmarkPlacement{id=t.name,position=t.localPosition,yaw=t.localEulerAngles.y}).ToArray();
            var placements=PcgHumanTraceBuilder.Plan(world,map,rail,landscape,surface,existing);
            string terrain=world.world.mapSource.Revision,curve=rail.File.pHash;
            string backup=Output+"/install-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);
            var paths=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}.SelectMany(d=>new[]{"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"}.Select(n=>d+"/"+n+".unity")).ToArray();
            string Name(string path)=>Path.GetFileName(Path.GetDirectoryName(path))+"_"+Path.GetFileName(path);
            foreach(var path in paths)File.Copy(path,backup+"/"+Name(path));
            var changed=new List<string>();var notes=new List<string>();
            try
            {
                foreach(var path in paths)
                {
                    var scene=EditorSceneManager.OpenScene(path);world=World;var roots=scene.GetRootGameObjects();
                    var boot=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                    if(boot.expectedTerrainRevision!=terrain||boot.expectedCurveHash!=curve||boot.expectedPlaceFingerprint!=world.places.ContentFingerprint)
                        throw new InvalidDataException("沙盘来源不匹配，未摆放："+path);
                    var root=roots.Single(r=>r.name=="白雪长途世界").transform;
                    PcgHumanTraceBuilder.Install(root,world,placements,curve);EditorSceneManager.MarkSceneDirty(scene);changed.Add(path);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("沿线痕迹保存失败："+path);
                    notes.Add(path+": "+placements.Length+" persistent traces; no changes to rail, town ownership, forest or events.");
                }
                File.WriteAllLines(backup+"/applied.txt",notes);
                File.WriteAllText(backup+"/placements.json",JsonUtility.ToJson(new PlacementReceipt{terrain=terrain,curve=curve,placements=placements},true));
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                foreach(string path in changed){File.Copy(backup+"/"+Name(path),path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}throw;
            }
            finally{EditorSceneManager.OpenScene(Main);}
            Debug.Log("沿线破推车已接入主沙盘："+backup);
        }
        [MenuItem("Snowrail/聚落与沿线/查看当前沿线破推车")]
        static void Capture()
        {
            RequireScene();var trace=Object.FindObjectsOfType<PcgHumanTraceLayer>().Single();
            var model=trace.transform.Find("p1-abandoned-empty-cart");if(!model)throw new InvalidOperationException("推车尚未接入场景。");
            var go=new GameObject("临时荒野痕迹取景"){hideFlags=HideFlags.HideAndDontSave};string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");Directory.CreateDirectory(Output+"/views");
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output+"/views");var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();var at=model.position;
                WinterTeamViews.Close(camera,chunks,"empty-cart",at+new Vector3(4.3f,3.1f,-5.3f),at+Vector3.up*.35f,52);
                WinterTeamViews.Close(camera,chunks,"cart-by-the-rail",at+new Vector3(23,21,-26),at,57);
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(go);}
        }
    }
}
