using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgSnowFootArt
    {
        public static void Run(){
            const string folder="Assets/LocalSandboxCache/SnowFootArt";
            string output=Environment.GetEnvironmentVariable("P1_SNOW_FOOT_ART");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||Directory.Exists(folder))throw new Exception("New isolated snow-foot study required");
                var scene=EditorSceneManager.OpenScene("Assets/LocalSandboxCache/EastTundraSnow/EastTundraSnow.unity");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/EastTundraSnow/EasternTundra.asset");
                var renderers=GameObject.Find("东岭 · 雪地与成片树林").GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial==p.terrainMaterial).ToArray();
                if(renderers.Length==0)throw new Exception("No eastern snow meshes in scene");
                var cam=GameObject.Find("东岭画面").GetComponent<Camera>();cam.orthographic=false;cam.fieldOfView=64;
                var eye=new Vector3(1832.60f,7.00f,536.12f);var lateral=new Vector3(-.85658f,0,.51601f);var forward=new Vector3(.51601f,0,.85658f);
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(lateral+forward*.18f-Vector3.up*.035f));
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"before.png"));
                Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                var mat=new Material(p.terrainMaterial){name="Snow drifts at the foot"};
                var field=PcgSnowReliefArt.PaintField(p.world.mapSource.Load(),p.sharedSurface,folder,4.4f,7.6f);mat.SetTexture("_Shape",field);
                AssetDatabase.CreateAsset(mat,folder+"/SnowFoot.mat");var recipe=Object.Instantiate(p);recipe.terrainMaterial=mat;AssetDatabase.CreateAsset(recipe,folder+"/SnowFoot.asset");
                foreach(var r in renderers)r.sharedMaterial=mat;
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"window.png"));
                var off=new Vector3(55,104,-104);cam.orthographic=true;cam.orthographicSize=84;cam.transform.SetPositionAndRotation(new Vector3(1810,13,574)+off,Quaternion.LookRotation(-off));
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"ridge.png"));
                if(!EditorSceneManager.SaveScene(scene,folder+"/SnowFoot.unity"))throw new IOException("Could not save art");
                AssetDatabase.SaveAssets();File.WriteAllText(Path.Combine(output,"saved.txt"),folder+"/SnowFoot.unity");EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
