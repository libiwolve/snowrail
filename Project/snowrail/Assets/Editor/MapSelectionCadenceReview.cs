using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

internal static class MapSelectionCadenceReview
{
    static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-14/selection-cadence");
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static readonly MethodInfo Select=typeof(MapStreamController).GetMethod("RefreshSelection",Flags);
    static readonly FieldInfo Selected=typeof(MapStreamController).GetField("selected",Flags);
    static void RequireScene()
    {
        var scene=EditorSceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")throw new Exception("Saved current main scene required");
    }
    [MenuItem("Snowrail/开发诊断/核对选块刷新边界")]
    static void Review()
    {
        RequireScene();Directory.CreateDirectory(Output);
        var scene=EditorSceneManager.GetActiveScene();var saved=File.ReadAllBytes(scene.path);string path=scene.path;
        var layers=Object.FindObjectsOfType<MapStreamController>();
        if(layers.Sum(l=>l.chunks.Length)!=1708||layers.Any(l=>l.Loading||l.ResidentCount>0))throw new Exception("Expected current unloaded map");
        var originals=layers.Select(l=>l.profile).ToArray();var profiles=originals.Select(Object.Instantiate).ToArray();
        var oldObservers=layers.Select(l=>l.detail.observers).ToArray();var oldFoci=layers.Select(l=>l.detail.detailFoci).ToArray();
        var scratch=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        var map=new GameObject("Cadence map").AddComponent<Camera>();var window=new GameObject("Cadence window").AddComponent<Camera>();
        var focus=new GameObject("Cadence focus").transform;
        var checks=new List<string>();int memberships=0;
        try
        {
            for(int i=0;i<layers.Length;i++){layers[i].profile=profiles[i];layers[i].detail.observers=new[]{map,window};layers[i].detail.detailFoci=new[]{focus};profiles[i].selectionRefreshSeconds=.05f;}
            map.orthographic=true;window.fieldOfView=65;window.nearClipPlane=.06f;
            foreach(var cam in new[]{map,window}){cam.enabled=true;cam.pixelRect=new Rect(0,0,1280,720);cam.aspect=16f/9;cam.farClipPlane=6000;}
            void Run(MapStreamController layer,float time)=>Select.Invoke(layer,new object[]{time,Math.Max(1,layer.profile.maxMeshMiB)*1048576L});
            MapStreamChunk[] Chosen(MapStreamController layer)=>((HashSet<MapStreamChunk>)Selected.GetValue(layer)).OrderBy(c=>c.relativeFile,StringComparer.Ordinal).ToArray();
            for(int view=0;view<18;view++)
            {
                focus.position=new Vector3(400+view*85,5,250+view*19);map.orthographicSize=new[]{24f,65f,160f,630f}[view%4];
                map.transform.position=focus.position+new Vector3(0,85,-65);map.transform.LookAt(focus);
                window.transform.position=focus.position+Vector3.up;window.transform.rotation=Quaternion.Euler(0,view*37,0);
                foreach(var layer in layers)
                {
                    layer.detail.Refresh();float t=10+view;
                    Run(layer,t);var chosen=Chosen(layer);int passes=layer.SelectionPasses;
                    Run(layer,t+.01f);
                    if(layer.SelectionPasses!=passes||!chosen.SequenceEqual(Chosen(layer))||chosen.Any(c=>Mathf.Abs(c.LastNeeded-(t+.01f))>.00001f))throw new Exception($"Unchanged demand reuse or LastNeeded failed: view={view}, layer={layer.name}, interval={layer.profile.selectionRefreshSeconds}, passes={passes}->{layer.SelectionPasses}, chosen={chosen.Length}/{Chosen(layer).Length}, firstTime={(chosen.Length>0?chosen[0].LastNeeded:-1)}, wantedTime={t+.01f}");
                    Run(layer,t+.051f);if(layer.SelectionPasses!=passes+1)throw new Exception("Maximum interval missed");
                    var due=Chosen(layer);layer.profile.selectionRefreshSeconds=0;Run(layer,t+.052f);
                    if(!due.SequenceEqual(Chosen(layer)))throw new Exception("Due selection differs from every-frame baseline");
                    layer.profile.selectionRefreshSeconds=.05f;memberships++;
                }
            }
            foreach(var layer in layers)
            {
                float now=50;Run(layer,now);
                void MustRefresh(string name,Action mutation)
                {
                    int passes=layer.SelectionPasses;mutation();layer.detail.Refresh();now+=.001f;Run(layer,now);
                    if(layer.SelectionPasses!=passes+1)throw new Exception("Immediate refresh missing: "+name);
                    var actual=Chosen(layer);layer.profile.selectionRefreshSeconds=0;Run(layer,now);
                    if(!actual.SequenceEqual(Chosen(layer)))throw new Exception("Baseline membership mismatch: "+name);
                    layer.profile.selectionRefreshSeconds=.05f;checks.Add(layer.name+": "+name);
                }
                MustRefresh("count budget",()=>layer.profile.maxResidentChunks=1);
                MustRefresh("byte budget",()=>layer.profile.maxMeshMiB++);
                MustRefresh("prefetch radius",()=>layer.profile.prefetchRadius+=1);
                MustRefresh("prefetch ratio",()=>layer.profile.cameraPrefetchRatio+=.01f);
                var originalChunks=layer.chunks;MustRefresh("chunk array replacement",()=>layer.chunks=layer.chunks.ToArray());layer.chunks=originalChunks;
                MustRefresh("detail disable callback",()=>typeof(MapDetailController).GetMethod("OnDisable",Flags).Invoke(layer.detail,null));
                int pass=layer.SelectionPasses;Run(layer,now-1);if(layer.SelectionPasses!=pass+1)throw new Exception("Clock reset reused stale selection");
                typeof(MapStreamController).GetMethod("OnDisable",Flags).Invoke(layer,null);typeof(MapStreamController).GetMethod("OnEnable",Flags).Invoke(layer,null);pass=layer.SelectionPasses;Run(layer,now-1+.001f);
                if(layer.SelectionPasses!=pass+1)throw new Exception("Enable reused stale selection");
            }
            // A zoom/turn/focus jump must publish its demand change before selection.
            foreach(var layer in layers){layer.detail.Refresh();Run(layer,90);}
            map.orthographicSize=1;map.transform.position=new Vector3(30000,30000,30000);window.enabled=false;focus.position=map.transform.position;
            int changed=0;
            foreach(var layer in layers)
            {
                var revision=layer.detail.DemandRevision;int passes=layer.SelectionPasses;layer.detail.Refresh();Run(layer,90.001f);
                if(revision!=layer.detail.DemandRevision){changed++;if(layer.SelectionPasses!=passes+1)throw new Exception("New camera demand was delayed");}
            }
            if(changed==0)throw new Exception("No actual visibility change exercised");
            File.WriteAllText(Output+"/boundaries-passed.txt",$"PASS: {memberships} due selection memberships equal every-frame baseline; stable reuse and live LastNeeded; {checks.Count} immediate settings/lifecycle checks; actual camera demand changed {changed} layers and refreshed immediately. 18 dual-camera states on current 1708 chunks. No loads, no frame-rate claim.\n"+string.Join("\n",checks));
        }
        catch(Exception e){File.WriteAllText(Output+"/boundaries-failed.txt",e.ToString());throw;}
        finally
        {
            for(int i=0;i<layers.Length;i++){layers[i].profile=originals[i];layers[i].detail.observers=oldObservers[i];layers[i].detail.detailFoci=oldFoci[i];}
            foreach(var p in profiles)Object.DestroyImmediate(p);
            EditorSceneManager.CloseScene(scratch,true);EditorSceneManager.OpenScene(path);
            if(!saved.SequenceEqual(File.ReadAllBytes(path)))throw new Exception("Saved scene changed");
        }
    }
    [MenuItem("Snowrail/开发诊断/启用当前层的50毫秒选块刷新")]
    static void Enable()
    {
        RequireScene();if(!File.Exists(Output+"/boundaries-passed.txt"))throw new Exception("Boundary review required first");
        var profiles=Object.FindObjectsOfType<MapStreamController>().Select(l=>l.profile).Distinct().ToArray();
        var lines=new List<string>();Directory.CreateDirectory(Output+"/profile-backups");
        foreach(var p in profiles)
        {
            string path=AssetDatabase.GetAssetPath(p);if(string.IsNullOrEmpty(path)||path.StartsWith("Assets/Local"))throw new Exception("Use portable source budget assets");
            string backup=Output+"/profile-backups/"+AssetDatabase.AssetPathToGUID(path)+".asset.txt";
            if(!File.Exists(backup))File.Copy(path,backup);
            p.selectionRefreshSeconds=.05f;EditorUtility.SetDirty(p);lines.Add(path);
        }
        AssetDatabase.SaveAssets();File.WriteAllLines(Output+"/enabled-profiles.txt",lines);
    }
}
