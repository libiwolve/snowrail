using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class RegionAtlasScene
    {
        public const string Art="Assets/Art/RegionAtlasV02",Local="Assets/LocalRegionAtlasV02";
        public const string Output="../../美术/地区远征-人为痕迹第二批-2026-11-14";
        public const string ProfilePath=Art+"/Atlas.asset";
        [MenuItem("Snowrail/沙盘/历史版本/打开原地区沙盘")]
        public static void Open()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(Local+"/latest.txt"))EditorSceneManager.OpenScene(File.ReadAllText(Local+"/latest.txt"));else Build();
        }
        public static void SelectProfile(){Selection.activeObject=CreateProfile();}
        public static void Build()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var p=CreateProfile();using(var lease=new PcgGenerationAssetLease(p))BuildRetained(p,Local,Output,Capture);
        }
        internal static void BuildRetained(RegionAtlasProfile p,string local,string output,Action captured)
        {
            p.Validate();var plan=RegionAtlasPlanner.Build(p);
            RegionAtlasLegacyReview.RequireCaptureTarget(plan);
            RegionAtlasLegacyIdentity.Assign(plan,p);
            BuildSavedPlan(p,plan,local,output,captured);
        }

        // Shared-source callers already validated the plan identity; never regenerate it here.
        internal static void BuildSavedPlan(RegionAtlasProfile p,RegionAtlasPlan plan,string local,string output,Action captured,string cacheKey=null,bool buildInitialRegions=true)
            =>RegionAtlasSceneBuilder.Build(p,plan,local,output,captured,cacheKey,buildInitialRegions);

        public static void Capture()=>RegionAtlasLegacyReview.Capture();
        public static RegionAtlasProfile CreateProfile()=>RegionAtlasProfileAssets.CreateProfile();
    }
}
