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
    public static class PcgTerrainNormalUpgrade
    {
        [Serializable] sealed class Manifest
        { public string revision,curveHash,presentationHash,scene,backup,inputDigest;public int terrainChunks,forestChunks;public long terrainNearBytes,terrainFarBytes,forestFarBytes;public bool sceneSaved; }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_NORMAL_UPGRADE");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent upgrade required.");
                Directory.CreateDirectory(output);
                if(PcgTerrainPublication.Recover("normal-upgrade"))
                {
                    AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                    // Recovery replaces scene bytes as well as assets; discard any
                    // pre-recovery objects that Unity restored on Editor startup.
                    EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                }
                PcgSavedWorldScene.Open();
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                if(!presentation.sharedSurface||presentation.sharedSurface.sharedTopNormals)throw new Exception("Surface config missing or already upgraded.");
                if(!(presentation.world.mapSource is PcgArchiveMapSource archive))throw new Exception("Archive dimensions required without preparing whole map.");
                var terrain=Object.FindObjectsOfType<MapStreamController>().Single(s=>s.chunks.Length>0&&s.chunks.All(c=>c.relativeFile.StartsWith("P1SharedSurface/Terrain",StringComparison.Ordinal)));
                int columns=Mathf.CeilToInt(archive.ReadManifest().cols/(float)presentation.chunkCells);
                var files=terrain.chunks.Select(c=>"Assets/StreamingAssets/WildernessChunks/"+c.relativeFile)
                    .Concat(new[]{PcgLandmarkScene.ScenePath,PcgWorldEnvironment.ProfilePath,"Assets/LocalP1World/SharedSurface/Overview.asset","Assets/LocalP1World/SharedSurface/manifest.json",AssetDatabase.GetAssetPath(presentation.sharedSurface)}).ToArray();
                var publication=PcgTerrainPublication.Begin("normal-upgrade",files);
                File.WriteAllText(Path.Combine(output,"backup.txt"),Path.GetFullPath(publication.BackupFolder));
                var result=PcgTerrainNormalBake.Apply(terrain.chunks,columns);
                presentation.sharedSurface.sharedTopNormals=true;EditorUtility.SetDirty(presentation.sharedSurface);AssetDatabase.SaveAssets();
                string manifestPath="Assets/LocalP1World/SharedSurface/manifest.json";var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
                manifest.terrainNearBytes=result.nearBytes;manifest.terrainFarBytes=result.farBytes;
                manifest.presentationHash=AssetDatabase.GetAssetDependencyHash(PcgWorldEnvironment.ProfilePath).ToString();
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),PcgLandmarkScene.ScenePath))throw new IOException("Updated mesh budget scene save failed");
                File.WriteAllText(manifestPath,JsonUtility.ToJson(manifest,true));
                publication.Commit();
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(result,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),"SAVED: complete existing terrain lighting field/vertex sharing upgrade, original geometry and trees untouched. Sources read from saved near meshes with neighbour halos; no MapData preparation or PCG. Reopen/runtime validation remains separate.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
