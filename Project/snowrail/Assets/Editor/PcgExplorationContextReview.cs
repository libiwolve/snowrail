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
    internal static class PcgExplorationContextReview
    {
        const string Key="Snowrail.ExplorationContextReview";
        static PcgExplorationContextReview(){EditorApplication.playModeStateChanged+=Changed;}
        [MenuItem("Snowrail/地图交接/导出探险上下文并检查")]
        static void Run()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态读取。");
            string folder=Path.GetFullPath("../../Docs/Examples/ExplorationContextV1");
            Directory.CreateDirectory(folder);SessionState.SetString(Key,folder);EditorApplication.EnterPlaymode();
        }
        static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        static void Changed(PlayModeStateChange state)
        {
            string folder=SessionState.GetString(Key,"");if(state!=PlayModeStateChange.EnteredPlayMode||string.IsNullOrEmpty(folder))return;
            var report=new StringBuilder();
            try {
                var boot=UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();
                Require(boot&&boot.IsReady&&boot.LocalArea!=null,"主世界尚未就绪。");
                var map=boot.mapSystem;int explored=map.ExploredCount,revision=map.ExplorationRevision;
                Vector3 AtCell(int id){Require(map.TryGetLocalPosition(map.HexOf(id),out var p),"无地表格："+id);return map.Root.TransformPoint(p);}
                void Reject(Action action){bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}Require(rejected,"错误输入未被拒绝。");}
                PcgExplorationContext Check(string name,Vector3 point,int radius) {
                    var c=boot.LocalArea.CaptureExploration(point,radius,new Vector2(0,-1.6f),Vector2.up,1,"expedition-v1",42);
                    var copy=PcgExplorationContext.FromJson(c.ToJson());Require(copy.ToJson()==c.ToJson(),"JSON往返不同。");
                    Require(boot.LocalArea.CaptureExploration(point,radius,new Vector2(0,-1.6f),Vector2.up,1,"expedition-v1",42).ToJson()==c.ToJson(),"重复捕获不同。");
                    foreach(float angle in new[]{0f,37f,90f,180f}) {
                        float a=angle*Mathf.Deg2Rad;
                        var rotated=PcgExplorationContext.Create(c.Area,new Vector2(3,-5),new Vector2(Mathf.Sin(a),Mathf.Cos(a)),.7f,"expedition-v1",43);
                        foreach(var cell in c.Area.Cells) {
                            var p=rotated.MapLocalToPaper(cell.MapLocalCenter);var local=rotated.PaperToMapLocalXZ(p);
                            Require(Vector2.Distance(local,new Vector2(cell.MapLocalCenter.x,cell.MapLocalCenter.z))<.001f,"坐标往返错误。");
                            Require(rotated.TrySample(p,out var sample)&&sample.CellId==cell.CellId,"二维采样改变格子身份。");
                            Require(sample.HasWater==cell.HasWater&&sample.PlaceId==cell.PlaceId,"水陆或聚落改变。");
                        }
                        Require(rotated.GeographySeed==c.GeographySeed&&rotated.DeriveContentSeed("layout",false)==c.DeriveContentSeed("layout",false),"访问/朝向改变稳定地理或布局。");
                        Require(rotated.DeriveContentSeed("encounters",true)!=c.DeriveContentSeed("encounters",true),"访问种子未区分遭遇。");
                    }
                    Require(!copy.TrySample(new Vector2(100000,100000),out _),"范围外补造了地图。");
                    Reject(()=>PcgExplorationContext.FromJson(c.ToJson().Replace("\"schemaVersion\":1,","\"schemaVersion\":99,")));
                    Reject(()=>PcgExplorationContext.FromJson("{}"));
                    Reject(()=>PcgExplorationContext.Create(c.Area,Vector2.zero,Vector2.zero,1,"v",1));
                    Reject(()=>PcgExplorationContext.Create(c.Area,Vector2.zero,Vector2.up,0,"v",1));
                    File.WriteAllText(folder+"/"+name+".json",c.ToJson(true));
                    report.AppendLine(name+": cells="+c.Area.Cells.Count+"; missing="+c.Area.MissingCellCount+"; places="+c.Area.Places.Count+"; entry="+c.Area.Rejection);
                    return c;
                }
                var timber=boot.settlementStops.First(s=>s.placeId=="p1-town-432320");
                Check("timber-approach",map.Root.TransformPoint(timber.accessPath[0]),8);
                var lake=map.Data.Cells.First(c=>c.HasWater&&c.Neighbours.Length==6&&c.Neighbours.Any(id=>!map.Data.Cells[id].HasWater));
                var water=Check("water-edge",AtCell(lake.Index),4);
                Require(!water.MapEntrySuitable&&water.Area.Cells.Any(c=>c.HasWater)&&water.Area.Cells.Any(c=>!c.HasWater),"水岸事实或拒绝状态丢失。");
                var edge=Check("map-edge",AtCell(0),4);Require(edge.Area.MissingCellCount>0,"地图边界缺失计数丢失。");
                Check("peach-basin",AtCell(433343),12);
                Require(map.ExploredCount==explored&&map.ExplorationRevision==revision,"读取改变探索状态。");
                report.AppendLine("PASS: actual main-world captures, typed JSON roundtrip, per-cell water/place identity, four rotations, uniform projection, deterministic geography/layout and visit seeds, missing-area and rejection handling. No scene/world/train/Core changes or exploration generator invoked.");
                File.WriteAllText(folder+"/passed.txt",report.ToString());Debug.Log(report.ToString());
            } catch(Exception e){File.WriteAllText(folder+"/failure.txt",report+"\n"+e);Debug.LogException(e);}
            finally{SessionState.EraseString(Key);EditorApplication.delayCall+=()=>EditorApplication.ExitPlaymode();}
        }
    }
}
