using System;
using System.IO;
using System.Linq;
using System.Text;
using Snowrail.Exploration;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>Read the published map recipe without rebuilding any sandtable visuals.</summary>
    public static class ExpeditionTerrainWorldSamples
    {
        [MenuItem("Snowrail/探险/从现役沙盘采集多地形样例")]
        public static void Capture()
        {
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."));
            string output=Path.Combine(root,"Art/Generated/ExpeditionTerrain");Directory.CreateDirectory(output);
            string folder="Assets/Art/ExpeditionTerrainContexts";Directory.CreateDirectory(folder);
            var receipt=new StringBuilder();
            try
            {
                if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterFoodWorldSourceV01/Presentation.asset");
                if(!p)throw new Exception("缺少现役沙盘配方");
                foreach(var stop in p.settlementStops)Debug.Log("[采样依赖] stop="+(stop?stop.name:"NULL")+" places="+(stop&&stop.places?stop.places.name:"NULL")+" appearance="+(stop&&stop.appearance?stop.appearance.name:"NULL"));
                var service=new GameObject("ReadOnlyMapData").AddComponent<PcgMapSystem>();service.enabled=false;
                service.transform.position=p.world.mapSource.RootOffset;service.mapSource=p.world.mapSource;service.generationSettings=p.world.settings;
                typeof(PcgMapSystem).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(service,null);
                var boot=new GameObject("ReadOnlyWorld").AddComponent<PcgWorldBootstrap>();
                boot.world=p.world;boot.mapSystem=service;boot.surfaceProfile=p.sharedSurface;boot.landscape=p.landscape;
                boot.expectedLandscapeFingerprint=p.landscape?p.landscape.ContentFingerprint:null;
                boot.places=p.places;boot.expectedPlaceFingerprint=p.places?p.places.ContentFingerprint:null;
                boot.settlementStops=p.settlementStops;boot.expectedStopFingerprint=PcgSettlementStopRegions.ContentFingerprint(p.settlementStops);
                boot.exploration=p.exploration;boot.branches=p.branches;boot.expectedBranchFingerprint=PcgBranchPreparation.ContentFingerprint(p.branches);
                boot.localRadiation=p.localRadiation;boot.expectedRadiationFingerprint=p.localRadiation?p.localRadiation.ContentFingerprint:null;
                boot.consumers=new GameObject("NoVisualConsumers");boot.consumers.SetActive(false);typeof(PcgWorldBootstrap).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(boot,null);
                if(!boot.IsReady)throw new Exception(boot.Failure??"世界查询未就绪");
                var data=service.Data;var art=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(ExpeditionSurfaceArtBuilder.Path);
                string[] biomeNames={"地热温泉","冰川冰原","碎石坡","风吹雪脊","雪松林","落叶松林","白桦林","阔叶枫林","冻沼泥炭","冻土苔原"};
                string[] files={"Geothermal","Glacier","GravelSlope","WindRidge","PineForest","LarchForest","BirchForest","BroadleafForest","PeatBog","Tundra"};
                for(int kind=0;kind<biomeNames.Length;kind++)
                {
                    int biomeIndex=Array.FindIndex(p.world.settings.biome.rules,r=>r!=null&&r.name==biomeNames[kind]);
                    if(biomeIndex<0)throw new Exception("沙盘缺少群落 "+biomeNames[kind]);
                    var candidates=data.Cells.Where(c=>c.Biome==biomeIndex&&!c.HasWater&&!c.IsLake&&c.Neighbours.Length==6)
                        .OrderBy(c=>unchecked((uint)c.Index*2654435761u)).Take(400).ToArray();
                    PcgExplorationContext context=null;ExpeditionMapPlan plan=null;ExpeditionMapReport result=null;
                    foreach(var cell in candidates)
                    {
                        if(!service.TryGetLocalPosition(service.HexOf(cell.Index),out var local))continue;
                        var world=service.Root.TransformPoint(local);if(!boot.Locations.AtWorldPosition(world).CanRequestExploration)continue;
                        var candidate=boot.LocalArea.CaptureExploration(world,12,Vector2.zero,Vector2.up,.7f,"expedition-surface-v2",42);
                        if(candidate.Area.MissingCellCount>0)continue;
                        if(candidate.Area.Cells.Count(c=>c.BiomeName==biomeNames[kind])<12)continue;
                        var candidatePlan=ExpeditionMapPlanner.Build(candidate,ExpeditionTerrainRules.Default(),out var candidateReport);
                        if(candidatePlan==null||!candidateReport.Passed)continue;
                        context=candidate;plan=candidatePlan;result=candidateReport;break;
                    }
                    bool surfaceOnly=false;
                    if(context==null)
                    {
                        // Preserve the actual rejection for steep/occupied terrain; surface preview is not permission to enter.
                        foreach(var cell in candidates)
                        {
                            if(!service.TryGetLocalPosition(service.HexOf(cell.Index),out var local))continue;
                            context=boot.LocalArea.CaptureExploration(service.Root.TransformPoint(local),12,Vector2.zero,Vector2.up,.7f,"expedition-surface-v2",42);
                            break;
                        }
                        if(context==null){receipt.AppendLine(files[kind]+": unavailable (no actual source cells)");continue;}
                        plan=new ExpeditionMapPlan{GridW=424,GridH=272,MapWidth=25.46f,MapLength=16.26f,Rules=ExpeditionTerrainRules.Default()};
                        ExpeditionContextSurface.Populate(context,plan);surfaceOnly=true;
                    }
                    ExpeditionTerrainIntegrationCheck.AssertFacts(context,plan);
                    File.WriteAllText(folder+"/"+files[kind]+".json",context.ToJson(true));
                    var texture=ExpeditionSurfaceBaker.Bake(plan,art,1536,984,(u,v)=>new Color(.91f,.89f,.83f));
                    File.WriteAllBytes(Path.Combine(output,files[kind]+"-surface.png"),texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
                    receipt.AppendLine(files[kind]+": actual map cell="+context.Area.CenterCell+" nodes="+plan.Nodes.Count+" water="+plan.Theme.Count(t=>t==11)+" mountain="+plan.Feature.Count(t=>t==1)+" mode="+(surfaceOnly?"surface-only; entry="+context.Area.Rejection:"playable; hard="+result.HardViolationCount));
                    Debug.Log("[沙盘地形采样] "+files[kind]+" PASS");
                }
                receipt.AppendLine("Source: WinterFoodWorldSourceV01/Presentation.asset; runtime bootstrap/query; no source or visual sandtable mutation.");
                File.WriteAllText(Path.Combine(output,"world-samples-check.txt"),receipt.ToString());AssetDatabase.Refresh();
            }
            catch(Exception e)
            {
                File.WriteAllText(Path.Combine(output,"world-samples-check.txt"),receipt+Environment.NewLine+"FAIL: "+e);
                Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;
            }
        }
    }
}
