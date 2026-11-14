using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Build a regional surface into a copy of the drivable scene. Rail, stations,
    // trains, stream controllers and unaffected payloads stay attached in-place.
    public static class PcgLakeBankDrive
    {
        const string Folder="Assets/LocalSandboxCache/LakeBankDrive";
        public const string ScenePath=Folder+"/CulvertPass.unity";
        public const string Cache="P1CulvertPass/";
        public static void Build()
        {
            string output=Environment.GetEnvironmentVariable("P1_BANK_DRIVE");
            try{
                string bytes=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",Cache);
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||Directory.Exists(Folder)||Directory.Exists(bytes)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Fresh independent output required.");
                string before=PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath);
                var scene=EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var prior=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/LocalSandboxCache/LakeBankShoulderGuarded/LakeBankShoulder.asset");
                if(!p||!prior||prior.world!=p.world||!prior.sharedTopNormals||prior.lakeBankClearance<=0)throw new Exception("Missing shared guarded recipe");
                Directory.CreateDirectory(Folder);Directory.CreateDirectory(bytes);AssetDatabase.Refresh();
                var recipe=Object.Instantiate(prior);recipe.name="CulvertSurface";recipe.regionCentre=new Vector2(210,115);
                recipe.regionInnerRadius=24;recipe.regionOuterRadius=39;recipe.surroundings=p.sharedSurface;
                AssetDatabase.CreateAsset(recipe,Folder+"/CulvertSurface.asset");
                var map=p.world.LoadMapData();p.world.LoadFinalRail(map);
                var surface=new MapProtectedSurface(map,recipe);
                var chunks=Object.FindObjectsOfType<MapStreamChunk>().ToDictionary(c=>c.relativeFile);
                int cells=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)cells);
                var center=PcgWorldTerrainGeometry.SampleCell(map,recipe.regionCentre.x,recipe.regionCentre.y);
                int row=center.Index/map.Cols/cells,col=center.Index%map.Cols/cells;
                int terrain=0,forests=0,trees=0,perimeter=0;float floor=map.MinHeight-p.world.settings.terrain.skirtDepth;
                var files=new List<string>();
                for(int r=row-1;r<=row+1;r++)for(int c=col-1;c<=col+1;c++){
                    int x=c*cells,z=r*cells,id=r*cols+c;string number=id.ToString("D4");
                    var block=chunks["P1SharedSurface/Terrain"+number+".bytes"];
                    var original=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",block.relativeFile));
                    var previous=new HashSet<Vector3>(original.vertices);
                    for(int b=0;b<cells;b++){
                        if(r==row-1)Edge(x+b,z);if(r==row+1)Edge(x+b,z+cells-1);
                        if(c==col-1)Edge(x,z+b);if(c==col+1)Edge(x+cells-1,z+b);
                    }
                    void Edge(int ix,int iz){
                        int cell=iz*map.Cols+ix;
                        for(int k=0;k<6;k++){
                            var point=surface.Corner(cell,k);
                            if(Vector2.Distance(recipe.regionCentre,new Vector2(point.x,point.z))<=recipe.regionOuterRadius+2||!previous.Contains(point))throw new Exception("Local replacement changed old edge: "+cell+" / "+point);
                            perimeter++;
                        }
                    }
                    var near=PcgProtectedTerrainGeometry.Detail(surface,x,z,cells,floor,"Terrain"+number);
                    var far=PcgProtectedTerrainOverview.Build(surface,recipe,x,z,cells,floor,"Terrain"+number+"Overview",out _);
                    var halo=PcgProtectedTerrainGeometry.Detail(surface,x-1,z-1,cells+2,floor,"Normal halo");
                    var field=new PcgTerrainNormalField(new[]{halo});Object.DestroyImmediate(halo);
                    foreach(var mesh in new[]{near,far}){PcgTerrainMeshAppearance.Apply(mesh,map,p);field.Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);}
                    PcgTerrainMeshAppearance.PrepareOverview(far,p.terrainMaterial);
                    Install(block,near,far);terrain++;
                    var vegetation=p.vegetation;
                    var planted=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,p.world.settings.biome,vegetation,x,z,cells,cells),vegetation);
                    bool existed=chunks.TryGetValue("P1SharedSurface/Forest/Forest"+number+".bytes",out var wood);
                    if(existed!=(planted.Count>0))throw new Exception("Forest occupancy differs from daily world: "+number);
                    if(!existed)continue;
                    var rooted=PcgForestScatter.Ground(map,planted,vegetation,surface);
                    Install(wood,PcgWorldForest.Detail(rooted,vegetation,"Forest"+number),PcgWorldForest.Overview(rooted,"Forest"+number+"Overview",surface));forests++;trees+=rooted.Count;
                }
                void Install(MapStreamChunk chunk,Mesh near,Mesh far){
                    var bounds=near.bounds;bounds.Encapsulate(far.bounds);
                    string rel=Cache+near.name+".bytes";
                    long count=MapMeshWriter.Write(near,Path.Combine(Application.streamingAssetsPath,"WildernessChunks",rel));
                    var controller=chunk.GetComponentInParent<MapStreamController>();
                    if(!controller||count>controller.profile.maxMeshMiB*1048576L)throw new Exception("Mesh exceeds its stream budget: "+rel);
                    AssetDatabase.CreateAsset(far,Folder+"/"+far.name+".asset");
                    chunk.overview.GetComponent<MeshFilter>().sharedMesh=far;chunk.relativeFile=rel;chunk.meshBytes=count;chunk.localBounds=bounds;
                    files.Add(rel);Object.DestroyImmediate(near);
                }
                AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("Cannot save drivable copy");
                EditorSceneManager.OpenScene(ScenePath);var reopened=Object.FindObjectsOfType<MapStreamChunk>();
                if(!Object.FindObjectOfType<PcgTrainJourney>(true)||reopened.Length!=chunks.Count||forests==0||!reopened.Where(c=>c.relativeFile.StartsWith(Cache)).Select(c=>c.relativeFile).OrderBy(v=>v).SequenceEqual(files.OrderBy(v=>v))||PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath)!=before)throw new Exception("Scene identity or replay bindings changed.");
                File.WriteAllText(Path.Combine(output,"baked.txt"),$"Reopened {ScenePath}. {terrain} terrain, {forests} forests, {trees} trees; {perimeter} outer perimeter vertices checked against stored daily geometry. {chunks.Count-files.Count} original payload references retained. Daily scene SHA {before}. Source {Folder}/CulvertSurface.asset. No driving claim from bake alone.");
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"bake-failed.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        public static void DriveExisting(){
            string output=Environment.GetEnvironmentVariable("P1_BANK_DRIVE");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required");
                bool completeWater=Environment.GetEnvironmentVariable("P1_COMPLETE_WATER")=="1";
                string targetScene=completeWater?PcgNaturalWaterWorld.ScenePath:ScenePath;
                string prefix=completeWater?"P1NaturalWaterV2/":Cache;
                int expected=18;
                if(completeWater){
                    var completed=JsonUtility.FromJson<Completion>(File.ReadAllText(PcgNaturalWaterWorld.Folder+"/complete.json"));
                    if(completed.sourceSceneSha!=PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath))throw new Exception("Original world changed after upgrade");
                    expected=completed.terrain+completed.forest;if(expected<=0)throw new Exception("Incomplete upgrade");
                }
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                var original=Object.FindObjectsOfType<MapStreamChunk>(true).ToDictionary(c=>c.relativeFile,c=>c.meshBytes);
                var scene=EditorSceneManager.OpenScene(targetScene);
                var j=Object.FindObjectOfType<PcgTrainJourney>(true);var chunks=Object.FindObjectsOfType<MapStreamChunk>(true);
                if(!j||!j.world||j.world.consumers!=j.gameObject||j.gameObject.activeSelf||original.Count!=chunks.Length)throw new Exception("World consumer or layer count is invalid");
                var view=Object.FindObjectOfType<PcgTrainJourneyCamera>(true);int changed=0;
                foreach(var c in chunks){
                    string rel=c.relativeFile;bool local=rel.StartsWith(prefix);
                    string key=local?"P1SharedSurface/"+(Path.GetFileName(rel).StartsWith("Forest")?"Forest/":"")+Path.GetFileName(rel):rel;
                    if(!original.TryGetValue(key,out long size)||!c.overview||!c.overview.GetComponent<MeshFilter>().sharedMesh)throw new Exception("Missing or duplicate source "+rel);
                    original.Remove(key);
                    if(local){changed++;var data=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",rel));if(c.meshBytes!=data.Bytes)throw new Exception("Local payload mismatch "+rel);}
                    else if(size!=c.meshBytes)throw new Exception("Unchanged payload mismatch "+rel);
                }
                if(original.Count!=0||changed!=expected)throw new Exception("Incomplete patch");
                foreach(var s in Object.FindObjectsOfType<MapStreamController>(true)){
                    if(s.detail.observers.Length!=1||s.detail.observers[0]!=view.observer||s.detail.detailFoci.Length!=1||s.detail.detailFoci[0]!=j.detailFocus)throw new Exception("Train camera/focus missing from "+s.name);
                }
                File.WriteAllText(Path.Combine(output,"reopened.txt"),$"World bootstrap owns initially inactive train consumer. {changed} local near files read; {chunks.Length-changed} original payloads retained. All four stream camera/focus bindings checked. Scene "+scene.path);
                EditorApplication.EnterPlaymode();
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"drive-entry-failed.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        [Serializable] sealed class Completion{public int terrain,forest;public string sourceSceneSha;}
    }
}
