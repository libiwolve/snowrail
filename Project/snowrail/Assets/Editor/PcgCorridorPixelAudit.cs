using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PcgCorridorPixelAudit
{
    [Serializable] public sealed class Pose {public Vector3 eye,side;}
    [Serializable] public sealed class Input {public Pose[] views;}
    [Serializable] public sealed class Hit {public string label;public float[] pixel,position,rayOrigin,rayDirection;public int triangle;public double idealRayPositionError;}
    [Serializable] public sealed class Report {public string cropSha256;public Hit[] hits;}
    public static void Run()
    {
        string folder=Environment.GetEnvironmentVariable("P1_PIXEL_AUDIT");
        try
        {
            if(!Application.isBatchMode||string.IsNullOrEmpty(folder)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent pixel audit required.");
            var expected=JsonUtility.FromJson<Report>(File.ReadAllText(folder+"/slab-picks/hits.json"));
            if(Snowrail.ArtTools.PcgGenerationFingerprint.HashFile(folder+"/after/crop.bin").ToLowerInvariant()!=expected.cropSha256)throw new Exception("Crop changed.");
            string sceneHash=Snowrail.ArtTools.PcgGenerationFingerprint.HashFile(Snowrail.ArtTools.PcgLandmarkScene.ScenePath);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var mesh=PcgCorridorWindowReview.MakeMesh(folder+"/after/crop.bin");
            var collider=new GameObject("Existing crop collider").AddComponent<MeshCollider>();collider.sharedMesh=mesh;
            var camera=new GameObject("Original shot camera").AddComponent<Camera>();
            var target=new RenderTexture(1280,720,24);target.Create();camera.targetTexture=target;
            var input=JsonUtility.FromJson<Input>(File.ReadAllText(folder+"/after/input.json"));var pose=input.views[2];
            camera.transform.SetPositionAndRotation(pose.eye,Quaternion.LookRotation(pose.side,Vector3.up));
            camera.aspect=1280f/720;camera.fieldOfView=Camera.HorizontalToVerticalFieldOfView(86,camera.aspect);
            camera.nearClipPlane=.06f;camera.farClipPlane=950;Physics.SyncTransforms();
            double maximum=0;var report=new Report{cropSha256=expected.cropSha256,hits=new Hit[expected.hits.Length]};
            for(int i=0;i<expected.hits.Length;i++)
            {
                var e=expected.hits[i];var ray=camera.ViewportPointToRay(new Vector3((e.pixel[0]+.5f)/1280,1-(e.pixel[1]+.5f)/720,0));
                if(!collider.Raycast(ray,out var hit,950))throw new Exception("Unity ray missed "+e.label);
                double error=Vector3.Distance(hit.point,new Vector3(e.position[0],e.position[1],e.position[2]));maximum=Math.Max(maximum,error);
                report.hits[i]=new Hit{label=e.label,pixel=e.pixel,triangle=hit.triangleIndex,position=new[]{hit.point.x,hit.point.y,hit.point.z},
                    rayOrigin=new[]{ray.origin.x,ray.origin.y,ray.origin.z},rayDirection=new[]{ray.direction.x,ray.direction.y,ray.direction.z},idealRayPositionError=error};
            }
            if(Snowrail.ArtTools.PcgGenerationFingerprint.HashFile(Snowrail.ArtTools.PcgLandmarkScene.ScenePath)!=sceneHash)throw new Exception("Daily scene changed.");
            File.WriteAllText(folder+"/slab-picks/unity-hits.json",JsonUtility.ToJson(report,true));
            File.WriteAllText(folder+"/slab-picks/native-capture.txt","CAPTURED: seven original screenshot-pixel rays and MeshCollider hits. Ideal double-precision pinhole max deviation metres="+maximum.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+". Cross-check using exported native rays before claiming independent intersection agreement. Daily scene unchanged; no terrain generation or rendering.");
            EditorApplication.Exit(0);
        }
        catch(Exception e){if(!string.IsNullOrEmpty(folder))File.WriteAllText(folder+"/slab-picks/failure.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
