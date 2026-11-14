using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class MapProjectionReuseReview
    {
        static readonly MethodInfo Begin=typeof(MapDetailController).GetMethod("BeginView",BindingFlags.NonPublic|BindingFlags.Instance);
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/projection-reuse");
        [MenuItem("Snowrail/开发诊断/核对投影结果复用")]
        static void Run()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||SceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的主沙盘编辑状态运行。");
            string path=scene.path;byte[] saved=File.ReadAllBytes(path);Directory.CreateDirectory(Output);
            var layers=Object.FindObjectsOfType<MapDetailController>();
            if(layers.Length!=6||layers.Sum(l=>l.patches.Length)!=1686)throw new Exception("Unexpected current world.");
            var scratch=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            var cameras=new[]{new GameObject("Audit map").AddComponent<Camera>(),new GameObject("Audit window").AddComponent<Camera>()};
            var profiles=layers.Select(l=>Object.Instantiate(l.profile)).ToArray();
            var originals=layers.Select(l=>l.profile).ToArray();
            int comparisons=0,hits=0,changedViews=0;
            try
            {
                for(int layer=0;layer<layers.Length;layer++)layers[layer].profile=profiles[layer];
                for(int variant=0;variant<24;variant++)
                {
                    foreach(var camera in cameras)
                    {
                        camera.ResetProjectionMatrix();camera.ResetWorldToCameraMatrix();camera.ResetCullingMatrix();
                        camera.orthographic=camera==cameras[0];camera.orthographicSize=variant%3==0?24:variant%3==1?65:630;
                        camera.fieldOfView=45+variant;camera.nearClipPlane=.05f+variant*.01f;camera.farClipPlane=1000+variant*50;
                        camera.pixelRect=new Rect(0,0,1280,720+(variant%2)*180);camera.aspect=16f/9;
                        var focus=new Vector3(180+variant*65,4,200+variant*20);
                        camera.transform.position=camera.orthographic?focus+new Vector3(0,1,-1).normalized*camera.orthographicSize*2.6f:focus+Vector3.up*2;
                        camera.transform.rotation=camera.orthographic?Quaternion.LookRotation(focus-camera.transform.position):Quaternion.Euler(0,variant*47,0);
                        if(variant%4==1){var p=camera.projectionMatrix;p.m02+=.23f;p.m12-=.11f;camera.projectionMatrix=p;}
                        if(variant%4==2){var v=camera.worldToCameraMatrix;v.m03+=.37f;camera.worldToCameraMatrix=v;}
                    }
                    for(int n=0;n<layers.Length;n++)
                    {
                        var layer=layers[n];var profile=profiles[n];
                        profile.blendForestRepresentations=variant%2==0;profile.referenceTreeHeight=3+variant*.13f;
                        profile.enterNearPixels=12+variant;profile.leaveNearPixels=8+variant*.4f;
                        foreach(var camera in cameras)
                        {
                            var cache=Begin.Invoke(layer,new object[]{camera});changedViews++;
                            var evaluate=cache.GetType().GetMethod("Evaluate");
                            for(int i=0;i<layer.patches.Length;i++)
                            {
                                var patch=layer.patches[i];var bounds=patch.WorldBounds;
                                foreach(bool wasNear in new[]{false,true})
                                {
                                    var args=new object[]{i,patch,bounds,wasNear};
                                    MapDetailController.DisableProjectionCacheForAudit=true;
                                    var expected=evaluate.Invoke(cache,args);
                                    MapDetailController.DisableProjectionCacheForAudit=false;
                                    var actual=evaluate.Invoke(cache,args);var repeated=evaluate.Invoke(cache,args);
                                    if(!actual.Equals(expected)||!repeated.Equals(expected))throw new Exception("Projection result differs: "+patch.name);
                                    comparisons+=2;
                                }
                            }
                            hits+=(int)cache.GetType().GetProperty("Hits").GetValue(cache);
                        }
                    }
                }

                // Mutations between two traversals in the SAME editor frame.
                var controller=layers[0];var cameraTest=cameras[1];
                var test=new GameObject("Mutable patch");var chunk=test.AddComponent<MapStreamChunk>();
                chunk.localBounds=new Bounds(Vector3.zero,new Vector3(4,6,4));
                var patchTest=test.AddComponent<MapDetailPatch>();patchTest.stream=chunk;
                var replacement=new GameObject("Replacement patch").AddComponent<MapDetailPatch>();
                var previous=chunk.WorldBounds;
                chunk.localBounds=new Bounds(new Vector3(.000001f,0,0),chunk.localBounds.size);
                if(chunk.WorldBounds.Equals(previous))throw new Exception("Tiny local bound edit reused stale world bounds.");
                for(int mutation=0;mutation<16;mutation++)
                {
                    switch(mutation)
                    {
                        case 0: cameraTest.transform.position+=new Vector3(.0001f,0,0); break;
                        case 1: cameraTest.transform.rotation*=Quaternion.Euler(0,.001f,0); break;
                        case 2: cameraTest.fieldOfView+=.001f; break;
                        case 3: cameraTest.nearClipPlane+=.0001f; break;
                        case 4: cameraTest.farClipPlane+=.1f; break;
                        case 5: cameraTest.aspect=1.3f; break;
                        case 6: cameraTest.pixelRect=new Rect(0,0,800,600); break;
                        case 7: cameraTest.orthographic=true; break;
                        case 8: cameraTest.orthographicSize=17; break;
                        case 9: var p=cameraTest.projectionMatrix;p.m02+=.01f;cameraTest.projectionMatrix=p;break;
                        case 10: var v=cameraTest.worldToCameraMatrix;v.m03+=.01f;cameraTest.worldToCameraMatrix=v;break;
                        case 11: chunk.transform.SetPositionAndRotation(new Vector3(1,2,3),Quaternion.Euler(2,15,8));chunk.transform.localScale=new Vector3(2,.7f,1.2f);break;
                        case 12: chunk.localBounds=new Bounds(Vector3.one,new Vector3(8,3,7));break;
                        case 13: controller.profile.referenceTreeHeight+=.01f;break;
                        case 14: controller.profile.blendForestRepresentations=!controller.profile.blendForestRepresentations;break;
                        case 15: var c=cameraTest.cullingMatrix;c.m03+=1;cameraTest.cullingMatrix=c;break;
                    }
                    var cache=Begin.Invoke(controller,new object[]{cameraTest});var evaluate=cache.GetType().GetMethod("Evaluate");
                    foreach(var identity in new[]{patchTest,replacement,patchTest})
                    {
                        var args=new object[]{0,identity,chunk.WorldBounds,mutation%2==0};
                        MapDetailController.DisableProjectionCacheForAudit=true;var expected=evaluate.Invoke(cache,args);
                        MapDetailController.DisableProjectionCacheForAudit=false;
                        if(!evaluate.Invoke(cache,args).Equals(expected))throw new Exception("Same-frame mutation returned stale projection.");
                        comparisons++;
                    }
                }

                // Actual six-layer demand path, alternating cached/uncached in the
                // same camera state. Compare per-patch union visibility and near flags.
                var timing=new List<string>{"round,uncachedMs,cachedMs,hits"};
                var oldObservers=layers.Select(l=>l.observers).ToArray();
                try
                {
                    foreach(var layer in layers)layer.observers=cameras;
                    double Traverse(bool disabled)
                    {
                        MapDetailController.DisableProjectionCacheForAudit=disabled;
                        var timer=System.Diagnostics.Stopwatch.StartNew();
                        for(int repeat=0;repeat<20;repeat++)foreach(var layer in layers)layer.Refresh();
                        return timer.Elapsed.TotalMilliseconds;
                    }
                    Traverse(true);Traverse(false);
                    for(int round=0;round<6;round++)
                    {
                        double oldTime,newTime;
                        if(round%2==0){oldTime=Traverse(true);newTime=Traverse(false);}else{newTime=Traverse(false);oldTime=Traverse(true);}
                        MapDetailController.DisableProjectionCacheForAudit=true;foreach(var l in layers)l.Refresh();
                        var old=layers.SelectMany(l=>l.patches).Select(p=>(p.IsVisible,p.IsNear)).ToArray();
                        MapDetailController.DisableProjectionCacheForAudit=false;foreach(var l in layers)l.Refresh();
                        if(!old.SequenceEqual(layers.SelectMany(l=>l.patches).Select(p=>(p.IsVisible,p.IsNear))))throw new Exception("Demand union changed.");
                        timing.Add(FormattableString.Invariant($"{round},{oldTime:F4},{newTime:F4},{layers.Sum(l=>l.LastRefreshProjectionCacheHits)}"));
                    }
                }
                finally{for(int i=0;i<layers.Length;i++)layers[i].observers=oldObservers[i];}
                File.WriteAllLines(Output+"/stationary-traversal.csv",timing);
                File.WriteAllText(Output+"/verified.txt",$"PASS: {comparisons} exact visible/near/weight comparisons; {changedViews} view states; {hits} reused results. 24 actual six-layer dual-camera variants, both hysteresis histories, forest blend on/off, custom projections. Same-frame mutations of matrices, camera optics, pixel dimensions, transforms, local bounds, profile, and patch replacement passed; tiny local-bound edit detected. Actual demand union matches uncached traversal. Stationary micro timings only, not moving player FPS.\n");
            }
            catch(Exception e){File.WriteAllText(Output+"/failure.txt",e.ToString());throw;}
            finally
            {
                MapDetailController.DisableProjectionCacheForAudit=false;
                for(int i=0;i<layers.Length;i++)layers[i].profile=originals[i];
                foreach(var p in profiles)Object.DestroyImmediate(p);
                EditorSceneManager.CloseScene(scratch,true);EditorSceneManager.OpenScene(path);
                if(!saved.SequenceEqual(File.ReadAllBytes(path)))throw new Exception("Saved scene changed.");
                File.WriteAllText(Output+"/restored.txt",path+"; dirty="+SceneManager.GetActiveScene().isDirty+"; saved bytes unchanged");
            }
        }
    }
}
