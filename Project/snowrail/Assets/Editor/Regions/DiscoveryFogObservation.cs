using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class DiscoveryFogObservation
    {
        static string Output="../../美术/地区远征-未知地区遮挡";
        public static void Run(){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("仅核对已有沙盘。");
            CurrentSandbox.Open();
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var view=Object.FindObjectOfType<RegionAtlasView>();var camera=view.mapCamera;
            if(world.profile.discoveryOverlay)Output+="/接入后";Directory.CreateDirectory(Output);view.PrepareDiscoveryOverlay();
            var point=new Vector3(350,8,285);int mask=camera.cullingMask;
            var clouds=world.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.gameObject.layer==31).ToArray();
            string memory=JsonUtility.ToJson(world.Memory);var states=clouds.Select(r=>r.gameObject.activeSelf).ToArray();
            if(!AtlasWaysideReading.TryRead(world,point,4,out var reading,out var error))throw new InvalidDataException(error);
            if(memory!=JsonUtility.ToJson(world.Memory)||!states.SequenceEqual(clouds.Select(r=>r.gameObject.activeSelf)))throw new InvalidDataException("附近读取改变了发现或遮挡。");
            var notes=new List<string>{world.Plan.worldId,"mapMask="+mask+" windowMask="+view.windowCamera.cullingMask+" discoveryFog="+world.profile.discoveryFog,
                "clouds="+clouds.Length+" active="+clouds.Count(r=>r.gameObject.activeSelf)+" queriedCells="+reading.area.Cells.Count+" read leaves memory and cloud state unchanged"};
            foreach(float size in new[]{9f,23f,80f}){
                RegionSceneCapture.Frame(camera,point,size);camera.cullingMask=mask;Shot("原相机-"+size);
                camera.cullingMask=mask|(1<<31);Shot("包含遮挡层-"+size);
                notes.Add("size="+size+" camera="+camera.transform.position+" activeFogInFrustum="+clouds.Count(r=>r.gameObject.activeInHierarchy&&GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera),r.bounds)));
            }
            world.Observe(point);
            if(!world.Memory.visited[5])throw new InvalidDataException("进入地区没有记录发现。");
            var target=clouds.SingleOrDefault(r=>r.name=="未探明地区 r1-1");
            if(target&&target.gameObject.activeSelf)throw new InvalidDataException("已发现地区遮挡未移除。");
            foreach(float size in new[]{9f,23f,80f}){RegionSceneCapture.Frame(camera,point,size);Shot("发现后-"+size);}
            if(world.Memory.knownNetworkEdges.Count!=0||world.Memory.readNetworkReports.Count!=0)throw new InvalidDataException("发现地区授予了路况知识。");
            notes.Add("Observe revealed r1-1; no route knowledge granted. No scene/assets/user save written.");
            File.WriteAllLines(Output+"/result.txt",notes);Debug.Log("DISCOVERY_FOG_OBSERVATION_PASS");
            void Shot(string name){RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+name+".png");}
        }
    }
}
