using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgAngleForestDrive
    {
        public const string ScenePath=PcgForestViewAtlas.Folder+"/NaturalWaterAngleForest.unity";
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_BANK_DRIVE");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                    throw new Exception("Independent project required");
                var source=PcgNaturalWaterWorld.ScenePath;var signature=PcgGenerationFingerprint.HashFile(source);
                var scene=EditorSceneManager.OpenScene(source);
                var mat=AssetDatabase.LoadAssetAtPath<Material>(PcgForestViewAtlas.MaterialPath);
                var old=AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/ArtGuides/P1GroundForestOverview.mat");
                if(!mat||!old||ShaderUtil.ShaderHasError(mat.shader)||!mat.GetTexture("_Views")||!mat.GetTexture("_Depths"))throw new Exception("Incomplete forest material");
                var chunks=Object.FindObjectsOfType<MapStreamChunk>(true).ToDictionary(c=>c.relativeFile);
                var forest=chunks.Values.Where(c=>Path.GetFileName(c.relativeFile).StartsWith("Forest",StringComparison.Ordinal)).ToArray();
                var forestIds=forest.Select(c=>c.relativeFile).ToHashSet();var previous=chunks.Values.ToDictionary(c=>c.relativeFile,c=>(c.meshBytes,c.material,c.overview.sharedMaterial,c.overview.GetComponent<MeshFilter>().sharedMesh));
                if(forest.Length!=424||forest.Any(c=>c.overview.sharedMaterial!=old))throw new Exception("Source forest differs from reviewed world");
                if(!File.Exists(ScenePath)){
                    foreach(var c in forest)c.overview.sharedMaterial=mat;
                    if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Could not save drivable scene");
                }
                EditorSceneManager.OpenScene(ScenePath);
                var saved=Object.FindObjectsOfType<MapStreamChunk>(true);
                foreach(var c in saved){
                    var prior=previous[c.relativeFile];
                    if(c.meshBytes!=prior.Item1||c.material!=prior.Item2||c.overview.sharedMaterial!=(forestIds.Contains(c.relativeFile)?mat:prior.Item3)||c.overview.GetComponent<MeshFilter>().sharedMesh!=prior.Item4)throw new Exception("Bad saved layer "+c.relativeFile);
                    previous.Remove(c.relativeFile);
                }
                if(previous.Count!=0||signature!=PcgGenerationFingerprint.HashFile(source))throw new Exception("Changed source scene or missing chunk");
                File.WriteAllText(Path.Combine(output,"reopened.txt"),$"Reopened {ScenePath}. {forest.Length} forest overview materials use saved angle/depth atlas; all {saved.Length} chunk paths, budgets, near materials and overview meshes match the natural-water scene SHA {signature}.");
                EditorApplication.EnterPlaymode();
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"entry-failed.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
