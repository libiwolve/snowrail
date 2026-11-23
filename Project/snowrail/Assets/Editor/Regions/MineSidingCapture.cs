using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class MineSidingCapture
    {
        public static bool Capturing{get;private set;}
        public static void Build(){
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        public static void Preview(){
            var dir=Path.GetDirectoryName(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.Combine(dir,"Atlas.json")));
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            if(plan.mineSidings==null||plan.mineSidings.Length==0)AtlasMineSidings.Populate(plan,p);
            Debug.Log("MINE_SIDING_PREVIEW count="+(plan.mineSidings?.Length??0));
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            var s=plan.mineSidings.Single();var mine=plan.sites.Single(m=>m.id==s.siteId);var lines=plan.RailLines().ToArray();
            var line=s.points;var start=line[0];var end=line.Last();float len=RegionAtlasPlan.Length(line);
            if((start-lines[s.sourceLine][s.sourceVertex]).magnitude>.001f||(end-mine.position-world.profile.mineSiding.loadingEnd).magnitude>.001f||
                Vector3.Distance(lines[mine.supplementalRailLine].Last(),end)>.001f)
                throw new InvalidDataException("矿场支线没有准确接到源轨或装煤位。");
            if(!RegionAtlasExploration.TryCapture(world,end,9,Vector2.zero,Vector2.up,1,"mine-siding",0,out var ctx,out string error)||
                !ctx.Area.Places.Any(v=>v.PlaceId==plan.worldId+"/"+s.siteId&&v.RouteConnected))
                throw new InvalidDataException("装煤位的同源探险地点或铁路联系缺失："+error);
            string folder="../../美术/地区远征-运煤支线/"+plan.worldId;Directory.CreateDirectory(folder);
            camera.orthographic=true;
            var b=new Bounds(start,Vector3.zero);foreach(var v in line)b.Encapsulate(v);b.Encapsulate(mine.position);
            Shot("01-从主轨到煤仓",b.center,new Vector3(0,1,-.55f),Mathf.Max(22,b.size.x*.35f,b.size.z*.72f));
            Shot("02-装煤线尽头",end+Vector3.up*.4f+Vector3.forward*3.5f,new Vector3(.45f,.8f,-1),9);
            Shot("03-站场道岔",start,new Vector3(.15f,1.1f,-1),11);
            Debug.Log("MINE_SIDING_PASS "+plan.worldId+" length="+len+" site="+mine.id+" pathVertices="+line.Length+" folder="+folder);
            void Shot(string id,Vector3 focus,Vector3 from,float size){camera.orthographicSize=size;camera.transform.position=focus+from.normalized*(size*2+12);camera.transform.LookAt(focus);RegionSceneCapture.Capture(camera,folder+"/"+id+".png");}
        }
    }
}
