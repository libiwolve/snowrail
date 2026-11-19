using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Integrate the selected art across the existing published world, preserving its route and towns.
    public static class PcgTemplateForestJourney
    {
        public const string Folder="Assets/LocalSandboxCache/TemplateForestJourney";
        public const string ScenePath=Folder+"/G1cSnowJourney.unity";
        public const string DemoScene=Folder+"/G1cClassroomDemo.unity";
        public const string DemoProfile=Folder+"/ClassroomTiming.asset";
        const string Relative="P1TemplateForest";
        static string Output=>Environment.GetEnvironmentVariable("P1_TEMPLATE_JOURNEY");
        static void Guard(){
            if(!Application.isBatchMode||string.IsNullOrEmpty(Output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                throw new InvalidOperationException("Independent journey output required");
        }
        public static void Build(){
            try{
                Guard();if(File.Exists(ScenePath))throw new InvalidOperationException("Open the saved journey; do not overwrite it");
                string sourceHash=PcgGenerationFingerprint.HashFile(PcgG1cJourney.ScenePath);
                var scene=EditorSceneManager.OpenScene(PcgG1cJourney.ScenePath);
                PcgSavedWorldScene.Verify(scene);
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Folder+"/Presentation.asset");
                if(!p){
                    p=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/WinterTreeTemplates02/Presentation.asset"));
                    p.name="White snow with biome tree templates";
                    var forest=Object.Instantiate(p.vegetation);forest.shareTreeModels=true;
                    var budget=Object.Instantiate(forest.budget);budget.nativeMeshes=null;
                    AssetDatabase.CreateAsset(budget,Folder+"/ForestBudget.asset");forest.budget=budget;
                    AssetDatabase.CreateAsset(forest,Folder+"/ForestProfile.asset");p.vegetation=forest;
                    AssetDatabase.CreateAsset(p,Folder+"/Presentation.asset");AssetDatabase.SaveAssets();
                }
                var prior=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgG1cJourney.ProfilePath);
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>(true);
                if(p.world!=boot.world||p.sharedSurface!=prior.sharedSurface||p.useBiomeGroundColors||!p.vegetation.woodland.precipitation)
                    throw new InvalidOperationException("Art and saved journey inputs differ");
                p.vegetation.woodland.precipitation.CheckSourceSamples();
                var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,p.sharedSurface);
                foreach(var root in scene.GetRootGameObjects())if(PrefabUtility.IsPartOfPrefabInstance(root))
                    PrefabUtility.UnpackPrefabInstance(root,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                var original=Object.FindObjectsOfType<MapStreamController>(true).Single(s=>s.chunks.Any(c=>Path.GetFileName(c.relativeFile).StartsWith("Forest")));
                var retained=Object.FindObjectsOfType<MapStreamController>(true).Where(s=>s!=original).SelectMany(s=>s.chunks).Select(c=>c.relativeFile).OrderBy(s=>s).ToArray();
                var landmark=Object.FindObjectOfType<PcgLandmarkLayer>(true);
                var places=landmark?PcgLandmarkPlacement.Plan(map,p,landmark.profile,rail):null;
                File.WriteAllText(Path.Combine(Output,"progress.txt"),"Generating full-map precipitation woodland and shared near/far tree placement");
                var generated=PcgWorldForest.BuildInto(null,map,p,Folder+"/Forest",Relative,surface,p.groundForestOverviewMaterial,Directory.Exists(Folder+"/Forest"));
                foreach(var chunk in original.chunks)Object.DestroyImmediate(chunk.gameObject);
                foreach(var chunk in generated.chunks)chunk.transform.SetParent(original.transform,false);
                original.chunks=generated.chunks;original.detail.patches=generated.detail.patches;
                original.profile=p.vegetation.budget;original.detail.profile=p.vegetation.detail;
                Object.DestroyImmediate(generated.gameObject);
                foreach(var chunk in Object.FindObjectsOfType<MapStreamChunk>(true).Where(c=>Path.GetFileName(c.relativeFile).StartsWith("Terrain"))){
                    if(chunk.material==prior.terrainMaterial)chunk.material=p.terrainMaterial;
                    if(chunk.overview.sharedMaterial==prior.terrainMaterial)chunk.overview.sharedMaterial=p.terrainMaterial;
                }
                var poles=PcgTracksideLineArt.Plan(map,surface,rail,p.tracksideLine);
                var lineMesh=PcgTracksideLineArt.Build(poles,p.tracksideLine);AssetDatabase.CreateAsset(lineMesh,Folder+"/TracksideLine.asset");
                var line=new GameObject("沿轨旧电线");line.transform.SetParent(original.transform,false);
                line.AddComponent<MeshFilter>().sharedMesh=lineMesh;line.AddComponent<MeshRenderer>().sharedMaterial=p.vegetation.nearMaterial;
                if(landmark){
                    foreach(var child in landmark.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                    foreach(var place in places){
                        var request=landmark.profile.landmarks.Single(l=>l.id==place.id);
                        var go=(GameObject)PrefabUtility.InstantiatePrefab(request.prefab,landmark.transform);
                        go.name=place.id;go.transform.localPosition=place.position;go.transform.localRotation=Quaternion.Euler(0,place.yaw,0);
                    }
                    File.WriteAllText(Folder+"/landmarks.json",JsonUtility.ToJson(new Places{items=places.ToArray()},true));
                }
                if(sourceHash!=PcgGenerationFingerprint.HashFile(PcgG1cJourney.ScenePath))throw new Exception("Source scene changed");
                AssetDatabase.SaveAssets();
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Cannot save normal journey");
                var journey=Object.FindObjectOfType<PcgTrainJourney>(true);
                var demo=Object.Instantiate(journey.profile);demo.name="ClassroomTiming";demo.useDemoTiming=true;demo.targetJourneySeconds=90;
                AssetDatabase.CreateAsset(demo,DemoProfile);journey.profile=demo;AssetDatabase.SaveAssets();
                if(!EditorSceneManager.SaveScene(scene,DemoScene))throw new IOException("Cannot save classroom journey");
                EditorSceneManager.OpenScene(ScenePath);
                var proof=PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                var chunks=Object.FindObjectsOfType<MapStreamChunk>(true);var woods=chunks.Where(c=>c.relativeFile.StartsWith(Relative+"/")).ToArray();
                if(!retained.SequenceEqual(chunks.Except(woods).Select(c=>c.relativeFile).OrderBy(s=>s)))throw new Exception("Unrelated environment paths changed");
                int trees=woods.Sum(c=>c.overview.GetComponent<MeshFilter>().sharedMesh.vertexCount/4);
                File.WriteAllText(Path.Combine(Output,"saved.txt"),proof+"\nFull-map forest "+woods.Length+" chunks / "+trees+" trees; "+poles.Count+" poles / "+poles.Count(t=>t.fallen)+" fallen. "+retained.Length+" terrain/rail/engineering paths preserved. Normal and 90-second scenes saved. Runtime acceptance pending.");
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        [Serializable]sealed class Places{public PcgLandmarkPlacement[] items;}
        public static void Drive(){
            Guard();EditorSceneManager.OpenScene(Environment.GetEnvironmentVariable("P1_TEMPLATE_DEMO")=="1"?DemoScene:ScenePath);
            File.WriteAllText(Path.Combine(Output,"reopened.txt"),PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene()));
            EditorApplication.EnterPlaymode();
        }
    }
}

