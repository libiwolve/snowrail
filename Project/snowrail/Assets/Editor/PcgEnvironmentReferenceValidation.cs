using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgEnvironmentReferenceValidation
    {
        public static void Run()
        {
            const string output="Library/P1EnvironmentReferenceValidation";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent validation project.");
                string path=PcgWorldEnvironment.Folder+"/Environment.prefab";
                var before=File.ReadAllBytes(path);
                PcgWorldEnvironment.VerifyExisting();
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var chunk=prefab.GetComponentsInChildren<MapStreamController>().Last().chunks[0];
                string relativeFile=chunk.relativeFile;
                var filter=chunk.GetComponent<MeshFilter>();
                // Reproduce a stale in-memory reference without writing a corrupt prefab to disk.
                filter.sharedMesh=null;
                if(PcgEnvironmentReferences.Missing(prefab).Length==0)throw new Exception("Missing mesh positive control was not detected.");
                var restored=PcgEnvironmentReferences.LoadVerified();
                if(PcgEnvironmentReferences.Missing(restored).Length!=0)throw new Exception("Dependency reimport did not restore references.");
                if(!File.ReadAllBytes(path).SequenceEqual(before))throw new Exception("Reimport rewrote prefab source.");
                var file=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",relativeFile);
                string backup=Path.GetFullPath(output+"/missing-file-control.bytes");
                if(File.Exists(backup))throw new Exception("Prior negative control has not been restored.");
                File.Move(file,backup);
                try
                {
                    string failure=null;
                    try{PcgEnvironmentReferences.LoadVerified();}catch(InvalidOperationException error){failure=error.Message;}
                    if(failure==null || !failure.Contains("近景文件缺失") || !failure.Contains(Path.GetFileName(file)))throw new Exception("Actual missing file was not rejected with its name.");
                    File.WriteAllText(output+"/missing-file-error.txt",failure);
                }
                finally{File.Move(backup,file);}
                string report=PcgWorldEnvironment.VerifyExisting();
                EditorSceneManager.OpenScene(PcgWorldEnvironment.ScenePath);
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath,OpenSceneMode.Additive);
                if(UnityEngine.SceneManagement.SceneManager.sceneCount!=2)throw new Exception("Additive scene positive control failed.");
                PcgLandmarkScene.OpenCurrent();
                if(UnityEngine.SceneManagement.SceneManager.sceneCount!=1 || EditorSceneManager.GetActiveScene().path!=PcgLandmarkScene.ScenePath)
                    throw new Exception("Current sandbox entry left multiple scenes loaded.");
                File.WriteAllText(output+"/verified.txt","PASS: baseline environment; stale in-memory mesh detected and restored by dependency reimport; prefab bytes unchanged; actual missing detail file rejected by name; file restored; recommended entry opened exactly one dressed scene from a two-scene session.\n"+report);
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}
