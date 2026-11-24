using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Frozen source location for the historical, staged authoring tools.
    public static class WatershedBaseline
    {
        public const string ProfilePath=RegionAtlasScene.Art+"/WatershedStudy/AtlasCandidate.asset";
        public const string Local=RegionAtlasScene.Local+"/WatershedStudy";
    }

    // Daily entry, configuration and regeneration share one explicit source recipe.
    public static class CurrentSandbox
    {
        public const string ProfilePath=NetworkExpeditionSource.ProfilePath;
        public const string Local=NetworkExpeditionSource.Local;
        const string Output="../../美术/地区远征-统一网络";
        [MenuItem("Snowrail/沙盘/打开当前沙盘")]
        public static void OpenFormal(){
            if(!MayChangeScene())return;
            if(!File.Exists(PcgLocalSandbox.TemplatePath))throw new FileNotFoundException("缺少正式 SandboxMap 入口，请同步完整源码场景。",PcgLocalSandbox.TemplatePath);
            EditorSceneManager.OpenScene(PcgLocalSandbox.TemplatePath);
            if(!Object.FindObjectOfType<SandboxSceneEntry>())throw new InvalidDataException("正式 SandboxMap 缺少入口组件，请恢复场景；不会用旧生成器覆盖当前场景。");
            // Play invokes shared-world preparation if local content is missing.
        }
        // Saved authoring content; callers intentionally work on the local geography source.
        public static void Open(){
            if(!MayChangeScene())return;
            var profile=Profile();
            if(!File.Exists(Local+"/latest.txt")){Generate(profile);return;}
            var scene=File.ReadAllText(Local+"/latest.txt").Trim();
            if(!File.Exists(scene))throw new FileNotFoundException("已保存沙盘缺失，请检查本地文件或主动重新生成。",scene);
            EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            if(!world||world.profile!=profile)throw new InvalidDataException("当前沙盘与日常配方不一致，保留场景，请检查配置。");
            SandboxPlayTools.Attach(Object.FindObjectOfType<RegionAtlasJourney>());
        }
        [MenuItem("Snowrail/沙盘/配置")]
        public static void Configure(){
            var recipe=SandboxSharedWorldSource.Config;
            if(!recipe)throw new FileNotFoundException("缺少两站演示配方，请同步完整源码资产。",SandboxDemoRouteProfile.AssetPath);
            Selection.activeObject=recipe;EditorGUIUtility.PingObject(recipe);
        }
        [MenuItem("Snowrail/沙盘/两站演示/地区外观配置")]
        public static void ConfigureWorld(){Selection.activeObject=Profile();}
        [MenuItem("Snowrail/沙盘/外观配置/云与云影")]
        public static void ConfigureClouds(){
            var source=Resources.Load<SandboxCloudProfile>(SandboxCloudProfile.ResourcePath);
            if(!source)throw new FileNotFoundException("缺少 Resources/Sandbox/Clouds 云配置。");
            Selection.activeObject=source;EditorGUIUtility.PingObject(source);
        }
        [MenuItem("Snowrail/沙盘/外观配置/风雪与视距")]
        public static void ConfigureAtmosphere(){
            var source=Resources.Load<SandboxAtmosphereProfile>(SandboxAtmosphereProfile.ResourcePath);
            if(!source)throw new FileNotFoundException("缺少 Resources/Sandbox/Atmosphere 风雪配置。");
            Selection.activeObject=source;EditorGUIUtility.PingObject(source);
        }
        [MenuItem("Snowrail/沙盘/历史版本/打开旧分段铁路沙盘")]
        public static void OpenPrevious(){
            if(!MayChangeScene())return;
            string pointer=WatershedBaseline.Local+"/latest.txt";
            if(!File.Exists(pointer))throw new FileNotFoundException("本机没有保留旧分段沙盘，请使用打开当前沙盘。",pointer);
            string scene=File.ReadAllText(pointer).Trim();
            if(!File.Exists(scene))throw new FileNotFoundException("旧分段沙盘文件缺失，请检查本地文件。",scene);
            EditorSceneManager.OpenScene(scene);
        }
        [MenuItem("Snowrail/沙盘/重新生成")]
        public static void RebuildCurrent()=>SandboxDefaultContentSetup.Rebuild();
        [MenuItem("Snowrail/沙盘/历史版本/重新生成统一网络源世界")]
        public static void Build(){if(MayChangeScene())Generate(Profile(),SandboxSceneInstaller.Install);}
        public static void GenerateForEntry(Action finished)=>Generate(Profile(),finished);
        static bool MayChangeScene(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            return Application.isBatchMode||EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }
        static RegionAtlasProfile Profile(){
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(ProfilePath);
            if(!profile||!profile.enableRailNetwork||!profile.nature||profile.nature.terrainMode!=AtlasTerrainMode.WatershedRanges)
                throw new InvalidOperationException("缺少当前统一网络沙盘配方，请同步完整源码资产。");
            profile.Validate();return profile;
        }
        static void Generate(RegionAtlasProfile profile,Action finished=null){
            using(var lease=new PcgGenerationAssetLease(profile))RegionAtlasScene.BuildRetained(profile,Local,Output,()=>{
                var world=Object.FindObjectOfType<RegionAtlasWorld>();
                Debug.Log("CURRENT_SANDBOX_SAVED "+world.document.name+" scene="+EditorSceneManager.GetActiveScene().path);finished?.Invoke();
            });
        }
        public static void CheckEntry(){
            // Check only the already saved daily entry; never generate during this check.
            if(!File.Exists(Local+"/latest.txt"))throw new FileNotFoundException("尚无当前沙盘，无法检查入口。");
            Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            if(!plan.UsesRailNetwork||plan.seed!=world.profile.seed||plan.version!=RegionAtlasProfile.Version)
                throw new InvalidDataException("当前入口的保存事实与网络配方不一致。");
            ConfigureWorld();if(Selection.activeObject!=world.profile)throw new InvalidDataException("配置入口错配。");
            var journey=Object.FindObjectOfType<RegionAtlasJourney>();
            var view=Object.FindObjectOfType<RegionAtlasView>();
            if(!journey||journey.world!=world||!view||view.journey!=journey)
                throw new InvalidDataException("当前场景的列车或主视图未连接到同一世界。");
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
                if(data.worldId!=plan.worldId||!entry.visual)throw new InvalidDataException("保存地区不属于当前世界或缺少表现。");
            }
            string scene=EditorSceneManager.GetActiveScene().path;
            File.WriteAllText(Local+"/daily-entry.txt",plan.worldId+"\n"+scene+"\n"+ProfilePath+"\nSaved entry/configuration/bindings only; no regeneration or journey replay.");
            Debug.Log("CURRENT_SANDBOX_ENTRY_PASS "+plan.worldId+" scene="+scene);
        }
    }
}
