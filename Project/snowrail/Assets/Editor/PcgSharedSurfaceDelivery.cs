using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgSharedSurfaceDelivery
    {
        [Serializable] sealed class Manifest
        {
            public string curveHash,presentationHash;
            public int terrainChunks,forestChunks;
            public bool sceneSaved;
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_SHARED_DELIVERY");
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(output))throw new Exception("Independent output required.");
                PcgTerrainPublication.RequireSettled();
                Directory.CreateDirectory(output);
                var scene=EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/LocalP1World/SharedSurface/manifest.json"));
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var bootstrap=Object.FindObjectOfType<PcgWorldBootstrap>();
                if(!manifest.sceneSaved||!presentation.sharedSurface||!presentation.groundForestOverviewMaterial||
                    presentation.sharedSurface.world!=presentation.world||bootstrap.world!=presentation.world||
                    bootstrap.expectedCurveHash!=manifest.curveHash||
                    AssetDatabase.GetAssetDependencyHash(PcgWorldEnvironment.ProfilePath).ToString()!=manifest.presentationHash)
                    throw new Exception("Saved scene surface/world/curve/configuration binding mismatch.");
                var streams=Object.FindObjectsOfType<MapStreamController>();
                if(streams.Length!=4)throw new Exception("Expected terrain, forest, rail and engineering streams.");
                var terrain=streams.Single(s=>s.chunks.All(c=>c.relativeFile.StartsWith("P1SharedSurface/Terrain",StringComparison.Ordinal)));
                var forest=streams.Single(s=>s.chunks.All(c=>c.relativeFile.StartsWith("P1SharedSurface/Forest/",StringComparison.Ordinal)));
                if(terrain.chunks.Length!=manifest.terrainChunks||forest.chunks.Length!=manifest.forestChunks)throw new Exception("Saved chunk count mismatch.");
                foreach(var stream in streams)
                {
                    if(!stream.detail||stream.detail.patches.Length!=stream.chunks.Length||stream.detail.observers.Any(c=>!c)||stream.detail.detailFoci.Any(f=>!f))throw new Exception("Broken observer/focus/patch binding.");
                    foreach(var chunk in stream.chunks)
                        if(!chunk||!chunk.material||!chunk.overview||!chunk.overview.GetComponent<MeshFilter>().sharedMesh||
                           !File.Exists(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile)))throw new Exception("Missing persistent chunk asset.");
                }
                if(forest.chunks.Any(c=>c.overview.sharedMaterial!=presentation.groundForestOverviewMaterial))throw new Exception("Forest kept legacy flat-card material.");
                string before=Hash(PcgLandmarkScene.ScenePath);
                var focus=terrain.chunks.Single(c=>c.relativeFile.EndsWith("Terrain0198.bytes",StringComparison.Ordinal)).WorldBounds.center;
                PcgLandmarkScene.Capture(focus,"shared-surface-near",output);
                // Discard all temporary inspection state before building from the saved scene.
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                if(Hash(PcgLandmarkScene.ScenePath)!=before)throw new Exception("Inspection modified saved scene.");
                File.WriteAllText(Path.Combine(output,"reopened.txt"),"PASS: fresh Editor reopened the existing daily scene; "+manifest.terrainChunks+" terrain and "+manifest.forestChunks+" forest chunks have files, mesh/material references and shared world/configuration. Four stream controllers and observer/focus bindings retained. Static capture only, not journey or dynamic LOD acceptance.\nScene SHA256="+before);
                string binary=Environment.GetEnvironmentVariable("P1_SHARED_PLAYER");
                if(!string.IsNullOrEmpty(binary))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(binary));
                    var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{PcgLandmarkScene.ScenePath},locationPathName=binary,
                        target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
                    if(result.summary.result!=BuildResult.Succeeded||Hash(PcgLandmarkScene.ScenePath)!=before)throw new Exception("Build failed or changed saved scene.");
                    File.WriteAllText(Path.Combine(output,"build.txt"),"PASS: saved shared-surface daily scene built unchanged. Errors="+result.summary.totalErrors+"; warnings="+result.summary.totalWarnings+"; bytes="+result.summary.totalSize);
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static string Hash(string path){using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
    }
}
