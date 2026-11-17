using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.ArtTools;

public static class PcgDetailReplayDelivery
{
    public static void Run()
    {
        try
        {
            SelectionReplay.Run();
            string output=Environment.GetEnvironmentVariable("P1_REPLAY_OUT");
            var actual=File.ReadAllLines(output+"-semantics.csv");
            var expected=File.ReadAllLines(Environment.GetEnvironmentVariable("P1_EXPECTED_SEMANTICS"));
            if(actual.Length!=193 || !actual.SequenceEqual(expected))throw new Exception("Detail selection diverged from baseline.");
            // Discard all replay cameras and transient component changes before building.
            EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
            File.WriteAllText(output+"-match.txt","PASS: 192 saved layer snapshots match old selector/detail semantics. Per-camera rendering requires the Player check.");
            PcgMeshUploadDelivery.Run();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
