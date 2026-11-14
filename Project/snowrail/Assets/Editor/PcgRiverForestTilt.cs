using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.ArtTools
{
    // Reuse the existing nine chunks and atlas; only the view and material change.
    public static class PcgRiverForestTilt
    {
        public static void Run()
        {
            bool staggered=Environment.GetEnvironmentVariable("P1_FOREST_STAGGERED")=="1";
            string folder=staggered?"Assets/LocalSandboxCache/ForestStaggeredReview":"Assets/LocalSandboxCache/ForestMotionCheck";
            string output=Environment.GetEnvironmentVariable("P1_FOREST_TILT");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||File.Exists(folder+"/ShapeTransition.mat"))throw new Exception("New independent review required.");
                Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                var scene=EditorSceneManager.OpenScene("Assets/LocalSandboxCache/RiverForestReview/RiverForestReview.unity");
                var roots=scene.GetRootGameObjects();var camera=roots.Select(o=>o.GetComponent<Camera>()).Single(c=>c);
                foreach(var name in new[]{"Forest","Terrain"})foreach(var lod in new[]{"near","far"})roots.Single(o=>o.name==name+" - "+lod).SetActive(lod=="far");
                var parts=roots.Single(o=>o.name=="Forest - far").GetComponentsInChildren<MeshRenderer>();
                var original=parts.Select(m=>m.sharedMaterial).Distinct().Single();
                var shader=Shader.Find(staggered?"Snowrail/Journey Forest Staggered Crowns":"Hidden/Snowrail/Forest shape transition");if(!shader||!shader.isSupported||!original.mainTexture)throw new Exception("No usable atlas/shader");
                var candidate=new Material(shader){name="ShapeTransition",mainTexture=original.mainTexture};AssetDatabase.CreateAsset(candidate,folder+"/ShapeTransition.mat");
                var focus=parts.OrderByDescending(m=>m.GetComponent<MeshFilter>().sharedMesh.vertexCount).First().bounds.center;
                camera.orthographic=true;camera.aspect=1280f/720;camera.allowMSAA=false;
                foreach(string arm in new[]{"original","shapes"}){
                    foreach(var part in parts)part.sharedMaterial=arm=="original"?original:candidate;
                    var dir=Path.Combine(output,arm);Directory.CreateDirectory(dir);
                    for(int i=0;i<31;i++){
                        float t=i/30f,angle=Mathf.Lerp(22,51,t)*Mathf.Deg2Rad;
                        var eye=new Vector3(.38f,0,-.925f).normalized*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle);
                        camera.transform.position=focus+eye*160;camera.transform.rotation=Quaternion.LookRotation(-eye);
                        camera.orthographicSize=Mathf.Lerp(30,44,t);
                        PcgShoreSurfaceReview.Capture(camera,Path.Combine(dir,i.ToString("D2")+".png"));
                    }
                }
                AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,folder+"/RiverForestTilt.unity"))throw new Exception("Cannot save review scene");
                File.WriteAllText(Path.Combine(output,"captured.txt"),$"Loaded existing river bend scene, {parts.Length} forest chunks, fixed focus {focus}. 31 paired pitch/zoom poses, 22 to 51 degrees, ortho 30 to 44. Far forest and far terrain only. Independent scene copy, no PCG. Not near/far streaming or performance verification.");EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}

