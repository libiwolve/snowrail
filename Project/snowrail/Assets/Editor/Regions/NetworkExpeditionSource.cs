using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class NetworkExpeditionSource
    {
        public const string ProfilePath="Assets/Art/RegionAtlasV02/WatershedStudy/NetworkExpedition.asset";
        const string Local=CurrentSandbox.Local+"/UnifiedNetwork";
        const string Output="../../美术/地区远征-统一网络";
        static RegionAtlasProfile Profile(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(ProfilePath);
            if(!p||!p.enableRailNetwork)throw new InvalidOperationException("统一网络源配方缺失或未启用。");
            p.Validate();return p;
        }
        [MenuItem("Snowrail/沙盘/制作工具/打开统一网络沙盘")]
        public static void Open(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!File.Exists(Local+"/latest.txt")){Generate();return;}
            string scene=File.ReadAllText(Local+"/latest.txt").Trim();
            if(!File.Exists(scene))throw new FileNotFoundException("统一网络本地场景缺失，保留指针，请检查文件。",scene);
            EditorSceneManager.OpenScene(scene);
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            if(!world||world.profile!=Profile())throw new InvalidDataException("保存的统一网络与源配置不一致。");
        }
        public static void CaptureSaved(){
            Open();var camera=Camera.main;camera.cullingMask&=~(1<<31);camera.aspect=16f/9;
            var journey=UnityEngine.Object.FindObjectOfType<RegionAtlasJourney>();
            var world=journey.world;var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var view=camera.GetComponent<RegionAtlasView>();var field=new RegionAtlasField(plan,world.profile);
            var reference=AtlasNetworkPacing.Reference(plan);
            var choices=new System.Collections.Generic.List<AtlasNetworkChoice>();AtlasNetworkRoute route=null;
            for(int i=0;i<plan.railNetwork.edges.Length;i++){
                route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,world.profile.routeRules.stopBeforeGap);
                float nearest=RegionAtlasPlan.ClosestArc(route.points,reference.arrival);
                if(Vector3.Distance(AtlasRailGeometry.At(route.points,nearest),reference.arrival)<.01f)break;
                if(route.end!=AtlasNetworkEnd.Decision)throw new InvalidDataException("站间标尺无法通过实际导航到达。");
                var decision=route.decisions.Last();
                string next=decision.options.FirstOrDefault(e=>reference.edgeIds.Contains(e));
                if(next==null&&decision.options.Contains(reference.arrivalExitEdgeId))next=reference.arrivalExitEdgeId;
                if(next==null)next=decision.options.FirstOrDefault(e=>!plan.railNetwork.hazards.Any(h=>h.edgeId==e));
                if(next==null)throw new InvalidDataException("到站岔口无后续行驶余量。");
                choices=AtlasNetworkNavigation.Choose(choices,decision,next);
            }
            float arrivalArc=RegionAtlasPlan.ClosestArc(route.points,reference.arrival);
            float distance=arrivalArc-RegionAtlasPlan.Length(plan.railNetwork.entryLead);
            if(Vector3.Distance(AtlasRailGeometry.At(route.points,arrivalArc),reference.arrival)>.01f||Mathf.Abs(distance-reference.distance)>.02f)
                throw new InvalidDataException("站间标尺与实际行驶曲线不一致。");
            File.WriteAllText(Output+"/pacing.txt",plan.worldId+"\n"+reference.fromSiteId+" -> "+reference.toSiteId+
                "\nactualNavigationDistance="+distance+"\nnormalSpeed="+reference.distance/world.profile.typicalStopSeconds+
                "\nnormalCruiseSeconds="+world.profile.typicalStopSeconds+"\nclassroomCruiseSeconds="+world.profile.landscape.classroomSeconds+
                "\nGeometric cruising calibration only; pauses, region preparation, decisions and disembarkation excluded. Other station pairs may differ.");
            view.FrameSandbox(plan,field,journey.cars[0].position,view.nearSize,true);
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("开局取景保存失败。");
            RegionSceneCapture.Capture(camera,Output+"/departure.png");
            RegionSceneCapture.Frame(camera,new Vector3(world.profile.Width,4,world.profile.Depth),Mathf.Max(world.profile.Width/camera.aspect,world.profile.Depth*.87f)*1.08f);
            RegionSceneCapture.Capture(camera,Output+"/initial-four.png");
            Debug.Log("UNIFIED_NETWORK_CAPTURE_SAVED");
        }
        [MenuItem("Snowrail/沙盘/制作工具/生成统一网络沙盘")]
        public static void Generate(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var p=Profile();
            using(var lease=new PcgGenerationAssetLease(p))
                RegionAtlasScene.BuildRetained(p,Local,Output,()=>Debug.Log("UNIFIED_NETWORK_SCENE_SAVED"));
        }
        // Assemble from retained natural/settlement facts first, without generating visuals or changing daily entry.
        public static void AssembleSaved(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台装配。");
            string scene=File.ReadAllText(CurrentSandbox.Local+"/latest.txt").Trim();
            var input=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            string output=RailNetworkCandidate.Output()+"/unified";Directory.CreateDirectory(output);
            var p=Profile();RegionAtlasPlan plan;
            using(var lease=new PcgGenerationAssetLease(p))plan=AtlasNetworkAssembly.Build(input,p);
            File.WriteAllText(output+"/assembled.json",JsonUtility.ToJson(plan));
            File.WriteAllText(output+"/source.txt",scene+"\n"+ProfilePath+"\nASSEMBLY_SAVED");
            Debug.Log("UNIFIED_NETWORK_FACTS_SAVED "+output);
        }
    }
}
