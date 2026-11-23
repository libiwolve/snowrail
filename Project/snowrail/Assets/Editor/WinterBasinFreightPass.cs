using System;
using System.IO;
using System.Linq;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterBasinFreightPass
    {
        const string Art="Assets/Art/WinterFoodFreightPassV02";
        const string Local="Assets/LocalWinterFoodFreightPassV02";
        public const string ScenePath=Local+"/FoodBasinFreightPass.unity";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [Serializable] sealed class Receipt
        {
            public string scope="Saved exterior basin with a pass along supplied Proposed branch-01. No branch rails or train integration; terminal and junction corrections pending DS. Existing crop placement preserved.";
            public string previousSceneHash,newDeltaHash,curveHash;
            public int changedCells,terrainChunks,forestChunks;
            public bool previousSceneUnchanged,savedReopened;
        }
        public static void Build()
        {
            try
            {
                if(Directory.Exists(Art)||Directory.Exists(Local))throw new IOException("保留已有货运山口候选，不覆盖。");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
                var report=new Receipt{previousSceneHash=PcgGenerationFingerprint.HashFile(WinterBasinScene.ScenePath)};
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var scene=EditorSceneManager.OpenScene(WinterBasinScene.ScenePath);PcgSavedWorldScene.Verify(scene);
                    var map=p.world.LoadMapData();var rails=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rails);
                    var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rails.File.pHash,stations.SourceHash);
                    var baseline=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
                    Directory.CreateDirectory(Art);Directory.CreateDirectory(Local);
                    File.Copy(Environment.GetEnvironmentVariable("SNOWRAIL_BRANCH_INPUT"),Art+"/grain-branch-proposed.json",false);
                    AssetDatabase.Refresh();
                    var basin=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgBasinProfile>(WinterFoodSanctuaryAssets.Folder+"/Basin.asset"));
                    basin.freightCorridor=AssetDatabase.LoadAssetAtPath<TextAsset>(Art+"/grain-branch-proposed.json");
                    if(!basin.freightCorridor)throw new Exception("候选曲线导入失败。");
                    basin.corridorHalfWidth=10;basin.corridorShoulderWidth=28;AssetDatabase.CreateAsset(basin,Art+"/Basin.asset");
                    var result=WinterBasinTerrain.Build(map,p,basin,baseline,landscape);
                    var old=File.ReadLines(WinterFoodSanctuaryAssets.Folder+"/Placed/delta.csv").Skip(1).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Split(','))
                        .ToDictionary(a=>int.Parse(a[0]),a=>float.Parse(a[1],CultureInfo.InvariantCulture));
                    result.changed.Clear();
                    foreach(int id in old.Keys.Concat(result.delta.Keys).Distinct())
                    {old.TryGetValue(id,out float a);result.delta.TryGetValue(id,out float b);if(Mathf.Abs(a-b)>.00001f)result.changed.Add(id);}
                    // The farm remains in the old unraised basin floor; reject any accidental change beneath it.
                    var farm=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(WinterFoodSanctuaryAssets.Folder+"/Placed/Appearance.asset");
                    if(farm.reservedCells.Any(id=>result.changed.Contains(id)))throw new Exception("山口改变了已贴地农区，需要重新拟合，停止保存。");
                    var environment=new WinterBasinScene.Report();
                    WinterBasinScene.RebuildEnvironment(map,p,result,environment,Local,"WinterFoodFreightPassV02");
                    report.changedCells=result.changed.Count;report.terrainChunks=environment.terrainChunks;report.forestChunks=environment.forestChunks;
                    File.WriteAllLines(Art+"/delta.csv",new[]{"cell,delta"}.Concat(result.delta.OrderBy(v=>v.Key).Select(v=>v.Key+","+v.Value.ToString("R",CultureInfo.InvariantCulture))));
                    report.newDeltaHash=PcgGenerationFingerprint.HashFile(Art+"/delta.csv");report.curveHash=PcgGenerationFingerprint.HashFile(Art+"/grain-branch-proposed.json");
                    AssetDatabase.SaveAssets();
                    if(!EditorSceneManager.SaveScene(scene,ScenePath,true))throw new IOException("货运山口场景保存失败。");
                    scene=EditorSceneManager.OpenScene(ScenePath);PcgSavedWorldScene.Verify(scene);
                    report.savedReopened=Object.FindObjectsOfType<PcgSettlementExteriorLayer>().Any(l=>l.appearances.Contains(farm));
                    report.previousSceneUnchanged=PcgGenerationFingerprint.HashFile(WinterBasinScene.ScenePath)==report.previousSceneHash;
                    if(!report.savedReopened||!report.previousSceneUnchanged)throw new Exception("候选重开或基线保护检查失败。");
                    var cam=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();var offset=p.world.mapSource.RootOffset;
                    WinterTeamViews.Close(cam,chunks,"freight-pass",offset+new Vector3(511,74,331),offset+new Vector3(377,8,408),59);
                    WinterTeamViews.Close(cam,chunks,"basin",offset+new Vector3(242,145,245),offset+farm.position+Vector3.up*10,61);
                    File.WriteAllText(Path.Combine(Output,"receipt.json"),JsonUtility.ToJson(report,true));
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        [MenuItem("Snowrail/聚落/打开粮食盆地货运山口")]
        public static void Open(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}
    }
}
