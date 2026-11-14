using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class MainTurnoutExterior
    {
        const string Folder="Assets/LocalWinterFoodWorldV01/";
        static readonly string[] Files={"G1cSnowJourney.unity","G1cClassroomDemo.unity","G1cExplorationJourney.unity","GrainDelivery.unity"};
        [MenuItem("Snowrail/更新当前粮运道岔外观",false,5)]
        public static void Apply()
        {
            var original=SceneManager.GetActiveScene();
            if(Application.isPlaying||SceneManager.sceneCount!=1||!Files.Contains(Path.GetFileName(original.path))||!original.path.StartsWith(Folder)||original.isDirty)
                throw new InvalidOperationException("请在单个、已保存的当前长途场景的编辑模式使用。");
            string originalPath=original.path,output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/turnout");
            Directory.CreateDirectory(output);var receipts=new List<string>();
            var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var backup=Path.Combine(output,"backups",DateTime.Now.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(backup);
            foreach(string file in Files)File.Copy(Folder+file,Path.Combine(backup,file),false);
            using(var held=new PcgGenerationAssetLease(recipe))try{
                if(!recipe.turnoutScenery){
                    var kit=WinterTurnoutModels.Install();recipe.turnoutScenery=kit;
                    EditorUtility.SetDirty(recipe);AssetDatabase.SaveAssets();
                }
                var map=recipe.world.LoadMapData();var rail=recipe.world.LoadFinalRail(map);var stations=recipe.world.LoadStations(map,rail);
                var land=recipe.landscape.Read(map,recipe.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                var ground=new MapProtectedSurface(map,recipe.sharedSurface,land.Delta);
                PcgPlacePreparation.Apply(recipe.places,recipe.world,map,ground,rail.File.pHash,stations.SourceHash,recipe.landscape);
                PcgBranchPreparation.Apply(recipe.branches,recipe.world,map,rail,recipe.landscape);
                foreach(string file in Files){
                    var scene=EditorSceneManager.OpenScene(Folder+file);
                    recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
                    if(!recipe.turnoutScenery)throw new InvalidDataException("道岔配置在打开场景后缺失。");
                    PcgSavedWorldScene.Verify(scene);
                    var layer=Object.FindObjectsOfType<PcgBranchExteriorLayer>().Single();
                    if(layer.configuration!=recipe.branches.Single())throw new InvalidDataException("不是本配方的支线。");
                    var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                    var old=layer.transform.Find(WinterTurnoutPlacement.RootName);
                    if(old)Object.DestroyImmediate(old.gameObject);
                    WinterTurnoutPlacement.Build(recipe,ground,rail,layer,chunks.Where(c=>c.forestInstances).ToArray());
                    var installed=layer.transform.Find(WinterTurnoutPlacement.RootName);
                    if(recipe.turnoutScenery.show&&(!installed||installed.childCount!=2))throw new InvalidDataException("两件设备未挂到目标场景，停止保存。");
                    if(file==Files[0]&&installed)Photos(layer,chunks,rail,output);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("道岔场景保存失败："+file);
                    var reopened=EditorSceneManager.OpenScene(Folder+file);
                    var saved=Object.FindObjectOfType<PcgBranchExteriorLayer>().transform.Find(WinterTurnoutPlacement.RootName);
                    if(recipe.turnoutScenery.show){
                        var kit=recipe.turnoutScenery;
                        if(!saved||saved.childCount!=2||PrefabUtility.GetCorrespondingObjectFromSource(saved.GetChild(0).gameObject)!=kit.warningBoard||
                           PrefabUtility.GetCorrespondingObjectFromSource(saved.GetChild(1).gameObject)!=kit.switchStand)
                            throw new InvalidDataException("保存的道岔模型不完整。");
                    }else if(saved)throw new InvalidDataException("已关闭道岔装饰但保留了对象。");
                    receipts.Add(file+" "+PcgSavedWorldScene.Verify(reopened)+(saved?" "+saved.GetChild(0).position+" / "+saved.GetChild(1).position:" off"));
                }
                File.WriteAllLines(output+"/applied.txt",receipts);Debug.Log("粮运道岔外观已更新："+output);
            }catch(Exception e){File.WriteAllText(output+"/error.txt",e.ToString());throw;}
            finally{EditorSceneManager.OpenScene(originalPath);}
        }

        static void Photos(PcgBranchExteriorLayer layer,MapStreamChunk[] chunks,Snowrail.Train.RailCurveSource rail,string output){
            var doc=layer.configuration.Read(rail);var track=WinterTurnoutPlacement.Trunk(rail,doc);
            Vector3 At(float lead)=>track.PositionAt(doc.junction.sArc+lead)+rail.RootOffset;
            var equipment=layer.transform.Find(WinterTurnoutPlacement.RootName);
            string prev=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var go=new GameObject("道岔观察镜头"){hideFlags=HideFlags.HideAndDontSave};
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                var board=equipment.GetChild(0);var stand=equipment.GetChild(1);
                var driver=At(Vector3.Distance(board.position,At(0))+12)+Vector3.up*2.4f;
                WinterTeamViews.Close(cam,chunks,"01-warning",driver,board.position+Vector3.up*1.65f,54);
                WinterTeamViews.Close(cam,chunks,"02-fork",At(13)+Vector3.up*2.4f,At(-12)+Vector3.up*.6f,61);
                WinterTeamViews.Close(cam,chunks,"03-machine",stand.position+stand.forward*3.1f+stand.right*1.5f+Vector3.up*1.65f,stand.position+Vector3.up*.65f,50);
                var xy=(At(4)-At(-4)).normalized;var side=Vector3.Cross(Vector3.up,xy);
                WinterTeamViews.Close(cam,chunks,"04-layout",At(-12)+side*18+xy*23+Vector3.up*24,At(-14),60);
            }finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prev);Object.DestroyImmediate(go);}
        }
    }
}
