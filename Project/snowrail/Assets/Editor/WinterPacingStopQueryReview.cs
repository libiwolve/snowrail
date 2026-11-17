using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    internal static class WinterPacingStopQueryReview
    {
        const string Key="Snowrail.StopQueryReview";
        static WinterPacingStopQueryReview(){EditorApplication.playModeStateChanged+=Changed;}
        [MenuItem("Snowrail/旅行节奏/短查两镇停靠地点归属")]
        static void Run()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态查询。");
            string folder=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/stop-query-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(folder);SessionState.SetString(Key,folder);EditorApplication.EnterPlaymode();
        }
        static void Changed(PlayModeStateChange state)
        {
            string folder=SessionState.GetString(Key,"");
            if(state!=PlayModeStateChange.EnteredPlayMode||string.IsNullOrEmpty(folder))return;
            var report=new StringBuilder();
            try
            {
                var boot=UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();
                if(!boot||!boot.IsReady||boot.Locations==null)throw new InvalidOperationException("世界未就绪："+boot?.Failure);
                var map=boot.mapSystem;var rail=boot.world.LoadFinalRail(map.Data);
                Vector3 OnRail(string path,float arc)
                {
                    var points=PcgBranchPresentation.Points(rail.Find(path));float s=0;
                    for(int i=1;i<points.Length;i++){float length=Vector3.Distance(points[i-1],points[i]);if(s+length>=arc)return Vector3.Lerp(points[i-1],points[i],(arc-s)/length);s+=length;}
                    throw new InvalidOperationException("弧长超出线路。");
                }
                void Check(Vector3 position,string expected,string label)
                {
                    var info=boot.Locations.AtWorldPosition(position);
                    if(info.CellId<0||info.Place?.PlaceId!=expected||map.GetRegion(map.HexOf(info.CellId))!=RegionType.Settlement)
                        throw new InvalidOperationException(label+" 归属不符："+info.Place?.PlaceId+" cell="+info.CellId);
                    report.AppendLine(label+": "+info.Place.PlaceId+" cell="+info.CellId+" rejection="+info.Rejection);
                }
                foreach(var stop in boot.settlementStops)
                {
                    Check(OnRail(stop.pathId,stop.stopArc),stop.placeId,stop.name+" stop");
                    foreach(int i in new[]{0,stop.accessPath.Length/2,stop.accessPath.Length-1})
                        Check(map.Root.TransformPoint(stop.accessPath[i]),stop.placeId,stop.name+" road "+i);
                    foreach(var obstacle in stop.accessObstacles)
                    {
                        var at=obstacle.center;
                        if(!map.TryGetLocalSurfaceHeight(at.x,at.z,out at.y))throw new InvalidOperationException("设施缺少地表。");
                        var info=boot.Locations.AtWorldPosition(map.Root.TransformPoint(at));
                        if((info.Rejection&PcgLocationRejection.Occupied)==0)throw new InvalidOperationException("停靠设施没有被下车查询避开。");
                    }
                    var entry=boot.Locations.AtWorldPosition(map.Root.TransformPoint(stop.accessPath[0]));
                    if((entry.Rejection&PcgLocationRejection.Occupied)!=0)throw new InvalidOperationException("停靠设施堵住入镇路接口。");
                    report.AppendLine(stop.name+" obstacles retained: "+stop.accessObstacles.Length+"; access opening clear.");
                }
                var a=boot.settlementStops[0];var b=boot.settlementStops[1];int wild=0;
                foreach(float t in new[]{.25f,.5f,.75f})
                {
                    var info=boot.Locations.AtWorldPosition(OnRail(a.pathId,Mathf.Lerp(a.stopArc,b.stopArc,t)));
                    var region=map.GetRegion(map.HexOf(info.CellId));
                    if(info.Place!=null||region==RegionType.Settlement)throw new InvalidOperationException("站间荒野被归入聚落。");
                    report.AppendLine("between "+t+": "+region+" cell="+info.CellId);wild++;
                }
                foreach(var station in boot.Stations.Stations)
                {
                    var p=OnRail(station.PathId,station.StopS);
                    if(!map.TryWorldToHex(p.x,p.y,p.z,out var hex)||map.GetRegion(hex)!=RegionType.Settlement)
                        throw new InvalidOperationException("原站点区域丢失："+station.StationId);
                    report.AppendLine("original station retained: "+station.StationId);
                }
                File.WriteAllText(folder+"/passed.txt",report.ToString());Debug.Log("停靠地点短查通过："+folder);
            }
            catch(Exception e){File.WriteAllText(folder+"/failure.txt",report+"\n"+e);Debug.LogException(e);}
            finally{SessionState.EraseString(Key);EditorApplication.delayCall+=()=>EditorApplication.ExitPlaymode();}
        }
    }
}
