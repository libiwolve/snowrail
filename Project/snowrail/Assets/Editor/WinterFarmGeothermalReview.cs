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
    [InitializeOnLoad]
    internal static class WinterFarmGeothermalReview
    {
        const string Key="Snowrail.FarmGeothermalReview";
        static float firstArc=-1,started;
        static bool oldBackground;
        static double deadline;
        static WinterFarmGeothermalReview()
        {
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=state=>
            {
                if(!SessionState.GetBool(Key,false))return;
                if(state==PlayModeStateChange.EnteredPlayMode){oldBackground=Application.runInBackground;Application.runInBackground=true;deadline=EditorApplication.timeSinceStartup+120;}
                if(state==PlayModeStateChange.ExitingPlayMode)Application.runInBackground=oldBackground;
                if(state==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);File.WriteAllText(WinterFarmGeothermal.Output+"/restored.txt",EditorSceneManager.GetActiveScene().path+"; dirty="+EditorSceneManager.GetActiveScene().isDirty);}
            };
        }
        [MenuItem("Snowrail/开发诊断/核对桃花源天然热源接入")]
        static void Start()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的正常旅程编辑状态核对。");
            PcgSavedWorldScene.Verify(scene);SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||!EditorApplication.isPlayingOrWillChangePlaymode)return;
            EditorApplication.QueuePlayerLoopUpdate();
            try
            {
                if(deadline>0&&EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("天然热源或列车未在观察时间内就绪。");
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>();
                if(!boot)return;
                if(!string.IsNullOrEmpty(boot.Failure))throw new InvalidOperationException(boot.Failure);
                if(!boot.IsReady)return;
                var journey=Object.FindObjectOfType<PcgTrainJourney>();if(!journey||!journey.Convoy)return;
                if(firstArc<0){firstArc=journey.Convoy.Progress;started=Time.unscaledTime;}
                if(Time.unscaledTime-started<4||journey.Convoy.Progress-firstArc<20)return;
                if(!boot.mapSystem.Data.Layout.TryGetPlace("p1-farm-433343",out var farm)||farm.Geothermal==null)
                    throw new InvalidDataException("地点查询缺少指定天然热源。");
                if(boot.mapSystem.Data.Layout.Places.Count(p=>p.Geothermal!=null)!=1)
                    throw new InvalidDataException("天然热源意外作用于其他地点。");
                var well=Object.FindObjectsOfType<PcgGeothermalWellExterior>().Single();
                var world=boot.mapSystem.Root.TransformPoint(farm.Geothermal.MapPosition);
                if(Vector3.Distance(well.transform.position,world)>.002f||!well.gameObject.activeInHierarchy||
                    well.sourceFingerprint!=farm.Geothermal.SourceHash||farm.Geothermal.Strength<=0)
                    throw new InvalidDataException("实际井口与地点资源位置/版本不符。");
                if(boot.Locations==null||boot.Locations.AtWorldPosition(world).Place?.Geothermal?.SourceId!=farm.Geothermal.SourceId)
                    throw new InvalidDataException("按世界位置查询未返回同一天然热源。");
                int particles=well.GetComponentsInChildren<ParticleSystem>().Sum(ps=>ps.particleCount);
                if(particles==0)throw new InvalidDataException("实际运行时井口没有蒸汽。");
                if(journey.Convoy.cars.Length!=3||journey.profile.useDemoTiming||Mathf.Abs(journey.Convoy.speed-8)>.001f)
                    throw new InvalidDataException("正常三节列车配置意外改变。");
                File.WriteAllText(WinterFarmGeothermal.Output+"/runtime.txt",$"PASS: world bootstrap ready; place source {farm.Geothermal.SourceId}; source hash {farm.Geothermal.SourceHash}; well world {world}; strength {farm.Geothermal.Strength}.\n"+
                    $"Exactly one place has this authored resource. Live position query returns it; live well matches. Steam particles={particles}.\n"+
                    $"Three cars at normal speed 8 advanced from {firstArc:F3} to {journey.Convoy.Progress:F3}; no seek, speed, route or clock changes.\n"+
                    $"Regional archive GEO at farm center remains {boot.mapSystem.Data.Cells[farm.CenterCell].Geo}; local resource is explicitly separate. No crop/climate/hydrology simulation asserted.\n");
                EditorApplication.ExitPlaymode();
            }
            catch(Exception error)
            {
                File.WriteAllText(WinterFarmGeothermal.Output+"/runtime-failure.txt",error.ToString());Debug.LogException(error);EditorApplication.ExitPlaymode();
            }
        }
    }
}
