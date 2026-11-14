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
    internal static class WinterPacingStopRegionsInstall
    {
        [MenuItem("Snowrail/旅行节奏/登记两镇站台与入镇路归属")]
        static void Install()
        {
            var open=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||open.isDirty||EditorSceneManager.sceneCount!=1||open.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态接入。");
            string returnTo=open.path;
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var stops=world.settlementStops;
            if(stops==null||stops.Length!=2)throw new InvalidOperationException("需要现役两镇停靠源。");
            string fingerprint=PcgSettlementStopRegions.ContentFingerprint(stops);
            var paths=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}.SelectMany(d=>
                new[]{"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"}.Select(n=>d+"/"+n+".unity")).ToArray();
            string backup=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/stop-regions-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            foreach(var path in paths){string target=Path.Combine(backup,path);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(path,target);}
            try
            {
                foreach(var path in paths)
                {
                    var scene=EditorSceneManager.OpenScene(path);var roots=scene.GetRootGameObjects();
                    var boot=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                    var layers=roots.SelectMany(r=>r.GetComponentsInChildren<PcgSettlementStopLayer>(true)).ToArray();
                    if(boot.world!=world.world||boot.places!=world.places||boot.expectedPlaceFingerprint!=world.places.ContentFingerprint||
                        layers.Length!=stops.Length||stops.Any(s=>layers.Count(l=>l.source==s)!=1))
                        throw new InvalidOperationException("场景来源或停靠外观不同："+path);
                    foreach(var stop in stops)stop.Validate(boot.world,boot.expectedCurveHash,boot.expectedLandscapeFingerprint);
                    boot.settlementStops=stops.ToArray();boot.expectedStopFingerprint=fingerprint;
                    EditorUtility.SetDirty(boot);EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("场景保存失败："+path);
                    File.AppendAllText(backup+"/applied.txt",path+Environment.NewLine);
                }
                File.AppendAllText(backup+"/applied.txt","stopFingerprint="+fingerprint+"\nOnly bootstrap ownership sources updated; no map regeneration.\n");
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
                foreach(var path in paths)File.Copy(Path.Combine(backup,path),path,true);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);throw;
            }
            finally{EditorSceneManager.OpenScene(returnTo);}
            Debug.Log("两镇站台及入镇路归属已登记："+backup);
        }
    }
}
