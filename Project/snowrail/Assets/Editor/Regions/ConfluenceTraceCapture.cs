using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class ConfluenceTraceCapture
    {
        public static bool OnlyConfluence{get;private set;}
        public static void Build(){OnlyConfluence=true;try{RegionAtlasScene.Build();}finally{OnlyConfluence=false;}}
        public static void CheckCurrent(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera cam){
            string folder="../../美术/地区远征-量水遗址/"+plan.worldId;Directory.CreateDirectory(folder);
            var hits=plan.traces.Where(t=>t.ruleId=="confluence-gauge").ToArray();
            var lines=new List<string>{plan.worldId,"actual confluence gauges="+hits.Length};
            world.persist=false;world.Initialize();
            var field=world.Field;var pos=cam.transform.position;var rot=cam.transform.rotation;float size=cam.orthographicSize;int mask=cam.cullingMask;cam.cullingMask&=~(1<<31);
            try{
                foreach(var t in hits){
                    var river=plan.nature.cells[t.waterSourceCell];
                    if(!river.river||river.lake||river.ice<2||t.tributarySourceCells.Length<2||t.tributarySourceCells.Any(id=>!plan.nature.cells[id].river||plan.nature.cells[id].downstream!=river.id))
                        throw new InvalidDataException("量水站缺少真实汇流依据。");
                    foreach(int id in t.footprintCells){int width=plan.regionColumns*plan.cellColumns,gr=id/width,gc=id%width;
                        var c=field.Sample(t.regionIndex,gc%plan.cellColumns,gr%plan.cellRows);if(c.water||c.tree||c.traceId!=t.id)throw new InvalidDataException("量水站水陆或净空错误。");}
                    if(!RegionAtlasExploration.TryCapture(world,t.position,10,Vector2.zero,Vector2.up,1,"confluence",0,out var area,out var error))throw new InvalidDataException(error);
                    var extra=AtlasTraceContext.Capture(world,area);var exported=extra.traces.SingleOrDefault(v=>v.id==t.id);
                    if(exported==null||!exported.tributarySourceCells.SequenceEqual(t.tributarySourceCells))throw new InvalidDataException("探险汇流来源未导出。");
                    File.WriteAllText(Path.Combine(folder,t.id+"-area.json"),area.ToJson(true));File.WriteAllText(Path.Combine(folder,t.id+"-hooks.json"),JsonUtility.ToJson(extra,true));
                    lines.Add(t.id+" region="+t.regionIndex+" river="+river.id+" tributaries="+string.Join(",",t.tributarySourceCells)+" railDistance="+t.railDistance);
                }
                var photo=hits.OrderByDescending(t=>world.initialRegions.Any(b=>b.index==t.regionIndex)).FirstOrDefault();
                if(photo!=null){
                    GameObject preview=null;
                    try{
                        if(!world.initialRegions.Any(b=>b.index==photo.regionIndex)){
                            preview=new GameObject("量水站实际地区预览");var data=field.Generate(photo.regionIndex);
                            var build=RegionAtlasVisuals.Build(plan,world.profile,data,field,preview.transform);while(build.MoveNext()){}
                        }
                        if(!UnityEngine.Object.FindObjectsOfType<Transform>().Any(t=>t.name.EndsWith("["+photo.id+"]")))throw new InvalidDataException("场景缺少量水站实体。");
                        RegionSceneCapture.Frame(cam,photo.position,12);RegionSceneCapture.Capture(cam,Path.Combine(folder,"01-汇流岸边.png"));
                        var focus=photo.position+Vector3.up*.7f;cam.orthographicSize=4.8f;
                        cam.transform.position=focus+Quaternion.Euler(0,photo.yaw,0)*new Vector3(4,4,7);cam.transform.LookAt(focus);
                        RegionSceneCapture.Capture(cam,Path.Combine(folder,"02-量水站近景.png"));
                    }finally{if(preview)UnityEngine.Object.DestroyImmediate(preview);}
                }
            }finally{cam.transform.SetPositionAndRotation(pos,rot);cam.orthographicSize=size;cam.cullingMask=mask;}
            lines.Add("Condition/footprint/companion data checked for actual instances. No full-trip/performance/reward/history simulation.");
            File.WriteAllLines(Path.Combine(folder,"result.txt"),lines);
        }
    }
}
