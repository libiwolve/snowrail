using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterBasinScene
    {
        const string Source=WinterUnifiedWorldGeneration.ScenePath;
        const string Art=WinterFoodSanctuaryAssets.Folder+"/Placed";
        const string Local="Assets/LocalWinterFoodBasinV01";
        const string Relative="WinterFoodBasinV01";
        public const string ScenePath=Local+"/FoodBasin.unity";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [Serializable] internal sealed class Report
        {
            public string scope="Saved sandbox exterior candidate. New rim is not yet a published source-world terrain version; train disabled. Railway branch, production balance, runtime query and full source generation remain separate.";
            public string sourceHash,deltaHash,appearanceGuid;
            public int centerCell,modules,reservedCells,terrainChunks,forestChunks,removedTrees,changedCells;
            public Vector3 position;
            public bool sourceUnchanged,savedReopened;
        }
        public static void Build()
        {
            try
            {
                if(Directory.Exists(Local)||Directory.Exists(Art))throw new IOException("保留已有盆地候选，请勿覆盖。");
                var report=new Report{sourceHash=PcgGenerationFingerprint.HashFile(Source)};
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var scene=EditorSceneManager.OpenScene(Source);PcgSavedWorldScene.Verify(scene);
                    var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                    var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                    var baseline=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
                    string basinPath=WinterFoodSanctuaryAssets.Folder+"/Basin.asset";
                    var basin=AssetDatabase.LoadAssetAtPath<PcgBasinProfile>(basinPath);
                    if(!basin){basin=ScriptableObject.CreateInstance<PcgBasinProfile>();AssetDatabase.CreateAsset(basin,basinPath);AssetDatabase.SaveAssets();}
                    var terrain=WinterBasinTerrain.Build(map,p,basin,baseline,landscape);report.changedCells=terrain.changed.Count;
                    PcgPlacePreparation.Apply(p.places,p.world,map,baseline,rail.File.pHash,stations.SourceHash,p.landscape);
                    var request=Object.Instantiate(AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(WinterFoodSanctuaryAssets.Folder+"/SanctuaryRequest.asset"));
                    var definition=Object.Instantiate(request.definition);definition.heating=SettlementHeat.SharedBoiler;
                    definition.notes+=" Basin A has no verified geothermal source. Maintained shared heating using regional fuel is the current exterior proposal; no crop yield or energy balance is claimed.";
                    request.definition=definition;
                    Debug.Log("盆地：正在拟合实际农业区占地");
                    var fitted=WinterFoodSanctuarySiting.Fit(map,terrain.surface,basin,request,out var composition);
                    Directory.CreateDirectory(Local);Directory.CreateDirectory(Art);AssetDatabase.Refresh();
                    PcgSiteAppearance appearance;
                    try
                    {
                        AssetDatabase.CreateAsset(definition,Art+"/Definition.asset");AssetDatabase.CreateAsset(request,Art+"/Request.asset");AssetDatabase.CreateAsset(composition,Art+"/Composition.asset");
                        var zones=fitted.footprints.Select(b=>new PcgSiteZone{purpose="种植/住宅/粮仓/雪径实际占地",bounds=b}).ToArray();
                        var ids=PcgFootprintCells.Cover(map,zones.Select(z=>z.bounds),new[]{request.siteId});
                        if(ids.Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake||map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z)))throw new Exception("贴地后的农区碰到水面或现有占地。");
                        var origin=fitted.root.transform.position;fitted.root.transform.position=Vector3.zero;
                        var prefab=PrefabUtility.SaveAsPrefabAsset(fitted.root,Art+"/Sanctuary.prefab");
                        appearance=ScriptableObject.CreateInstance<PcgSiteAppearance>();appearance.centerCell=request.siteId;appearance.position=origin;
                        appearance.prefab=prefab;appearance.zones=zones;appearance.reservedCells=ids;AssetDatabase.CreateAsset(appearance,Art+"/Appearance.asset");
                        var root=new GameObject("粮食盆地_外观候选");root.transform.position=p.world.mapSource.RootOffset;
                        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);go.transform.localPosition=origin;
                        var layer=root.AddComponent<PcgSettlementExteriorLayer>();layer.revision=p.world.mapSource.Revision;layer.requests=new[]{request};layer.appearances=new[]{appearance};
                        report.centerCell=request.siteId;report.position=origin;report.modules=composition.modules.Length;report.reservedCells=ids.Length;
                        report.appearanceGuid=AssetDatabase.AssetPathToGUID(Art+"/Appearance.asset");
                        File.WriteAllLines(Path.Combine(Output,"grounding.txt"),fitted.notes);
                    }
                    finally{Object.DestroyImmediate(fitted.root);}
                    var lines=new[]{"cell,delta"}.Concat(terrain.delta.OrderBy(v=>v.Key).Select(v=>v.Key+","+v.Value.ToString("R",CultureInfo.InvariantCulture)));
                    File.WriteAllLines(Art+"/delta.csv",lines);report.deltaHash=PcgGenerationFingerprint.HashFile(Art+"/delta.csv");
                    RebuildEnvironment(map,p,terrain,report);
                    report.removedTrees=PcgSiteForestExclusion.Apply(new[]{appearance},Local+"/FarmForest",Relative+"/FarmForest");
                    var boot=Object.FindObjectOfType<PcgWorldBootstrap>();boot.enabled=false;boot.consumers.SetActive(false);boot.mapSystem.enabled=false;
                    foreach(var cameraRig in Object.FindObjectsOfType<PcgTrainJourneyCamera>())cameraRig.enabled=false;
                    AssetDatabase.SaveAssets();
                    if(!EditorSceneManager.SaveScene(scene,ScenePath,true))throw new IOException("盆地候选保存失败。");
                    EditorSceneManager.OpenScene(ScenePath);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                    report.savedReopened=Object.FindObjectsOfType<PcgSettlementExteriorLayer>().Any(l=>l.appearances.Contains(appearance));
                    report.sourceUnchanged=report.sourceHash==PcgGenerationFingerprint.HashFile(Source);
                    if(!report.savedReopened||!report.sourceUnchanged)throw new Exception("候选重开丢失或原场景改变。");
                    var cam=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();var at=appearance.position+p.world.mapSource.RootOffset;
                    WinterTeamViews.Close(cam,chunks,"farm",at+new Vector3(-62,55,-75),at+Vector3.up*2,55);
                    WinterTeamViews.Close(cam,chunks,"basin",new Vector3(basin.centre.x,145,basin.centre.y-280)+p.world.mapSource.RootOffset,at+Vector3.up*10,61);
                    WinterTeamViews.Close(cam,chunks,"crops",at+new Vector3(-28,8,-28),at+new Vector3(-13,1,-11),60);
                    File.WriteAllText(Path.Combine(Output,"result.json"),JsonUtility.ToJson(report,true));
                    File.WriteAllText(Path.Combine(Output,"saved.txt"),ScenePath+"; saved/reopened candidate; shared V04b surface plus protected basin rim; same near/far retained trees regrounded; 25 modules; no train/rail branch/interiors/production simulation.");
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        internal static void RebuildEnvironment(MapData map,PcgWorldPresentation p,WinterBasinTerrain.Result terrain,Report report,string local=Local,string relative=Relative)
        {
            var ring=new HashSet<int>(terrain.changed);for(int pass=0;pass<3;pass++)foreach(int id in ring.ToArray())foreach(int n in map.Cells[id].Neighbours)ring.Add(n);
            int size=p.chunkCells,columns=Mathf.CeilToInt(map.Cols/(float)size);
            var tiles=new HashSet<int>(ring.Select(id=>(id/map.Cols/size)*columns+(id%map.Cols/size)));
            Directory.CreateDirectory(local+"/Terrain");Directory.CreateDirectory(local+"/Forest");AssetDatabase.Refresh();
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();
            foreach(var chunk in chunks.Where(c=>c.relativeFile.Contains("/Terrain/")))
            {
                int tile=int.Parse(chunk.name.Substring(7));if(!tiles.Contains(tile))continue;
                int col=tile%columns*size,row=tile/columns*size;float floor=map.MinHeight-p.world.settings.terrain.skirtDepth;
                var near=PcgProtectedTerrainGeometry.Detail(terrain.surface,col,row,size,floor,chunk.name);
                var far=PcgProtectedTerrainOverview.Build(terrain.surface,p.sharedSurface,col,row,size,floor,chunk.name+"Overview",out _);
                var halo=PcgProtectedTerrainGeometry.Detail(terrain.surface,Mathf.Max(0,col-2),Mathf.Max(0,row-2),size+4,floor,"halo");
                var normals=new PcgTerrainNormalField(new[]{halo});Object.DestroyImmediate(halo);
                foreach(var mesh in new[]{near,far}){PcgTerrainMeshAppearance.Apply(mesh,map,p,normals);normals.Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);}
                AssetDatabase.CreateAsset(far,local+"/Terrain/"+far.name+".asset");chunk.relativeFile=relative+"/Terrain/"+chunk.name+".bytes";
                chunk.meshBytes=MapMeshWriter.Write(near,Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile);chunk.overview.GetComponent<MeshFilter>().sharedMesh=far;
                var bounds=near.bounds;bounds.Encapsulate(far.bounds);bounds.Expand(.002f);chunk.localBounds=bounds;Object.DestroyImmediate(near);report.terrainChunks++;
            }
            foreach(var chunk in chunks.Where(c=>c.forestInstances))
            {
                int tile=int.Parse(chunk.name.Substring(6));if(!tiles.Contains(tile))continue;
                var data=MapForestFile.Read(Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile,48L<<20,chunk.forestInstances.revision);
                var trees=PcgForestScatter.Ground(map,data.trees,p.vegetation,terrain.surface);
                // Candidate keeps existing ecological identities; full suitability regeneration follows the new terrain publication.
                var far=PcgForestAngleCards.Build(trees,chunk.name+"Overview");AssetDatabase.CreateAsset(far,local+"/Forest/"+far.name+".asset");
                chunk.relativeFile=relative+"/Forest/"+chunk.name+".bytes";chunk.meshBytes=MapForestWriter.Write(trees,chunk.forestInstances.revision,Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile);
                chunk.overview.GetComponent<MeshFilter>().sharedMesh=far;var bounds=far.bounds;
                foreach(var tree in trees){var b=chunk.forestInstances.Model(tree.palette,tree.variant).bounds;float scale=tree.height/chunk.forestInstances.referenceHeight;bounds.Encapsulate(new Bounds(tree.position+b.center*scale,b.size*scale));}
                chunk.localBounds=bounds;report.forestChunks++;
            }
        }
        [MenuItem("Snowrail/聚落/打开粮食盆地候选")]
        public static void Open(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}
    }
}
