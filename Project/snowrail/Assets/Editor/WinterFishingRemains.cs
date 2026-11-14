using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class WinterFishingRemains
    {
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        const string ProfilePath=WinterHumanTraceModels.Folder+"/FishingRemains.asset";
        internal static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-14/human-traces");
        static PcgWorldPresentation World=>AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        static void RequireScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorSceneManager.sceneCount!=1||EditorSceneManager.GetActiveScene().path!=Main||EditorSceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态摆放废船。");
        }
        static MapData Prepared(PcgWorldPresentation p)
        {
            var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
            var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(p.places,p.world,map,surface,rail.File.pHash,stations.SourceHash,p.landscape);
            PcgBranchPreparation.Apply(p.branches,p.world,map,rail,p.landscape);return map;
        }
        [MenuItem("Snowrail/聚落与沿线/为残破捕捞船选择现有水面")]
        static void Configure()
        {
            RequireScene();var world=World;var map=Prepared(world);
            var saved=AssetDatabase.LoadAssetAtPath<PcgFishingRemainsProfile>(ProfilePath);
            if(saved){if(world.fishingRemains!=saved)throw new InvalidOperationException("已有废船配置尚未接线，请检查，未覆盖。");PcgFishingRemainsBuilder.Validate(world,map);return;}
            var p=ScriptableObject.CreateInstance<PcgFishingRemainsProfile>();
            p.name="渔村水岸废弃捕捞船";p.prefab=new WinterHumanTraceModels().FishingBoat();p.terrainRevision=world.world.mapSource.Revision;
            bool found=false;
            try
            {
                // Existing lake water is required across the whole tilted hull. No thawing or resource edits.
                foreach(string key in new[]{"RiverValleyVillage","ShoreDwelling","LakeVillage"})
                {
                    p.fishingSettlement=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(WinterRuralTemplates.Folder+"/"+key+"/Site/Appearance.asset");
                    foreach(var c in map.Cells.Where(c=>c.IsLake&&c.Ice==0&&Distance(c,p.fishingSettlement.position)<=p.maximumSettlementDistance).OrderBy(c=>Distance(c,p.fishingSettlement.position)).ThenBy(c=>c.Index))
                    {
                        p.waterCell=c.Index;p.position=new Vector3(c.X,c.LakeSurface+p.waterlineOffset,c.Z);
                        foreach(float yaw in new[]{0f,60f,120f})
                        {
                            p.rotation=new Vector3(-3,yaw,8);
                            if(!PcgFishingRemainsBuilder.Fits(p,map))continue;
                            var bounds=PcgFishingRemainsBuilder.Bounds(p);bounds.center+=world.world.mapSource.RootOffset;
                            bool hit=UnityEngine.Object.FindObjectsOfType<Renderer>().Any(r=>r.enabled&&
                                !r.GetComponentInParent<MapStreamChunk>()&&!r.GetComponentInParent<PcgSandtableBase>()&&
                                !r.GetComponentInParent<PcgFishingRemainsLayer>()&&r.name!=PcgFrozenLakeBuilder.RootName&&
                                Overlap(bounds,r.bounds));
                            if(hit)continue;
                            found=true;break;
                        }
                        if(found)break;
                    }
                    if(found)break;
                }
                if(!found)throw new InvalidOperationException("现有敞水未找到容纳整船且不碰地物的位置，未强行放船。");
                var previous=world.fishingRemains;world.fishingRemains=p;
                try{PcgFishingRemainsBuilder.Validate(world,map);}catch{world.fishingRemains=previous;throw;}
                AssetDatabase.CreateAsset(p,ProfilePath);EditorUtility.SetDirty(world);AssetDatabase.SaveAssets();
                Directory.CreateDirectory(Output);File.WriteAllText(Output+"/fishing-placement.json",JsonUtility.ToJson(p,true));
                Debug.Log("废船水面配置已接线：cell "+p.waterCell+"，下一步保存到现役场景。");
            }
            finally{if(p&&!AssetDatabase.Contains(p))UnityEngine.Object.DestroyImmediate(p);}
        }
        static bool Overlap(Bounds a,Bounds b)=>a.min.x<b.max.x&&a.max.x>b.min.x&&a.min.z<b.max.z&&a.max.z>b.min.z&&a.min.y<b.max.y&&a.max.y>b.min.y;
        [MenuItem("Snowrail/聚落与沿线/将残破捕捞船接入现役沙盘")]
        static void Apply()
        {
            RequireScene();var world=World;if(!world.fishingRemains)throw new InvalidOperationException("先为废船选址。");
            var map=Prepared(world);PcgFishingRemainsBuilder.Validate(world,map);
            string backup=Output+"/boats-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);
            var paths=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}.SelectMany(d=>new[]{"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"}.Select(n=>d+"/"+n+".unity")).ToArray();
            string Name(string path)=>Path.GetFileName(Path.GetDirectoryName(path))+"_"+Path.GetFileName(path);
            foreach(string path in paths)File.Copy(path,backup+"/"+Name(path));
            var changed=new List<string>();
            try
            {
                foreach(string path in paths)
                {
                    var scene=EditorSceneManager.OpenScene(path);world=World;var roots=scene.GetRootGameObjects();
                    if(!world.fishingRemains||!world.fishingRemains.enabled)throw new InvalidOperationException("场景切换后废船源配置缺失或停用，未保存。");
                    var boot=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                    if(boot.world!=world.world||boot.expectedTerrainRevision!=world.world.mapSource.Revision||boot.expectedPlaceFingerprint!=world.places.ContentFingerprint)
                        throw new InvalidOperationException("场景来源不同，未放废船："+path);
                    PcgFishingRemainsBuilder.Install(roots.Single(r=>r.name=="白雪长途世界").transform,world);
                    var installed=roots.SelectMany(r=>r.GetComponentsInChildren<PcgFishingRemainsLayer>(true)).Single();
                    if(installed.profile!=world.fishingRemains||installed.transform.childCount!=1)throw new InvalidOperationException("废船层未正确安装。");
                    EditorSceneManager.MarkSceneDirty(scene);changed.Add(path);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException(path);
                }
                File.WriteAllLines(backup+"/applied.txt",changed.Select(s=>s+": 1 fishing wreck; existing open lake cell "+world.fishingRemains.waterCell+"; no water/resource/event edits."));
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                foreach(string path in changed){File.Copy(backup+"/"+Name(path),path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}throw;
            }
            finally{EditorSceneManager.OpenScene(Main);}
            Debug.Log("残破捕捞船已保存到现役沙盘："+backup);
        }
        [MenuItem("Snowrail/聚落与沿线/查看当前水岸废船")]
        static void Capture()
        {
            RequireScene();var layer=UnityEngine.Object.FindObjectsOfType<PcgFishingRemainsLayer>().Single();var at=layer.transform.GetChild(0).position;
            var go=new GameObject("临时废船取景"){hideFlags=HideFlags.HideAndDontSave};string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");Directory.CreateDirectory(Output+"/views");
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output+"/views");var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
                var chunks=UnityEngine.Object.FindObjectsOfType<MapStreamChunk>();
                WinterTeamViews.Close(camera,chunks,"fishing-wreck",at+new Vector3(8,6,-10),at+Vector3.up*.4f,52);
                var settlement=layer.profile.fishingSettlement.position+World.world.mapSource.RootOffset;var center=(settlement+at)*.5f;
                WinterTeamViews.Close(camera,chunks,"fishing-shore",center+new Vector3(67,85,-72),center,57);
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);UnityEngine.Object.DestroyImmediate(go);}
        }
        [MenuItem("Snowrail/聚落与沿线/读取渔村现有水面")]
        static void Survey()
        {
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var map=p.world.LoadMapData();var notes=new List<string>();
            foreach(string key in new[]{"LakeVillage","RiverValleyVillage","ShoreDwelling"})
            {
                var a=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(WinterRuralTemplates.Folder+"/"+key+"/Site/Appearance.asset");
                var water=map.Cells.Where(c=>(c.IsLake||c.HasWater)&&Distance(c,a.position)<120).OrderBy(c=>Distance(c,a.position)).ToArray();
                notes.Add(key+" center="+a.centerCell+" at="+a.position+" water="+water.Length+" lake="+water.Count(c=>c.IsLake)+" openLake="+water.Count(c=>c.IsLake&&c.Ice==0));
                foreach(var c in water.Where(c=>c.IsLake).Take(1).Concat(water.Where(c=>c.IsLake&&c.Ice==0).Take(4)).Distinct())
                    notes.Add($"  cell={c.Index} x={c.X} z={c.Z} ice={c.Ice} lakeY={c.LakeSurface} distance={Distance(c,a.position)}");
            }
            Directory.CreateDirectory(Output);File.WriteAllLines(Output+"/fishing-water-survey.txt",notes);Debug.Log(string.Join("\n",notes));
        }
        static float Distance(MapCell c,Vector3 at)=>Vector2.Distance(new Vector2(c.X,c.Z),new Vector2(at.x,at.z));
    }
}
