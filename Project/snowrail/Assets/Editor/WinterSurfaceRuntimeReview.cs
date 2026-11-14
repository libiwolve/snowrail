using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    public static class WinterSurfaceRuntimeReview
    {
        const string Key="Snowrail.WinterSurfaceRuntimeReview";
        const string Scene="Assets/LocalWinterSurfaceContract/SurfaceContract.unity";
        [Serializable] sealed class Manifest {public Candidate candidate;}
        [Serializable] sealed class Candidate {public string revision,curveHash,stationHash;}
        [Serializable] sealed class Report {public int raisedCellQueries,arbitrarySurfaceQueries;public float maxRaise,maxQueryError;public bool bootstrapReady,consumerEnabled,savedReopened;public string scope="Actual Unity Play bootstrap and shared surface query contract only; not full scene driving or rendering acceptance.";}
        static WinterSurfaceRuntimeReview(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
        public static void Start()
        {
            try
            {
                if(File.Exists(Scene))throw new IOException("保留已有运行时地表验收场景。");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
                if(!p||!p.landscape)throw new Exception("统一源配方未完成。");
                var input=JsonUtility.FromJson<Manifest>(p.landscape.ecologyManifest.text).candidate;
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var service=new GameObject("共享地图查询").AddComponent<PcgMapSystem>();service.enabled=false;service.transform.position=p.world.mapSource.RootOffset;service.mapSource=p.world.mapSource;service.generationSettings=p.world.settings;
                var consumer=new GameObject("地表就绪后启用的验收对象");consumer.SetActive(false);
                var boot=new GameObject("共同地表运行时验收").AddComponent<PcgWorldBootstrap>();boot.world=p.world;boot.mapSystem=service;boot.consumers=consumer;
                boot.surfaceProfile=p.sharedSurface;boot.landscape=p.landscape;boot.expectedLandscapeFingerprint=p.landscape.ContentFingerprint;
                boot.expectedTerrainRevision=input.revision;boot.expectedCurveHash=input.curveHash;boot.expectedStationHash=input.stationHash;
                Directory.CreateDirectory(Path.GetDirectoryName(Scene));AssetDatabase.Refresh();
                if(!EditorSceneManager.SaveScene(scene,Scene))throw new IOException("地表验收场景保存失败。");
                EditorSceneManager.OpenScene(Scene);
                var reopened=Object.FindObjectOfType<PcgWorldBootstrap>();
                if(!reopened||!reopened.landscape||!reopened.surfaceProfile||reopened.expectedLandscapeFingerprint!=reopened.landscape.ContentFingerprint)throw new Exception("保存的地表引用丢失。");
                SessionState.SetBool(Key,true);SessionState.SetInt(Key+"Exit",-1);SessionState.SetString(Key+"Output",Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"));
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"),"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||SessionState.GetInt(Key+"Exit",-1)>=0)return;
            try
            {
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>();if(!boot)throw new Exception("运行时bootstrap缺失。");
                if(!string.IsNullOrEmpty(boot.Failure))throw new Exception(boot.Failure);
                if(!boot.IsReady)return;
                var service=boot.mapSystem;var map=service.Data;
                if(service.Surface==null||!ReferenceEquals(service.Surface.Map,map)||!boot.consumers.activeSelf)throw new Exception("查询地表未与运行时地图接通。");
                var data=boot.landscape.Read(map,boot.expectedTerrainRevision,boot.expectedCurveHash,boot.expectedStationHash);
                var report=new Report{bootstrapReady=true,consumerEnabled=true,savedReopened=true};
                foreach(int id in data.Delta.Keys)
                {
                    var cell=map.Cells[id];var hex=service.HexOf(id);
                    if(!service.TryGetLocalPosition(hex,out var local)||!service.Surface.TrySample(cell.X,cell.Z,out float expected)||
                        !service.TryGetWorldPosition(hex,out float x,out float y,out float z))throw new Exception("共同面坐标查询失败。");
                    report.maxQueryError=Mathf.Max(report.maxQueryError,Mathf.Abs(local.y-expected));
                    if(Vector3.Distance(service.Root.TransformPoint(local),new Vector3(x,y,z))>.0001f)throw new Exception("世界/局部坐标换算不一致。");
                    report.maxRaise=Mathf.Max(report.maxRaise,local.y-cell.Height);report.raisedCellQueries++;
                    if(id%17==0)
                    {
                        float px=cell.X+.2f,pz=cell.Z-.15f;
                        if(!service.TryGetLocalSurfaceHeight(px,pz,out float sampled)||!service.Surface.TrySample(px,pz,out float same)||Mathf.Abs(sampled-same)>.0001f)throw new Exception("任意地点地表查询不同源。");
                        report.arbitrarySurfaceQueries++;
                    }
                }
                if(report.maxQueryError>.0001f||report.maxRaise<1||report.raisedCellQueries!=data.Delta.Count)throw new Exception("运行时仍读取旧地面。");
                File.WriteAllText(Path.Combine(SessionState.GetString(Key+"Output",""),"runtime-surface.json"),JsonUtility.ToJson(report,true));
                SessionState.SetInt(Key+"Exit",0);EditorApplication.ExitPlaymode();
            }
            catch(Exception e){File.WriteAllText(Path.Combine(SessionState.GetString(Key+"Output",""),"failure.txt"),e.ToString());SessionState.SetInt(Key+"Exit",1);EditorApplication.ExitPlaymode();}
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredEditMode||!SessionState.GetBool(Key,false))return;
            int exit=SessionState.GetInt(Key+"Exit",-1);if(exit<0)return;
            SessionState.SetBool(Key,false);EditorApplication.Exit(exit);
        }
    }
}
