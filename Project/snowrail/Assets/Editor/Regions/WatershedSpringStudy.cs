using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class WatershedSpringStudy
    {
        const string Art=RegionAtlasScene.Art+"/WatershedStudy";
        public static void Build(){
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(Art+"/AtlasCandidate.asset");
            var scene=File.ReadAllText(RegionAtlasScene.Local+"/WatershedStudy/latest.txt").Trim();
            var saved=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            int oldCount=AtlasSpringPlanner.Select(saved,profile).Length;
            var config=AssetDatabase.LoadAssetAtPath<AtlasSpringProfile>(Art+"/GreatSpring.asset");
            if(!config){config=Object.Instantiate(profile.spring);config.name="WatershedGreatSpring";AssetDatabase.CreateAsset(config,Art+"/GreatSpring.asset");}
            config.requireWindowView=false;profile.spring=config;EditorUtility.SetDirty(config);EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
            var found=AtlasSpringPlanner.Select(saved,profile);
            Debug.Log("WATERSHED_SPRING_SELECTION same saved terrain: window="+oldCount+" shoreline="+found.Length);
            if(found.Length!=1)throw new InvalidOperationException("候选流域仍未找到合适的沿岸温泉，停止构建。");
            WatershedJourneyStudy.Build();
        }
        internal static void Capture(RegionAtlasWorld world,string folder,Camera camera){
            if(world.Plan.springs.Length==0)return;
            var spring=world.Plan.springs.Single();var facts=world.LoadFacts(spring.regionIndex);
            var warm=facts.cells.Where(c=>c.springId==spring.id).ToArray();
            if(warm.Length!=spring.waterCells.Length||warm.Any(c=>c.frozen||!c.water||c.river||c.ice!=0))throw new InvalidDataException("温泉范围与实际活水不一致。");
            if(!world.Plan.nature.cells[spring.sourceCell].lake)throw new InvalidDataException("温泉失去原湖水源。");
            var steam=Object.FindObjectsOfType<ParticleSystem>().Where(p=>p.name.StartsWith("大温泉")).ToArray();
            foreach(var ps in steam){ps.Simulate(3.5f,false,true);ps.Pause();}
            if(steam.Length==0||steam.Any(p=>p.particleCount==0))throw new InvalidDataException("温泉薄汽未出现。");
            RegionSceneCapture.Frame(camera,spring.position,17);RegionSceneCapture.Capture(camera,folder+"/温泉与冰岸.png");
            RegionSceneCapture.Frame(camera,(spring.position+spring.railPoint)*.5f,36);RegionSceneCapture.Capture(camera,folder+"/温泉沿途.png");
            if(!AtlasExplorationBundle.TryCapture(world,spring.position,6,Vector2.zero,Vector2.up,1,"watershed-spring",0,out var bundle,out var error))throw new InvalidDataException(error);
            if(!bundle.context.Area.Places.Any(p=>p.PlaceId==world.Plan.worldId+"/"+spring.id))throw new InvalidDataException("探险数据缺少温泉身份。");
            File.WriteAllText(folder+"/spring-bundle.json",bundle.ToJson(true));
            File.WriteAllText(folder+"/spring.txt",$"{world.Plan.worldId} source={spring.sourceCell} region={spring.regionIndex} warmHexes={warm.Length} plumes={steam.Length} railDistance={Vector3.Distance(spring.position,spring.railPoint):F1} requireWindowView={world.profile.spring.requireWindowView}");
        }
    }
}
