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
    public static class WinterCandidateGeneration
    {
        const string Profile="Assets/Art/WinterZoom/Presentation.asset";
        public const string Folder="Assets/LocalWinterCandidate";
        public const string ScenePath=Folder+"/G1cSnowJourney.unity";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_CANDIDATE");
        static PcgWorldPresentation Load()
        {
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Profile);
            if(!p||!p.world||!p.sharedSurface||p.sharedSurface.world!=p.world||!p.vegetation||!p.vegetation.shareTreeModels||!p.thermalShore)
                throw new InvalidOperationException("完整候选源配方缺失。");
            if(AssetDatabase.GetDependencies(Profile,true).Any(x=>x.StartsWith("Assets/Local",StringComparison.Ordinal)))
                throw new InvalidOperationException("候选源配方不得依赖本机缓存。");
            if(!p.vegetation.relightOverview||!p.vegetation.detail.blendForestRepresentations)
                throw new InvalidOperationException("缺少新远景光照或缩放配置。");
            PcgWorldRailEngineering.ValidateProfile(p);p.sharedSurface.Validate();p.thermalShore.Validate();
            PcgForestMaterialContract.Validate(p.vegetation,p.groundForestOverviewMaterial,true);return p;
        }
        [MenuItem("Snowrail/冬季完整候选/打开或首次生成")]
        public static void Open()
        {
            if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!File.Exists(ScenePath))PcgSourceWorldBuilder.Build(Load(),Folder,"WinterCandidate",Debug.Log);
            Verify(ScenePath);
        }
        public static void PreparePackage()
        {
            try{
                var p=Load();Directory.CreateDirectory(Output);
                PcgGenerationFingerprint.SaveNew(Path.Combine(Output,"input-files.json"),PcgGenerationFingerprint.Capture(p,p.sharedSurface,p.groundForestOverviewMaterial,null));
                Verify(WinterForestZoomStudy.ScenePath);
                var streams=Object.FindObjectsOfType<MapStreamController>();
                var entries=streams.SelectMany(s=>s.chunks.Select(c=>new Chunk{
                    file=c.relativeFile,hash=PcgGenerationFingerprint.HashFile("Assets/StreamingAssets/WildernessChunks/"+c.relativeFile),
                    overview=AssetDatabase.GetAssetPath(c.overview.GetComponent<MeshFilter>().sharedMesh),
                    overviewHash=PcgGenerationFingerprint.HashFile(AssetDatabase.GetAssetPath(c.overview.GetComponent<MeshFilter>().sharedMesh))
                })).OrderBy(c=>c.file,StringComparer.Ordinal).ToArray();
                File.WriteAllText(Path.Combine(Output,"reference-chunks.json"),JsonUtility.ToJson(new Chunks{items=entries},true));
                File.WriteAllText(Path.Combine(Output,"reference-vents.json"),JsonUtility.ToJson(new Vents{cells=Object.FindObjectOfType<PcgThermalShoreLayer>().ventCells},true));
                File.WriteAllText(Path.Combine(Output,"prepared.txt"),"Source dependencies captured; no local cache source dependency. Reference saved world="+WinterForestZoomStudy.ScenePath+"; chunks="+entries.Length+". Empty-project generation remains unverified.");
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        public static void Build()
        {
            try{
                Directory.CreateDirectory(Output);
                PcgSourceWorldBuilder.Build(Load(),Folder,"WinterCandidate",value=>File.WriteAllText(Path.Combine(Output,"progress.txt"),value));
                Verify(ScenePath);
                File.WriteAllText(Path.Combine(Output,"generated.txt"),ScenePath+"; normal and classroom saved; complete forest/thermal/relight references verified. Runtime pending.");
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        public static void Drive()
        {
            Verify(Environment.GetEnvironmentVariable("SNOWRAIL_CANDIDATE_DEMO")=="1"?Folder+"/G1cClassroomDemo.unity":ScenePath);
            EditorApplication.EnterPlaymode();
        }
        static void Verify(string path)
        {
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(path));
            var p=Load();var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();
            if(!layer||layer.profile!=p.thermalShore||layer.terrainRevision!=p.world.mapSource.Revision||layer.ventCells.Length==0)
                throw new InvalidOperationException("保存场景泉岸引用或版本不一致。");
            var systems=layer.GetComponentsInChildren<ParticleSystem>();
            if(systems.Length!=layer.ventCells.Length||systems.Any(x=>x.GetComponent<ParticleSystemRenderer>().sharedMaterial!=p.thermalShore.steam.steamMaterial))
                throw new InvalidOperationException("保存场景蒸汽引用缺失。");
            var forest=Object.FindObjectsOfType<MapStreamController>().Single(s=>s.chunks.Any(c=>c.forestInstances));
            if(forest.detail.profile!=p.vegetation.detail||forest.chunks.Any(c=>c.overview.sharedMaterial!=p.groundForestOverviewMaterial))
                throw new InvalidOperationException("保存场景近远表现配置不一致。");
        }
        [Serializable]sealed class Chunk{public string file,hash,overview,overviewHash;}
        [Serializable]sealed class Chunks{public Chunk[] items;}
        [Serializable]sealed class Vents{public int[] cells;}
    }
}
