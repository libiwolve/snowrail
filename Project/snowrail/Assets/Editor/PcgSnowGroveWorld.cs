using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgSnowGroveWorld
    {
        const string Folder="Assets/LocalSandboxCache/SnowGroveWorld";
        public const string ScenePath=Folder+"/SnowGroveJourney.unity";
        public static void CheckDense(){
            if(!Application.isBatchMode||string.IsNullOrEmpty(Environment.GetEnvironmentVariable("P1_DENSE_PROBE"))||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new InvalidOperationException("Independent diagnostic only");
            EditorSceneManager.OpenScene(ScenePath);EditorApplication.EnterPlaymode();
        }
        public static void Build(){
            string output=Environment.GetEnvironmentVariable("P1_BANK_DRIVE");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Isolated scene required");
                if(File.Exists(ScenePath))throw new Exception("Saved scene exists; reopen it instead");
                var scene=EditorSceneManager.OpenScene(PcgAngleForestDrive.ScenePath);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/WhiteWoodland02/SnowGrovePresentation.asset");
                var original=Object.FindObjectsOfType<MapStreamController>(true).Single(s=>s.chunks.Length==424&&s.chunks.All(c=>Path.GetFileName(c.relativeFile).StartsWith("Forest")));
                var protectedPaths=Object.FindObjectsOfType<MapStreamController>(true).Where(s=>s!=original).SelectMany(s=>s.chunks).Select(c=>c.relativeFile).OrderBy(s=>s).ToArray();
                if(protectedPaths.Length!=928||p.useBiomeGroundColors||p.vegetation.palette||!p.vegetation.woodland)throw new Exception("Wrong world inputs");
                var map=p.world.LoadMapData();p.world.LoadFinalRail(map);
                var ground=new MapProtectedSurface(map,p.sharedSurface);
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var generated=PcgWorldForest.BuildInto(null,map,p,Folder+"/Forest","P1SnowGroveForest",ground,p.groundForestOverviewMaterial,Directory.Exists(Folder+"/Forest"));
                var parentPrefab=PrefabUtility.GetOutermostPrefabInstanceRoot(original.gameObject);
                if(parentPrefab)PrefabUtility.UnpackPrefabInstance(parentPrefab,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                foreach(var chunk in original.chunks)Object.DestroyImmediate(chunk.gameObject);
                foreach(var chunk in generated.chunks)chunk.transform.SetParent(original.transform,false);
                original.chunks=generated.chunks;original.detail.patches=generated.detail.patches;Object.DestroyImmediate(generated.gameObject);
                if(original.chunks.Length!=420||original.profile!=p.vegetation.budget)throw new Exception("Forest references/budget changed unexpectedly");
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Cannot save scene");
                EditorSceneManager.OpenScene(ScenePath);
                var all=Object.FindObjectsOfType<MapStreamChunk>(true);var newForest=all.Where(c=>c.relativeFile.StartsWith("P1SnowGroveForest/")).ToArray();
                if(!protectedPaths.SequenceEqual(all.Except(newForest).Select(c=>c.relativeFile).OrderBy(s=>s))||newForest.Length!=420)throw new Exception("Saved scene differs from built result");
                long bytes=0;int count=0;foreach(var c in newForest){
                    if(c.overview.sharedMaterial!=p.groundForestOverviewMaterial||!File.Exists(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",c.relativeFile)))throw new Exception("Missing forest payload/material");
                    int vertices=c.overview.GetComponent<MeshFilter>().sharedMesh.vertexCount;if(vertices%4!=0)throw new Exception("Expected one quad per tree");count+=vertices/4;bytes+=c.meshBytes;
                }
                if(count!=44901||bytes!=579252480)throw new Exception("Actual saved geometry does not match planting study");
                File.WriteAllText(Path.Combine(output,"reopened.txt"),$"Reopened full white SnowGroveJourney; 420 forest chunks, {count} trees, {bytes} decoded near bytes on disk, same forest detail and budget, 928 reused terrain/rail/engineering paths. Source world c76 with natural water, no G1c mountain claims.");
                EditorApplication.EnterPlaymode();
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"entry-failed.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
