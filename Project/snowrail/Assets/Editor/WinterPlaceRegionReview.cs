using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Core;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    internal static class WinterPlaceRegionReview
    {
        const string Key="Snowrail.PlaceRegionReview";
        static string Folder=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/place-regions");
        static WinterPlaceRegionReview(){EditorApplication.update+=Tick;}
        [MenuItem("Snowrail/开发诊断/核对实际街区与站台区域")]
        static void Start(){
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的主沙盘编辑状态运行。");
            Directory.CreateDirectory(Folder);SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||!EditorApplication.isPlayingOrWillChangePlaymode)return;
            EditorApplication.QueuePlayerLoopUpdate();
            try{
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>();if(!boot)return;
                if(!string.IsNullOrEmpty(boot.Failure))throw new Exception(boot.Failure);
                var j=Object.FindObjectOfType<PcgTrainJourney>();if(!boot.IsReady||!j||!j.Convoy)return;
                var map=boot.mapSystem;var data=map.Data;var notes=new List<string>();var adjacent=new HashSet<int>();
                var oldCount=map.ExploredCount;int oldRevision=map.ExplorationRevision;
                foreach(var place in data.Layout.Places){
                    var expected=place.Kind=="mine"?RegionType.Mine:place.Kind=="farm"?RegionType.Greenhouse:RegionType.Settlement;
                    int oldMissing=0;
                    foreach(int id in place.ReservedCells){
                        var cell=data.Cells[id];if(cell.Settlement<=0)oldMissing++;
                        if(map.GetRegion(map.HexOf(id))!=expected)throw new Exception("地点区域不符："+place.PlaceId+" / "+id);
                        foreach(var nb in cell.Neighbours)if(!data.Layout.IsReservedCell(nb))adjacent.Add(nb);
                    }
                    notes.Add($"{place.PlaceId}: {expected}; verified {place.ReservedCells.Count} reserved cells, {oldMissing} without legacy settlement level.");
                }
                int wild=0,water=0;
                foreach(int id in adjacent){
                    var cell=data.Cells[id];if(cell.Settlement>0)continue;
                    var target=cell.Temperature>=PcgGeothermalExtension.WarmCelsius?RegionType.Geothermal:RegionType.Wilderness;
                    if(map.GetRegion(map.HexOf(id))!=target)throw new Exception("占地外区域被覆盖："+id);
                    wild++;if(cell.HasWater||cell.IsLake)water++;
                }
                notes.Add($"Immediate unowned neighbours unchanged: {wild} (water/lake {water}).");
                foreach(var site in boot.Stations.Stations){
                    var ids=new HashSet<int>();
                    foreach(float s in new[]{site.PlatformStartS,site.StopS,site.PlatformEndS}
                        .Concat(Enumerable.Range(0,101).Select(k=>Mathf.Lerp(site.PlatformStartS,site.PlatformEndS,k*.01f)))){
                        var local=map.Root.InverseTransformPoint(j.Convoy.track.Spline.PositionAt(s));
                        if(!map.TryGetSurfaceCell(local.x,local.z,out int id))throw new Exception("站轨地面无映射");
                        ids.Add(id);
                    }
                    notes.Add($"{site.StationId}: platform track at start/stop/end + 101 points: "+string.Join(", ",ids.OrderBy(v=>v).Select(id=>id+"="+map.GetRegion(map.HexOf(id)))));
                    if(ids.Any(id=>map.GetRegion(map.HexOf(id))!=RegionType.Settlement))throw new Exception("站台轨道尚有区域断点："+site.StationId);
                }
                if(map.ExploredCount!=oldCount||map.ExplorationRevision!=oldRevision)throw new Exception("只读查询修改了探索。");
                File.WriteAllLines(Folder+"/regions-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",notes);
                SessionState.EraseBool(Key);EditorApplication.ExitPlaymode();
            }catch(Exception e){SessionState.EraseBool(Key);File.WriteAllText(Folder+"/failure.txt",e.ToString());Debug.LogException(e);EditorApplication.ExitPlaymode();}
        }
    }
}
