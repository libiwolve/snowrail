using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgMeshUploadDelivery
    {
        const string Output="Library/PcgMeshUploadDelivery";
        public static void Run()
        {
            Directory.CreateDirectory(Output);
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required.");
                var before=Snapshot();VerifyPayloads();
                string binary=Environment.GetEnvironmentVariable("P1_PLAYER_BINARY")??"Builds/P1PreparedUpload/P1PreparedUpload.exe";Directory.CreateDirectory(Path.GetDirectoryName(binary));
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{PcgLandmarkScene.ScenePath},locationPathName=binary,
                    target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
                if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed: "+report.summary.result);
                var after=Snapshot();
                if(before.Count!=after.Count||before.Any(p=>!after.TryGetValue(p.Key,out string hash)||hash!=p.Value))throw new Exception("Build changed persistent world files.");
                File.WriteAllText(Output+"/verified.txt",$"PASS: uploader payload/ownership/cancellation verified; Player built from unchanged saved scene; {before.Count} generated/config files identical. errors={report.summary.totalErrors}; warnings={report.summary.totalWarnings}. Runtime journey remains separate.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception e){File.WriteAllText(Output+"/verified.txt","FAIL\n"+e);Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void VerifyPayloads()
        {
            string root=Path.Combine(Application.streamingAssetsPath,"WildernessChunks");
            var files=new List<string>{root+"/P1TerrainLocal/Terrain0040.bytes",root+"/P1ForestLocal/Forest0215.bytes",root+"/P1ForestLocal/Forest0236.bytes"};
            foreach(string folder in new[]{"P1RailSurfaceLocal","P1Engineering"})
                files.AddRange(Directory.GetFiles(root+"/"+folder,"*.bytes",SearchOption.AllDirectories).OrderBy(p=>p).Take(3));
            var lines=new List<string>();
            foreach(string file in files.Distinct())
            {
                var data=MapMeshFile.Read(file);
                using(var old=new LegacyMeshUpload(data,"Legacy upload validation"))
                using(var fresh=new MapMeshUpload(data,"Prepared upload validation"))
                {
                    int steps=0;while(old.NextStage!="gpu upload"){if(old.Step()||++steps>8)throw new Exception("Legacy phase error.");}
                    steps=0;while(fresh.NextStage!="gpu upload"){if(fresh.Step()||++steps>8)throw new Exception("Prepared phase error.");}
                    if(steps!=7)throw new Exception("Expected seven preparation stages.");
                    var a=old.Take();var b=fresh.Take();
                    try
                    {
                        if(!a.vertices.SequenceEqual(b.vertices)||!a.normals.SequenceEqual(b.normals)||!a.uv.SequenceEqual(b.uv)||
                            !a.colors32.SequenceEqual(b.colors32)||!a.triangles.SequenceEqual(b.triangles)||a.bounds!=b.bounds||b.vertexBufferCount!=1)
                            throw new Exception("Prepared mesh changed data/layout: "+file);
                        var sub=b.GetSubMesh(0);
                        if(sub.indexStart!=0||sub.indexCount!=data.triangles.Length||sub.firstVertex!=0||sub.vertexCount!=data.vertices.Length||sub.bounds!=b.bounds)
                            throw new Exception("Submesh bounds/range changed: "+file);
                        b.UploadMeshData(true);if(b.isReadable||b.bounds!=a.bounds)throw new Exception("Upload did not preserve bounds/free CPU copy.");
                        fresh.Dispose();if(!b)throw new Exception("Take did not transfer ownership.");
                    }
                    finally{Object.DestroyImmediate(a);Object.DestroyImmediate(b);}
                }
                lines.Add(file+"; vertices="+data.vertices.Length+"; indices="+data.triangles.Length+"; PASS");
            }
            var small=MapMeshFile.Read(files[1]);
            for(int cancel=0;cancel<=8;cancel++)
            {
                string name="Cancellation validation "+cancel;
                using(var upload=new MapMeshUpload(small,name)){for(int i=0;i<cancel;i++)upload.Step();}
                if(Resources.FindObjectsOfTypeAll<Mesh>().Any(m=>m.name==name))throw new Exception("Partial upload leaked at stage "+cancel);
            }
            File.WriteAllLines(Output+"/payload-verified.txt",lines.Concat(new[]{"PASS: cancel/dispose at all 0..8 stages releases owned mesh; Take transfers ownership; final upload removes CPU copy."}));
        }
        static Dictionary<string,string> Snapshot()
        {
            var files=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(string folder in new[]{"Assets/LocalP1World","Assets/LocalP1Terrain","Assets/StreamingAssets/WildernessChunks/P1TerrainLocal",
                "Assets/StreamingAssets/WildernessChunks/P1RailSurfaceLocal","Assets/StreamingAssets/WildernessChunks/P1ForestLocal","Assets/StreamingAssets/WildernessChunks/P1Engineering",
                "Assets/Art/P1WaterTransitions","Assets/Settings/LongJourneyP1"})
            foreach(string file in Directory.GetFiles(folder,"*",SearchOption.AllDirectories))files.Add(file,PcgEngineeringStreamWriter.Hash(file));
            files.Add(PcgLandmarkScene.ScenePath,PcgEngineeringStreamWriter.Hash(PcgLandmarkScene.ScenePath));return files;
        }
    }
}
