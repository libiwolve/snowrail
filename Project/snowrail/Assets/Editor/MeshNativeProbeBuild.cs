using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Snowrail.ArtTools;
using Snowrail.Map.Presentation;

public static class MeshNativeProbeBuild
{
    public static void Run()
    {
        const string output="Library/MeshNativeProbeBuild";Directory.CreateDirectory(output);
        try
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required.");
            ValidatePayloads();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
            if(!world||!world.terrainMaterial)throw new Exception("Production terrain material missing.");
            new GameObject("Mesh native probe").AddComponent<MeshNativeProbe>().material=world.terrainMaterial;
            Directory.CreateDirectory("Assets/LocalDiagnostics");
            const string path="Assets/LocalDiagnostics/MeshNativeProbe.unity";
            EditorSceneManager.SaveScene(scene,path);
            Directory.CreateDirectory("Builds/MeshNativeProbePrepared");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{path},locationPathName="Builds/MeshNativeProbePrepared/MeshNativeProbePrepared.exe",
                target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Diagnostic build failed: "+report.summary.result);
            File.WriteAllText(output+"/verified.txt","PASS: independent diagnostic Player built; no map generation or daily scene save.\n");EditorApplication.Exit(0);
        }
        catch(Exception e){File.WriteAllText(output+"/verified.txt","FAIL\n"+e);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void ValidatePayloads()
    {
        foreach(string file in new[]{"P1TerrainLocal/Terrain0040.bytes","P1ForestLocal/Forest0215.bytes","P1ForestLocal/Forest0236.bytes"})
        foreach(bool interleaved in new[]{false,true})
        {
            var data=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",file));
            using(var legacy=new LegacyMeshUpload(data,"Legacy validation"))
            using(var candidate=new SplitMeshUpload(data,"Candidate validation",interleaved))
            {
                // Stop before the terminal UploadMeshData(true), while payloads remain readable.
                for(int i=0;i<6;i++)legacy.Step();for(int i=0;i<7;i++)candidate.Step();
                var a=legacy.Take();var b=candidate.Take();
                try
                {
                    if(!a.vertices.SequenceEqual(b.vertices)||!a.normals.SequenceEqual(b.normals)||!a.uv.SequenceEqual(b.uv)||
                        !a.colors32.SequenceEqual(b.colors32)||!a.triangles.SequenceEqual(b.triangles)||a.bounds!=b.bounds||
                        b.subMeshCount!=1||b.indexFormat!=UnityEngine.Rendering.IndexFormat.UInt32)
                        throw new Exception("Candidate changed payload or bounds: "+file);
                }
                finally{UnityEngine.Object.DestroyImmediate(a);UnityEngine.Object.DestroyImmediate(b);}
            }
        }
        File.WriteAllText("Library/MeshNativeProbeBuild/payload-verified.txt","PASS: split and predeclared-single-stream candidates on three actual payloads preserve exact vertices, normals, UV, colors, indices and bounds with one UInt32 submesh.\n");
    }
}
