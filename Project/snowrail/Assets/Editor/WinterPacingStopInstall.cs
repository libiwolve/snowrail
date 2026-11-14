using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class WinterPacingStopInstall
    {
        [MenuItem("Snowrail/旅行节奏/接入两镇停靠与当前行车样段")]
        static void Install()
        {
            var open=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||open.isDirty||EditorSceneManager.sceneCount!=1||open.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态接入。");
            string returnTo=open.path;
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            using var lease=new PcgGenerationAssetLease(world);
            var stops=new[]{"Timber","Supply"}.Select(k=>AssetDatabase.LoadAssetAtPath<PcgSettlementRailStop>(WinterPacingStops.Folder+"/"+k+"/Stop.asset")).ToArray();
            if(stops.Any(s=>!s)||!world.normalJourney||world.settlementStops.Length!=0)throw new InvalidOperationException("停靠源缺失或已接入，请保留现场。");
            var paths=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}.SelectMany(d=>
                new[]{"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"}.Select(n=>d+"/"+n+".unity")).ToArray();
            string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"),backup=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/stop-install-"+stamp);
            var files=paths.Concat(new[]{WinterFoodWorldSource.Presentation,AssetDatabase.GetAssetPath(world.normalJourney)}).Concat(stops.Select(AssetDatabase.GetAssetPath)).ToArray();
            foreach(var file in files){string target=Path.Combine(backup,file);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(file,target);}
            try
            {
                var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
                var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
                PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
                PcgBranchPreparation.Apply(world.branches,world.world,map,rail,world.landscape);
                foreach(var stop in stops)stop.Validate(world.world,rail.File.pHash,world.landscape.ContentFingerprint);
                var plan=JsonUtility.FromJson<WinterPacingSiting.Plan>(File.ReadAllText(WinterPacingSiting.Folder+"/Plan.json"));
                if(plan.targetLegSeconds<=0||!float.IsFinite(plan.targetLegSeconds))throw new InvalidOperationException("站间目标时长无效。");
                world.normalJourney.speed=(stops[1].stopArc-stops[0].stopArc)/plan.targetLegSeconds;
                for(int i=0;i<stops.Length;i++){stops[i].name=i==0?"Timber":"Supply";EditorUtility.SetDirty(stops[i]);}
                world.settlementStops=stops;world.normalJourney.departureStop=stops[0];world.normalJourney.arrivalStop=stops[1];world.normalJourney.Validate();
                EditorUtility.SetDirty(world);EditorUtility.SetDirty(world.normalJourney);AssetDatabase.SaveAssets();
                foreach(var path in paths)
                {
                    var scene=EditorSceneManager.OpenScene(path);var roots=scene.GetRootGameObjects();
                    var boot=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                    if(boot.world!=world.world||boot.expectedPlaceFingerprint!=world.places.ContentFingerprint||boot.expectedCurveHash!=rail.File.pHash)
                        throw new InvalidOperationException("场景来源已变化："+path);
                    var root=roots.Single(r=>r.name=="白雪长途世界").transform;
                    string folder=Path.GetDirectoryName(path).Replace('\\','/')+"/StopForest/"+stamp+"/"+Path.GetFileNameWithoutExtension(path);
                    string relative="StopForest/"+stamp+"/"+Path.GetFileName(Path.GetDirectoryName(path))+"/"+Path.GetFileNameWithoutExtension(path);
                    PcgSettlementStopBuilder.BuildInto(root,world,surface,rail.File.pHash,folder,relative);
                    EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("场景保存失败："+path);
                    File.AppendAllText(backup+"/applied.txt",path+Environment.NewLine);
                }
                File.AppendAllText(backup+"/applied.txt",$"Normal main scene now starts at {stops[0].stationId} {stops[0].stopArc:F3} and ends at {stops[1].stationId} {stops[1].stopArc:F3}; speed={world.normalJourney.speed}; estimate={(stops[1].stopArc-stops[0].stopArc)/world.normalJourney.speed:F3}s plus braking. Original world station table and classroom journey retained. Full route connectivity not published.\n");
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
                foreach(var file in files)File.Copy(Path.Combine(backup,file),file,true);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);throw;
            }
            finally{EditorSceneManager.OpenScene(returnTo);}
            Debug.Log("两镇停靠台、入镇雪路及主场景站间样段已接入："+backup);
        }
    }
}
