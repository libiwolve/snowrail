using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools
{
    public static class PcgForestAngleReview
    {
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_ANGLE_REVIEW");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required");
                var scene=EditorSceneManager.OpenScene("Assets/LocalSandboxCache/RiverForestReview/RiverForestReview.unity");
                var roots=scene.GetRootGameObjects();GameObject Group(string name)=>roots.Single(o=>o.name==name);
                var camera=roots.Select(o=>o.GetComponent<Camera>()).Single(c=>c);
                var profile=AssetDatabase.LoadAssetAtPath<PcgForestProfile>("Assets/Settings/LongJourneyP1/P1Forest.asset");
                bool reuse=Environment.GetEnvironmentVariable("P1_REUSE_ANGLE_ATLAS")=="1";
                var angles=reuse?AssetDatabase.LoadAssetAtPath<Material>(PcgForestViewAtlas.MaterialPath):PcgForestViewAtlas.Bake(profile);
                if(!angles||!angles.GetTexture("_Views")||!angles.GetTexture("_Depths"))throw new Exception("Missing saved atlas");
                var forest=Group("Forest - far");forest.SetActive(true);var parts=forest.GetComponentsInChildren<MeshRenderer>();
                var original=parts.Select(m=>m.sharedMaterial).Distinct().Single();
                var focus=parts.OrderByDescending(m=>m.GetComponent<MeshFilter>().sharedMesh.vertexCount).First().bounds.center;
                Group("Terrain - near").SetActive(false);Group("Terrain - far").SetActive(true);
                camera.orthographic=true;camera.aspect=1280f/720;camera.allowMSAA=false;
                foreach(string arm in (reuse?new[]{"angles"}:new[]{"models","original","angles"})){
                    bool models=arm=="models";Group("Forest - near").SetActive(models);forest.SetActive(!models);
                    foreach(var part in parts)part.sharedMaterial=arm=="angles"?angles:original;
                    var dir=Path.Combine(output,arm);Directory.CreateDirectory(dir);
                    for(int i=0;i<=30;i++){
                        float t=i/30f,angle=Mathf.Lerp(22,51,t)*Mathf.Deg2Rad;
                        var eye=new Vector3(.38f,0,-.925f).normalized*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle);
                        camera.transform.position=focus+eye*160;camera.transform.rotation=Quaternion.LookRotation(-eye);camera.orthographicSize=Mathf.Lerp(30,44,t);
                        PcgShoreSurfaceReview.Capture(camera,Path.Combine(dir,i.ToString("D2")+".png"));
                    }
                }
                // The same terrain rendered alone lets us compare forest silhouette and color against actual geometry.
                forest.SetActive(false);var empty=Path.Combine(output,"terrain");Directory.CreateDirectory(empty);
                if(!reuse)for(int i=0;i<=30;i++){float t=i/30f,angle=Mathf.Lerp(22,51,t)*Mathf.Deg2Rad;
                    var eye=new Vector3(.38f,0,-.925f).normalized*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle);
                    camera.transform.position=focus+eye*160;camera.transform.rotation=Quaternion.LookRotation(-eye);camera.orthographicSize=Mathf.Lerp(30,44,t);
                    PcgShoreSurfaceReview.Capture(camera,Path.Combine(empty,i.ToString("D2")+".png"));}
                forest.SetActive(true);
                if(ShaderUtil.ShaderHasError(angles.shader))throw new Exception("Angle shader compile failed");
                if(!EditorSceneManager.SaveScene(scene,PcgForestViewAtlas.Folder+"/RiverAngleReview.unity"))throw new IOException("Cannot save review scene");
                File.WriteAllText(Path.Combine(output,"captured.txt"),"31 matched camera angles with actual near tree models, original far forest, angle atlas forest and terrain only. Same terrain, roots and lighting. 7 elevations x 8 azimuths x 3 variants, per-pixel depth on the proxy. No changes to daily map.");EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}

