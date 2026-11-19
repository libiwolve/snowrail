using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Shipped first-generation recipe; generated local assets never appear
    /// in its dependencies. Existing worlds retain their original source recipe.</summary>
    public static class PcgColdWorldRecipe
    {
        public const string Path="Assets/Settings/LongJourneyP1/P1ColdWorld.asset";
        public const string SurfacePath="Assets/Settings/ArtGuides/P1ColdSurface.asset";
        const string ManifestPath="Assets/LocalP1World/SharedSurface/manifest.json";
        [Serializable] sealed class Manifest
        {
            public string revision,curveHash,presentationHash,scene,inputDigest;
            public int terrainChunks,forestChunks;
            public long terrainNearBytes,terrainFarBytes,forestFarBytes;
            public bool sceneSaved;
        }
        public static PcgWorldPresentation Load()
        {
            var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Path);
            if(!recipe||!recipe.sharedSurface||recipe.sharedSurface.world!=recipe.world||!recipe.sharedSurface.sharedTopNormals||
               !recipe.groundForestOverviewMaterial||recipe.groundForestOverviewMaterial.shader.name!="Snowrail/Journey Forest Ground Proxy")
                throw new InvalidOperationException("首次生成需要完整P1ColdWorld配方、同源共同地表和贴地远景材质。");
            recipe.sharedSurface.Validate();
            if(AssetDatabase.GetDependencies(Path,true).Any(p=>p.StartsWith("Assets/Local",StringComparison.Ordinal)))
                throw new InvalidOperationException("首次生成配方不能依赖本机缓存。");
            return recipe;
        }
        public static void Publish(PcgWorldPresentation recipe,string inputDigest)
        {
            var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
            var streams=Object.FindObjectsOfType<MapStreamController>();
            var terrain=streams.Single(s=>s.chunks.All(c=>c.relativeFile.StartsWith("P1SharedSurface/Terrain",StringComparison.Ordinal)));
            var forest=streams.Single(s=>s.chunks.All(c=>c.relativeFile.StartsWith("P1SharedSurface/Forest/",StringComparison.Ordinal)));
            if(!presentation.sharedSurface||presentation.sharedSurface.world!=presentation.world||presentation.groundForestOverviewMaterial!=recipe.groundForestOverviewMaterial)
                throw new InvalidOperationException("首次生成共同地表/植被接线不一致。");
            var bootstrap=Object.FindObjectOfType<PcgWorldBootstrap>();
            var manifest=new Manifest{revision=presentation.world.mapSource.Revision,curveHash=bootstrap.expectedCurveHash,
                presentationHash=AssetDatabase.GetAssetDependencyHash(PcgWorldEnvironment.ProfilePath).ToString(),scene=PcgLandmarkScene.ScenePath,inputDigest=inputDigest,
                terrainChunks=terrain.chunks.Length,forestChunks=forest.chunks.Length,terrainNearBytes=terrain.chunks.Sum(c=>c.meshBytes),
                terrainFarBytes=terrain.chunks.Sum(c=>PcgTerrainMeshAppearance.Payload(c.overview.GetComponent<MeshFilter>().sharedMesh)),
                forestFarBytes=forest.chunks.Sum(c=>PcgTerrainMeshAppearance.Payload(c.overview.GetComponent<MeshFilter>().sharedMesh)),sceneSaved=true};
            string staged=ManifestPath+".pending";
            using(var writer=new StreamWriter(new FileStream(staged,FileMode.CreateNew,FileAccess.Write)))writer.Write(JsonUtility.ToJson(manifest,true));
            File.Move(staged,ManifestPath);
        }
        public static void RequirePublished()
        {
            const string stamp="Assets/LocalP1World/first-generation-inputs.json";
            if(!File.Exists(stamp))return; // Existing worlds predate the cold recipe.
            var manifest=File.Exists(ManifestPath)?JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath)):null;
            if(manifest==null||!manifest.sceneSaved||manifest.inputDigest!=PcgGenerationFingerprint.Read(stamp).digest)
                throw new InvalidDataException("首次生成尚未完整发布或输入记录不匹配；保留当前文件，不打开半成品。");
        }
        public static void InstallAndAudit()
        {
            string output=Environment.GetEnvironmentVariable("P1_COLD_RECIPE_AUDIT");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent recipe setup required.");
                Directory.CreateDirectory(output);
                string sceneHash=PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath);
                string oldHash=PcgGenerationFingerprint.HashFile(PcgWorldTerrainReview.ProfilePath);
                if(!File.Exists(Path))
                {
                    if(File.Exists(SurfacePath))throw new IOException("Partial cold recipe exists; preserve it for inspection.");
                    var original=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                    var surface=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/Settings/ArtGuides/P1ProtectedSurface.asset"));
                    surface.name="P1ColdSurface";surface.world=original.world;surface.sharedTopNormals=true;AssetDatabase.CreateAsset(surface,SurfacePath);
                    var recipe=Object.Instantiate(original);recipe.name="P1ColdWorld";recipe.sharedSurface=surface;
                    recipe.groundForestOverviewMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/ArtGuides/P1GroundForestOverview.mat");
                    AssetDatabase.CreateAsset(recipe,Path);AssetDatabase.SaveAssets();
                }
                var ready=Load();var inputs=PcgGenerationFingerprint.Capture(ready,ready.sharedSurface,ready.groundForestOverviewMaterial,null);
                PcgGenerationFingerprint.SaveNew(output+"/input-observation.json",inputs);
                bool refused=false;
                try{PcgLongJourneyGeneration.BuildFresh();}catch(InvalidOperationException){refused=true;}
                if(!refused||PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath)!=sceneHash||PcgGenerationFingerprint.HashFile(PcgWorldTerrainReview.ProfilePath)!=oldHash)
                    throw new Exception("Cold generation overwrote existing world or legacy recipe.");
                PcgSavedWorldScene.Open();
                File.WriteAllText(output+"/verified.txt","PASS: separate saved first-generation recipe and surface assets bound to shipped source world, no local-cache dependencies; input fingerprint captured without MapData. Existing cache refused before generation; old recipe and daily scene unchanged; daily scene reopened. This is configuration/guard validation, NOT complete cold generation acceptance.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){if(!string.IsNullOrEmpty(output))File.WriteAllText(output+"/failure.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
