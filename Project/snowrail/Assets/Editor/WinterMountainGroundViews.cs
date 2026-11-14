using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Inspect the actual saved terrain without forest cards; never save visibility changes.
    public static class WinterMountainGroundViews
    {
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            string scene=Environment.GetEnvironmentVariable("SNOWRAIL_VIEW_SCENE")??"Assets/LocalWinterRangeForestV03Snow/RangeForestPreview.unity";
            try
            {
                Directory.CreateDirectory(output);string hash=PcgGenerationFingerprint.HashFile(scene);
                EditorSceneManager.OpenScene(scene);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                foreach(var chunk in Object.FindObjectsOfType<MapStreamChunk>().Where(c=>c.forestInstances))chunk.gameObject.SetActive(false);
                var root=Object.FindObjectOfType<PcgWorldBootstrap>().world.mapSource.RootOffset;
                var camera=Camera.main;
                foreach(var view in new[]{("A",new Vector3(1650,20,800)),("B",new Vector3(1690,18,116)),("C",new Vector3(1662,20,478))})
                {
                    var centre=view.Item2+root;var off=new Vector3(90,200,-210);
                    camera.orthographic=true;camera.orthographicSize=130;camera.transform.SetPositionAndRotation(centre+off,Quaternion.LookRotation(-off));
                    WinterTeamViews.Save(camera,"ground-"+view.Item1,1600,1000);
                }
                if(hash!=PcgGenerationFingerprint.HashFile(scene))throw new IOException("原场景改变。");
                File.WriteAllText(Path.Combine(output,"capture.txt"),"Saved terrain overview with forest chunk GameObjects temporarily hidden. Source scene SHA unchanged: "+hash+". Not a train drive.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
