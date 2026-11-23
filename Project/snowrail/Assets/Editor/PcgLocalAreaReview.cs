using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    internal static class PcgLocalAreaReview
    {
        const string Key="Snowrail.LocalAreaReview";
        static PcgLocalAreaReview(){EditorApplication.playModeStateChanged+=Changed;}
        [MenuItem("Snowrail/地图交接/读取主沙盘局部快照样例")]
        static void Run()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态读取。");
            string folder=Path.GetFullPath("../../美术/主项目集成-2026-11-13/local-area/"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(folder);SessionState.SetString(Key,folder);EditorApplication.EnterPlaymode();
        }
        static void Require(bool value,string error){if(!value)throw new InvalidOperationException(error);}
        static void Changed(PlayModeStateChange state)
        {
            string folder=SessionState.GetString(Key,"");
            if(state!=PlayModeStateChange.EnteredPlayMode||string.IsNullOrEmpty(folder))return;
            var report=new StringBuilder();
            try
            {
                var boot=UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();
                Require(boot&&boot.IsReady&&boot.LocalArea!=null,"世界未就绪："+boot?.Failure);
                var map=boot.mapSystem;var query=boot.LocalArea;int explored=map.ExploredCount,revision=map.ExplorationRevision;
                Vector3 AtCell(int id)
                {
                    Require(map.TryGetLocalPosition(map.HexOf(id),out var p),"格子缺少同源地表："+id);
                    return map.Root.TransformPoint(p);
                }
                PcgLocalAreaSnapshot Sample(string label,Vector3 at,int radius)
                {
                    var snapshot=query.Capture(at,radius);var repeated=query.Capture(at,radius);
                    Require(snapshot.ToJson()==repeated.ToJson(),label+" 重复读取不一致");
                    var restored=JsonUtility.FromJson<PcgLocalAreaSnapshot>(snapshot.ToJson());
                    Require(restored.ToJson()==snapshot.ToJson(),label+" JSON往返不一致");
                    Require(snapshot.Cells.Count+snapshot.MissingCellCount==1+3*radius*(radius+1),"范围计数不符");
                    var center=map.HexOf(snapshot.CenterCell);
                    foreach(var cell in snapshot.Cells)
                    {
                        var source=map.Data.Cells[cell.CellId];var hex=map.HexOf(cell.CellId);
                        Require(cell.Q==hex.Q&&cell.R==hex.R,"轴向坐标不符");
                        int dq=hex.Q-center.Q,dr=hex.R-center.R;
                        Require(Math.Max(Math.Abs(dq),Math.Max(Math.Abs(dr),Math.Abs(dq+dr)))<=radius,"格子超出六边范围");
                        Require(cell.Neighbours.SequenceEqual(source.Neighbours)&&cell.HasWater==source.HasWater,"地形或邻接不符");
                        Require(cell.Terrain==map.GetTerrain(hex).ToString()&&cell.Region==map.GetRegion(hex).ToString(),"区域不符");
                        if(cell.SurfaceKnown)
                        {
                            Require(map.TryGetLocalPosition(hex,out var actual)&&Vector3.Distance(actual,cell.MapLocalCenter)<.0001f,"地表不符");
                            var worldPoint=snapshot.MapOriginWorld+snapshot.MapRightWorld*cell.MapLocalCenter.x+
                                Vector3.up*cell.MapLocalCenter.y+snapshot.MapForwardWorld*cell.MapLocalCenter.z;
                            Require(Vector3.Distance(worldPoint,map.Root.TransformPoint(cell.MapLocalCenter))<.001f,"方位/坐标框架不符");
                        }
                        foreach(var resource in cell.Resources)
                        {
                            int index=map.Data.ResourceIndexOf(resource.Id);
                            Require(index>=0&&(source.Resources&PcgResource.MaskOf(index))!=0,"资源来源不符");
                            Require(!resource.InitialAbundanceKnown||resource.InitialAbundance==PcgResource.AmountOf(source,index),"资源丰度不符");
                        }
                    }
                    File.WriteAllText(folder+"/"+label+".json",snapshot.ToJson(true));
                    report.AppendLine(label+": cells="+snapshot.Cells.Count+", missing="+snapshot.MissingCellCount+", places="+snapshot.Places.Count+", rejection="+snapshot.Rejection);
                    return snapshot;
                }
                var stop=boot.settlementStops.First(s=>s.placeId=="p1-town-432320");
                var approach=map.Root.TransformPoint(stop.accessPath[0]);var town=Sample("timber-approach",approach,6);
                Require(town.Places.Any(p=>p.PlaceId==stop.placeId&&p.AssociatedCellsInArea.Contains(town.CenterCell)),"镇外道路丢失聚落关联");
                Require(query.Capture(approach+Vector3.up*.1f,6).GeographySeed==town.GeographySeed,"同格位置改变地理种子");
                var supply=boot.settlementStops.First(s=>s.placeId=="p1-town-317256");
                Sample("supply-town",AtCell(supply.settlementCell),12);
                var lake=map.Data.Cells.First(c=>c.HasWater&&c.Neighbours.Length==6&&c.Neighbours.Any(i=>!map.Data.Cells[i].HasWater));
                var shore=Sample("water-edge",AtCell(lake.Index),4);
                Require(shore.Cells.Any(c=>c.HasWater)&&shore.Cells.Any(c=>!c.HasWater),"水岸未保留水陆关系");
                Require((boot.Locations.AtWorldPosition(AtCell(lake.Index)).Rejection&PcgLocationRejection.Water)!=0,"水面可用性判定丢失");
                var edge=Sample("map-edge",AtCell(0),4);Require(edge.MissingCellCount>0,"边界补造了地图外格子");
                Sample("single-cell",AtCell(supply.settlementCell),0);
                void Reject(Action action)
                {bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}Require(rejected,"无效快照请求未拒绝");}
                Reject(()=>query.Capture(approach,-1));Reject(()=>query.Capture(approach,PcgLocalAreaQuery.MaximumRadiusCells+1));
                Reject(()=>query.Capture(new Vector3(float.NaN,0,0),4));
                Require(map.ExploredCount==explored&&map.ExplorationRevision==revision,"读取改变了探索状态");
                report.AppendLine("PASS: deterministic/read-only; JSON round-trip; exact cell, water, resource and frame checks; invalid requests rejected. No exploration generator invoked.");
                File.WriteAllText(folder+"/passed.txt",report.ToString());Debug.Log("主沙盘局部快照读取通过："+folder);
            }
            catch(Exception e){File.WriteAllText(folder+"/failure.txt",report+"\n"+e);Debug.LogException(e);}
            finally{SessionState.EraseString(Key);EditorApplication.delayCall+=()=>EditorApplication.ExitPlaymode();}
        }
    }
}
