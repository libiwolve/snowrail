using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    // Do not ship a stale native override if PCG replaced a source with a same-size mesh.
    public sealed class PcgNativeChunkBuildCheck : IProcessSceneWithReport
    {
        public int callbackOrder=>0;
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            if(report==null)return;
            var checkedKeys=new HashSet<string>(StringComparer.Ordinal);
            foreach(var root in scene.GetRootGameObjects())
                foreach(var s in root.GetComponentsInChildren<MapStreamController>(true)){
                    if(!s.profile||!s.profile.nativeMeshes)continue;
                    foreach(var c in s.chunks){
                        if(!c)continue;
                        var catalog=s.profile.nativeMeshes;
                        var e=catalog.Find(c.relativeFile);
                        if(e==null||!checkedKeys.Add(catalog.GetInstanceID()+":"+c.relativeFile))continue;
                        Verify(e,c.meshBytes);
                    }
                }
        }
        static void Verify(MapNativeChunkCatalog.Entry e,long expectedBytes)
        {
            string payload=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",e.relativeFile);
            string bundle=Path.Combine(Application.streamingAssetsPath,"NativeMapMeshes",e.bundleFile);
            using(var sha=SHA256.Create())using(var f=File.OpenRead(payload)){
                string actual=BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
                if(e.meshBytes!=expectedBytes||!actual.Equals(e.sourceSha256,StringComparison.OrdinalIgnoreCase))
                    throw new BuildFailedException("Stale native map mesh: "+e.relativeFile+". Re-bake or detach its catalog.");
            }
            using(var sha=SHA256.Create())using(var f=File.OpenRead(bundle))
                if(e.crc==0||!BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").Equals(e.bundleSha256,StringComparison.OrdinalIgnoreCase))
                    throw new BuildFailedException("Stale native mesh bundle: "+e.bundleFile);
        }
        public static void CheckSavedScene()
        {
            string output=Environment.GetEnvironmentVariable("P1_NATIVE_CHECK");
            try{
                var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                int entries=0,rejected=0;
                foreach(var root in scene.GetRootGameObjects())foreach(var s in root.GetComponentsInChildren<MapStreamController>(true)){
                    if(!s.profile||!s.profile.nativeMeshes)continue;
                    foreach(var c in s.chunks){
                        var e=s.profile.nativeMeshes.Find(c.relativeFile);if(e==null)continue;Verify(e,c.meshBytes);entries++;
                        // Clone the entry, keep lengths and layout identical; only the source digest is wrong.
                        var stale=JsonUtility.FromJson<MapNativeChunkCatalog.Entry>(JsonUtility.ToJson(e));stale.sourceSha256=new string('0',64);
                        try{Verify(stale,c.meshBytes);}catch(BuildFailedException){rejected++;}
                        stale=JsonUtility.FromJson<MapNativeChunkCatalog.Entry>(JsonUtility.ToJson(e));stale.bundleSha256=new string('0',64);
                        try{Verify(stale,c.meshBytes);}catch(BuildFailedException){rejected++;}
                    }
                }
                if(entries!=2||rejected!=entries*2)throw new Exception("Missing bindings or stale-source rejection.");
                File.WriteAllText(output,"PASS: both saved-scene bindings match source and bundle SHA and byte budget; stale controls rejected. Runtime verifies CRC when opening.");EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
