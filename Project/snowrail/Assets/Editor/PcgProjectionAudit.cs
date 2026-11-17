using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgProjectionAudit
    {
        [Serializable] sealed class Result
        {
            public int comparisons,decisionComparisons;public float maxViewportError,maxDepthError;
            public double[] nativeMs,snapshotMs;public double checksum;
        }
        public static void Run()
        {
            string folder=Environment.GetEnvironmentVariable("P1_PROJECTION_AUDIT");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(folder)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent audit required.");
                Directory.CreateDirectory(folder);EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                var rig=Object.FindObjectOfType<PcgTrainJourneyCamera>();var camera=rig.observer;
                var streams=Object.FindObjectsOfType<MapStreamController>();
                var bounds=streams.SelectMany(s=>s.chunks).Select(c=>c.WorldBounds).ToArray();
                var result=new Result();var samples=new List<Vector3>();var random=new System.Random(117);
                foreach(var b in bounds)samples.Add(b.center);
                for(int i=0;i<5000;i++)samples.Add(new Vector3((float)random.NextDouble()*2200,(float)random.NextDouble()*200-50,(float)random.NextDouble()*1200));
                var points=samples.ToArray();
                for(int pose=0;pose<12;pose++)
                {
                    camera.orthographic=pose%2==0;camera.orthographicSize=pose<6?35:600;
                    camera.fieldOfView=pose<6?60:86;camera.aspect=16f/9;camera.nearClipPlane=.06f;camera.farClipPlane=6000;
                    camera.transform.position=new Vector3(350+pose*110,50+pose*7,150+pose*43);
                    camera.transform.rotation=Quaternion.Euler(25+pose*3,pose*17,pose%3*7);
                    camera.ResetWorldToCameraMatrix();camera.ResetProjectionMatrix();
                    if(pose>=8){var matrix=camera.projectionMatrix;matrix.m02+=.18f;matrix.m12-=.11f;camera.projectionMatrix=matrix;}
                    if(pose>=10){var matrix=camera.worldToCameraMatrix;matrix.m03+=3;camera.worldToCameraMatrix=matrix;}
                    var snapshot=new MapCameraProjection(camera);
                    foreach(var p in points)
                    {
                        var a=camera.WorldToViewportPoint(p);var b=snapshot.Viewport(p);
                        float xy=Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y));float depth=Mathf.Abs(a.z-b.z);
                        result.maxViewportError=Mathf.Max(result.maxViewportError,xy);result.maxDepthError=Mathf.Max(result.maxDepthError,depth);result.comparisons++;
                        // Near the perspective divide, off-screen coordinates amplify
                        // float matrix roundoff; visible points retain a 0.13px bound.
                        bool onScreen=a.z>0&&a.x>=0&&a.x<=1&&a.y>=0&&a.y<=1;
                        if(xy>(onScreen?.0001f:Mathf.Max(.001f,Mathf.Max(Mathf.Abs(a.x),Mathf.Abs(a.y))*.0002f))||depth>.002f)
                            throw new Exception("Projection mismatch pose="+pose+" native="+a.ToString("F8")+" candidate="+b.ToString("F8")+" xy="+xy+" depth="+depth);
                    }
                    foreach(var b in bounds)
                    {
                        var a=camera.WorldToViewportPoint(b.center);var p=snapshot.Viewport(b.center);
                        float radius=b.extents.magnitude;
                        if(Visible(a,radius,camera)!=Visible(p,radius,camera))throw new Exception("Chunk visibility changed at pose "+pose);
                        result.decisionComparisons++;
                    }
                }
                camera.ResetWorldToCameraMatrix();camera.ResetProjectionMatrix();camera.orthographic=true;
                var native=new List<double>();var managed=new List<double>();double checksum=0;
                for(int pass=-1;pass<8;pass++)
                {
                    for(int order=0;order<2;order++)
                    {
                        bool useSnapshot=((pass+order)&1)==0;var snapshot=new MapCameraProjection(camera);var timer=System.Diagnostics.Stopwatch.StartNew();
                        for(int round=0;round<12;round++)foreach(var p in points){var v=useSnapshot?snapshot.Viewport(p):camera.WorldToViewportPoint(p);checksum+=v.x+v.y+v.z;}
                        timer.Stop();if(pass>=0)(useSnapshot?managed:native).Add(timer.Elapsed.TotalMilliseconds);
                    }
                }
                result.nativeMs=native.ToArray();result.snapshotMs=managed.ToArray();result.checksum=checksum;
                File.WriteAllText(Path.Combine(folder,"report.json"),JsonUtility.ToJson(result,true));
                File.WriteAllText(Path.Combine(folder,"verified.txt"),"PASS: native vs snapshot projection, actual chunk visibility across 12 camera poses including perspective/orthographic/off-axis/custom view matrices. No scene save or PCG generation. Timing is editor projection-loop scope, not runtime journey.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception e){if(!string.IsNullOrEmpty(folder))File.WriteAllText(Path.Combine(folder,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static bool Visible(Vector3 point,float radius,Camera camera)
        {
            if(point.z+radius<camera.nearClipPlane||point.z-radius>camera.farClipPlane)return false;
            float half=camera.orthographic?camera.orthographicSize:Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)*Mathf.Max(camera.nearClipPlane,point.z-radius);
            float ry=radius/Mathf.Max(.001f,2*half),rx=ry/camera.aspect;
            return point.x>=-rx&&point.x<=1+rx&&point.y>=-ry&&point.y<=1+ry;
        }
    }
}
