using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    [InitializeOnLoad] public static class DiscoveryOverlayPlay
    {
        const string Key="Snowrail.DiscoveryOverlayPlay",Output="../../美术/地区远征-未知地区遮挡/运行检查";
        static int stage,frame;static RegionAtlasView view;static RegionAtlasWorld world;
        static readonly Vector3 Point=new Vector3(350,8,285);
        static DiscoveryOverlayPlay(){EditorApplication.update+=Tick;}
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供隔离检查。");
            CurrentSandbox.Open();var w=Object.FindObjectOfType<RegionAtlasWorld>();w.persist=false;
            w.saveNamespace="-discovery-check-"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Output);SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||Time.frameCount<8)return;
            try{
                if(stage==0){
                    view=Object.FindObjectOfType<RegionAtlasView>();world=view.journey.world;
                    if(world.Memory==null)return;
                    if(world.persist||world.Memory.visited[5])throw new InvalidDataException("需要隔离且未探索的r1-1。");
                    if(!view.journey.Paused)view.journey.TogglePause();
                    Shot("01-未知");string before=JsonUtility.ToJson(world.Memory);
                    if(!AtlasWaysideReading.TryRead(world,Point,4,out var read,out var error)||read.area.Cells.Count!=61)throw new InvalidDataException(error??"读取格数错误");
                    if(before!=JsonUtility.ToJson(world.Memory))throw new InvalidDataException("查询改变探索状态。");
                    Shot("02-查询后仍未知");Window("05-车窗启用时");
                    view.enabled=false;Shot("03-临时关闭视图遮挡");Window("06-车窗关闭时");
                    view.enabled=true;frame=Time.frameCount;stage=1;return;
                }
                if(stage==1&&Time.frameCount>frame+3){
                    Shot("04-重新启用仍未知");world.Observe(Point);Shot("07-发现后");
                    if(!world.Memory.visited[5]||world.Memory.knownNetworkEdges.Count!=0||world.Memory.readNetworkReports.Count!=0)
                        throw new InvalidDataException("发现地区与路况知识未隔离。");
                    File.WriteAllText(Output+"/result.txt",world.Plan.worldId+"\nDefault LateUpdate initializes overlay. Query 61 cells leaves memory unchanged. View disable/re-enable exercised. Observe reveals r1-1 without road knowledge. Main/window captures saved; no user save.\n");
                    Debug.Log("DISCOVERY_OVERLAY_PLAY_PASS");SessionState.SetBool(Key,false);EditorApplication.Exit(0);
                }
            }catch(Exception e){Debug.LogException(e);SessionState.SetBool(Key,false);EditorApplication.Exit(1);}
        }
        static void Shot(string name){RegionSceneCapture.Frame(view.mapCamera,Point,9);Capture(view.mapCamera,name);}
        static void Window(string name){Capture(view.windowCamera,name);}
        static void Capture(Camera camera,string name){RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+name+".png");}
    }
}
