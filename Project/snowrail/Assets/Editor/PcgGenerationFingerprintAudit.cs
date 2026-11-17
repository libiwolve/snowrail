using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgGenerationFingerprintAudit
    {
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_FINGERPRINT_AUDIT");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent audit required.");
                Directory.CreateDirectory(output);
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var surface=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/Settings/ArtGuides/P1ProtectedSurface.asset");
                var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/ArtGuides/P1GroundForestOverview.mat");
                string sceneHash=PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath);
                var timer=System.Diagnostics.Stopwatch.StartNew();
                var actual=PcgGenerationFingerprint.Capture(presentation,surface,material,PcgLandmarkScene.ScenePath);timer.Stop();
                PcgGenerationFingerprint.SaveNew(Path.Combine(output,"current-input-observation.json"),actual);
                // Observation is evidence only. Never write it into the existing cache
                // as provenance for meshes produced before this mechanism existed.
                PcgGenerationFingerprint.RequireSame(actual,PcgGenerationFingerprint.Read(Path.Combine(output,"current-input-observation.json")));
                if(!actual.files.Any(f=>f.path.EndsWith("long_rail_curve_p1.json"))||!actual.files.Any(f=>f.path.EndsWith("long_stations_p1.json"))||
                   !actual.files.Any(f=>f.path.EndsWith("PcgForestGroundProxy.cs"))||!actual.files.Any(f=>f.path.EndsWith("MapProtectedSurface.cs")))throw new Exception("Required data/generator dependency missing.");
                string fixtures="Library/GenerationFingerprintAudit-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(fixtures);
                string a=fixtures+"/source.bin",b=fixtures+"/extra.bin",stamp=fixtures+"/stamp.json";
                File.WriteAllText(a,"ABCD");File.WriteAllText(b,"EXTRA");
                var baseline=PcgGenerationFingerprint.FromFiles(new[]{a});PcgGenerationFingerprint.SaveNew(stamp,baseline);
                int rejected=0;
                var time=File.GetLastWriteTimeUtc(a);File.WriteAllText(a,"WXYZ");File.SetLastWriteTimeUtc(a,time);
                Reject(()=>PcgGenerationFingerprint.RequireSame(baseline,PcgGenerationFingerprint.FromFiles(new[]{a})),"same length/time content mutation");
                File.WriteAllText(a,"ABCD");File.SetLastWriteTimeUtc(a,time);PcgGenerationFingerprint.VerifyFiles(baseline);
                Reject(()=>PcgGenerationFingerprint.RequireSame(baseline,PcgGenerationFingerprint.FromFiles(new[]{a,b})),"new dependency");
                Reject(()=>PcgGenerationFingerprint.RequireSame(PcgGenerationFingerprint.FromFiles(new[]{a,b}),baseline),"removed dependency");
                var corrupt=JsonUtility.FromJson<PcgGenerationFingerprint.Document>(JsonUtility.ToJson(baseline));corrupt.files[0].sha256=new string('0',64);
                Reject(()=>PcgGenerationFingerprint.RequireSame(corrupt,baseline),"tampered manifest");
                Reject(()=>PcgGenerationFingerprint.Read(fixtures+"/missing.json"),"unstamped cache");
                Reject(()=>PcgGenerationFingerprint.SaveNew(stamp,baseline),"overwrite provenance");
                File.Delete(a);Reject(()=>PcgGenerationFingerprint.VerifyFiles(baseline),"missing output");
                if(PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath)!=sceneHash||File.Exists("Assets/LocalP1World/SharedSurface/inputs.json"))throw new Exception("Audit changed scene or retroactively stamped existing cache.");
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"PASS: current real inputs enumerated and content-hashed ({actual.files.Length} files, {timer.Elapsed.TotalSeconds:F3}s); immutable stamp roundtrip. Seven rejection controls: same-size/time content change, added/removed dependency, tampered manifest, absent provenance, overwrite, missing output. Scene unchanged; existing legacy cache not stamped. No world loading, PCG generation, terrain rebuild or runtime journey.\nDigest={actual.digest}\nRejected={rejected}");
                EditorApplication.Exit(0);
                void Reject(Action action,string label){try{action();}catch(Exception e) when(e is IOException||e is InvalidDataException){rejected++;return;}throw new Exception("Failed to reject "+label);}
            }
            catch(Exception e){if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
