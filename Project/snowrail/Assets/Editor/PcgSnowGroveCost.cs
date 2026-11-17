using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgSnowGroveCost
    {
        [Serializable]sealed class Result{public string arm;public double[] msPerDraw;}
        [Serializable]sealed class Report{public string gpu,scope;public Result[] arms;public int sameDenseProxyMaxByteDifference,changedPixels;}
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_WHITE_FOREST");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Isolated cost study only");
                var folder=Environment.GetEnvironmentVariable("P1_GROVE_PRESET")=="stands"?"WhiteWoodland02":"WhiteWoodland01";
                var scene=EditorSceneManager.OpenScene("Assets/LocalSandboxCache/"+folder+"/SnowGrove.unity");
                var site=scene.GetRootGameObjects().Single(g=>g.activeSelf&&g.name.StartsWith("Region "));int id=int.Parse(site.name.Substring(7));
                var before=site.transform.Find("Original near").gameObject;var after=site.transform.Find("Grove near").gameObject;
                var far=site.transform.Find("Grove cards").gameObject;var prev=site.transform.Find("Previous proxy (comparison only)").gameObject;
                var centre=far.transform.Find("Cards"+id+"_"+id).gameObject;var camera=Object.FindObjectOfType<Camera>();
                var target=RenderTexture.GetTemporary(960,540,24);camera.targetTexture=target;var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
                var arms=new[]{"old-near-9-blocks","dense-near-9-blocks","dense-cards-9-blocks","dense-card-centre","dense-old-proxy-centre"};
                void Select(int arm){
                    before.SetActive(arm==0);after.SetActive(arm==1);far.SetActive(arm==2||arm==3);prev.SetActive(arm==4);
                    foreach(Transform g in far.transform)g.gameObject.SetActive(arm==2||g.gameObject==centre);
                }
                var report=new Report{gpu=SystemInfo.graphicsDeviceName,scope="Editor 960x540 one fixed view, same ground. Rotating 8-draw batches synchronized via 1-pixel readback; not gameplay FPS or total memory.",arms=arms.Select(a=>new Result{arm=a,msPerDraw=new double[11]}).ToArray()};
                for(int round=-1;round<11;round++)for(int k=0;k<arms.Length;k++){
                    int arm=(k+round+1)%arms.Length;Select(arm);camera.Render();Sync();
                    var w=System.Diagnostics.Stopwatch.StartNew();for(int j=0;j<8;j++)camera.Render();Sync();w.Stop();
                    if(round>=0)report.arms[arm].msPerDraw[round]=w.Elapsed.TotalMilliseconds/8;
                }
                void Sync(){RenderTexture.active=target;pixel.ReadPixels(new Rect(0,0,1,1),0,0,false);}
                Color32[] Capture(int arm){Select(arm);camera.Render();RenderTexture.active=target;var im=new Texture2D(960,540,TextureFormat.RGB24,false);
                    im.ReadPixels(new Rect(0,0,960,540),0,0,false);var data=im.GetPixels32();File.WriteAllBytes(Path.Combine(output,arms[arm]+".png"),im.EncodeToPNG());Object.DestroyImmediate(im);return data;}
                var x=Capture(3);var y=Capture(4);
                for(int i=0;i<x.Length;i++){int d=Math.Max(Math.Abs(x[i].r-y[i].r),Math.Max(Math.Abs(x[i].g-y[i].g),Math.Abs(x[i].b-y[i].b)));if(d!=0)report.changedPixels++;report.sameDenseProxyMaxByteDifference=Math.Max(report.sameDenseProxyMaxByteDifference,d);}
                camera.targetTexture=null;RenderTexture.active=null;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(pixel);
                File.WriteAllText(Path.Combine(output,"render-cost.json"),JsonUtility.ToJson(report,true));
                if(report.changedPixels!=0)throw new Exception("Optimized forest card differs from reference: "+report.changedPixels+" pixels");
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"cost-failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
