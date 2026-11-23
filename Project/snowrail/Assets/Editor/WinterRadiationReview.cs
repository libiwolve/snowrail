using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    internal static class WinterRadiationReview
    {
        const string Key="Snowrail.LocalRadiationReview";
        static WinterRadiationReview(){EditorApplication.playModeStateChanged+=Changed;}
        [MenuItem("Snowrail/聚落与沿线/读取局部污染交接样例")]
        static void Run()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘读取样例。");
            string folder=WinterLocalRadiation.Output+"/query-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(folder);
            SessionState.SetString(Key,folder);EditorApplication.EnterPlaymode();
        }
        static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        static void Changed(PlayModeStateChange state)
        {
            string folder=SessionState.GetString(Key,"");if(state!=PlayModeStateChange.EnteredPlayMode||string.IsNullOrEmpty(folder))return;
            try
            {
                var boot=UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();Require(boot&&boot.IsReady&&boot.LocalArea!=null,"主世界未就绪："+boot?.Failure);
                var p=boot.localRadiation;Require(p&&p.enabled,"局部核污染未接线。");var map=boot.mapSystem;
                int explored=map.ExploredCount,revision=map.ExplorationRevision;var notes=new StringBuilder();
                void Sample(string label,int id,PcgRadiationBand band)
                {
                    Require(map.TryGetLocalPosition(map.HexOf(id),out var local),"缺少地表："+id);var at=map.Root.TransformPoint(local);
                    var sample=boot.LocalArea.Capture(at,3);var center=sample.Cells.Single(c=>c.CellId==sample.CenterCell);
                    Require(sample.SchemaVersion==2&&sample.RadiationScope=="authored-local-zone-only"&&sample.RadiationRevision==p.ContentFingerprint,"快照来源/版本不符。");
                    Require(center.RadiationBand==band.ToString()&&center.RadiationSourceId==p.sourceId,"局部污染等级不符："+label);
                    Require(sample.Unsupported.Contains("radiationTransport")&&sample.Unsupported.Contains("waterContamination")&&sample.Unsupported.Contains("settlementSupplyAvailability"),"未实现的传播或供给被误报为已支持。");
                    string json=sample.ToJson();Require(json==boot.LocalArea.Capture(at,3).ToJson(),"重复读取不一致。");
                    Require(JsonUtility.FromJson<PcgLocalAreaSnapshot>(json).ToJson()==json,"JSON往返不一致。");
                    foreach(var c in sample.Cells)
                    {
                        var original=map.Data.Cells[c.CellId];Require(c.HasWater==original.HasWater,"查询改写水域。");
                        foreach(var resource in c.Resources)
                        {int index=map.Data.ResourceIndexOf(resource.Id);Require(index>=0&&(original.Resources&PcgResource.MaskOf(index))!=0,"资源来源不符。");}
                    }
                    File.WriteAllText(folder+"/"+label+".json",sample.ToJson(true));notes.AppendLine(label+": "+band+", cell="+id+", cells="+sample.Cells.Count);
                }
                Sample("crater",p.source.centerCell,PcgRadiationBand.Restricted);
                Sample("abandoned-dwelling",806451,PcgRadiationBand.Restricted);
                Sample("food-basin",433343,PcgRadiationBand.OutsideLocalZone);
                var caution=map.Data.Cells.First(c=>p.AtMapLocal(new Vector3(c.X,0,c.Z))==PcgRadiationBand.Caution);
                Sample("caution-fringe",caution.Index,PcgRadiationBand.Caution);
                Require(map.ExploredCount==explored&&map.ExplorationRevision==revision,"读取改变了探索状态。");
                var disabled=UnityEngine.Object.Instantiate(p);
                try{disabled.enabled=false;Require(disabled.AtMapLocal(p.Center)==PcgRadiationBand.Unknown,"关闭来源被误当成安全。");}
                finally{UnityEngine.Object.Destroy(disabled);}
                notes.AppendLine("PASS: current saved scene boot, v2 local snapshots, source binding, all bands, unavailable propagation, deterministic JSON and unchanged exploration. No journey/performance run.");
                File.WriteAllText(folder+"/passed.txt",notes.ToString());Debug.Log("局部污染交接样例已读取："+folder);
            }
            catch(Exception error){File.WriteAllText(folder+"/failed.txt",error.ToString());Debug.LogException(error);}
            finally{SessionState.EraseString(Key);EditorApplication.ExitPlaymode();}
        }
    }
}
