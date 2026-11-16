using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class ForestSilhouetteStudy
    {
        public const string Output="../../美术/地区远征-现有林带轮廓";
        public static void Capture(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供局部取景。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var p=world.profile;
            var data=world.initialRegions.Select(e=>JsonUtility.FromJson<AtlasRegionData>(e.document.text)).ToArray();
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
            var notes=new List<string>{plan.worldId,"Saved initial four regions only. Static editor cameras, not a train ride or new planting."};
            foreach(int biome in new[]{4,5,6}){
                var trees=data.SelectMany(d=>d.cells.Where(c=>c.tree&&c.biome==biome).Select(c=>plan.CellPosition(d.index,c.column,c.row,c.height))).ToArray();
                if(trees.Length==0){notes.Add("biome="+biome+" absent");continue;}
                var focus=trees.OrderByDescending(v=>trees.Count(q=>AtlasTracePlanner.Horizontal(v,q)<10)).ThenBy(v=>v.x).First()+Vector3.up*1.8f;
                string name=plan.nature.biomeNames[biome];notes.Add(name+" count="+trees.Length+" focus="+focus.ToString("F4"));
                foreach(float size in new[]{23f,9f}){
                    RegionSceneCapture.Frame(camera,focus,size);RegionSceneCapture.Capture(camera,Output+"/warmup.png");
                    RegionSceneCapture.Capture(camera,Output+"/"+name+"-半幅"+size+".png");
                }
                camera.orthographic=true;camera.orthographicSize=6;
                camera.transform.position=focus+new Vector3(0,5,-18);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,Output+"/"+name+"-低角度.png");
            }
            File.WriteAllLines(Output+"/result.txt",notes);Debug.Log("FOREST_SILHOUETTES_CAPTURED");
        }
    }
}
