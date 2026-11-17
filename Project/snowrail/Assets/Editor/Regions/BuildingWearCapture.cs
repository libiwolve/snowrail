using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class BuildingWearCapture
    {
        public static bool OnlyWear{get;private set;}
        public static void InstallAndBuild(){
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);BuildingWearAssets.Install(profile);
            OnlyWear=true;try{RegionAtlasScene.Build();}finally{OnlyWear=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            var recipe=AssetDatabase.LoadAssetAtPath<AtlasBuildingWearProfile>(BuildingWearAssets.Folder+"/Settings.asset");recipe.Validate();
            string folder="../../美术/地区远征-建筑封窗/"+plan.worldId;Directory.CreateDirectory(folder);
            var lines=new System.Collections.Generic.List<string>();
            foreach(var entry in recipe.entries)foreach(var variant in entry.variants){
                var windows=variant.GetComponentsInChildren<MeshRenderer>().Where(r=>recipe.windowNames.Contains(r.name)).ToArray();
                int dark=windows.Count(w=>w.sharedMaterial==recipe.darkGlass),boarded=windows.Count(w=>w.transform.childCount>0);
                if(dark==0||dark==windows.Length||boarded==0)throw new InvalidDataException("封窗比例没有生效。");
                lines.Add(variant.name+": total="+windows.Length+", dark="+dark+", boarded="+boarded+", warm="+(windows.Length-dark));
            }
            var city=plan.sites.First(s=>s.scale=="City"&&world.initialRegions.Any(b=>b.index==s.regionIndex));
            int sceneBoards=UnityEngine.Object.FindObjectsOfType<MeshRenderer>().Count(r=>r.name=="旧木板封窗");
            if(sceneBoards==0)throw new InvalidDataException("当前场景仍是未封窗旧模型，不能用源Prefab检查替代场景接入。");
            lines.Add("actual scene board objects="+sceneBoards);
            var position=camera.transform.position;var rotation=camera.transform.rotation;float size=camera.orthographicSize;
            try{
                RegionSceneCapture.Frame(camera,city.position+Vector3.up,12);RegionSceneCapture.Capture(camera,Path.Combine(folder,"01-矿业城少量暖窗.png"));
                RegionSceneCapture.Frame(camera,city.position+new Vector3(-2,2,1),6);RegionSceneCapture.Capture(camera,Path.Combine(folder,"02-住宅封窗近景.png"));
            }finally{camera.transform.SetPositionAndRotation(position,rotation);camera.orthographicSize=size;}
            File.WriteAllText(Path.Combine(folder,"result.txt"),"world="+plan.worldId+"\n"+string.Join("\n",lines)+"\nPASS: generated independent prefabs referenced by city combinations, actual city render. Visual condition only; no population or final-lighting simulation.");
        }
    }
}
