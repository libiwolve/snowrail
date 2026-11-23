using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    public static class PcgSavedWorldSceneAudit
    {
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_SAVED_OPEN_AUDIT");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent audit required.");
                Directory.CreateDirectory(output);string before=PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath);
                var timer=System.Diagnostics.Stopwatch.StartNew();PcgLandmarkScene.OpenCurrent();timer.Stop();double first=timer.Elapsed.TotalSeconds;
                timer.Restart();PcgLandmarkScene.OpenCurrent();timer.Stop();double second=timer.Elapsed.TotalSeconds;
                var scene=SceneManager.GetActiveScene();var bootstrap=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                string original=bootstrap.expectedCurveHash;int rejected=0;
                try{bootstrap.expectedCurveHash=new string('0',64);PcgSavedWorldScene.Verify(scene);}catch(InvalidDataException){rejected++;}finally{bootstrap.expectedCurveHash=original;}
                original=bootstrap.expectedStationHash;
                try{bootstrap.expectedStationHash=new string('0',64);PcgSavedWorldScene.Verify(scene);}catch(InvalidDataException){rejected++;}finally{bootstrap.expectedStationHash=original;}
                original=bootstrap.expectedTerrainRevision;
                try{bootstrap.expectedTerrainRevision="invalid-revision";PcgSavedWorldScene.Verify(scene);}catch(InvalidDataException){rejected++;}finally{bootstrap.expectedTerrainRevision=original;}
                if(rejected!=3||PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath)!=before||bootstrap.IsReady)throw new Exception("Saved scene modified, world prepared, or stale contract accepted.");
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"PASS: actual normal OpenCurrent menu opens existing daily scene twice without preparing MapData or saving scene. Four-layer references and actual rail/station/version bindings checked. Three stale-binding controls rejected; all temporary fields restored in memory, no scene save.\nFirstSeconds={first:F4}\nSecondSeconds={second:F4}\nSceneSha256={before}\n");
                EditorApplication.Exit(0);
            }
            catch(Exception e){if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
