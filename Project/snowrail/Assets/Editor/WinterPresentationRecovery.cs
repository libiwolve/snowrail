using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterPresentationRecovery
    {
        const string Destination="Assets/LocalWinterPresentationRecovery";
        const string Kit="Assets/Art/WinterSettledStations";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        public static void Run()
        {
            try
            {
                Directory.CreateDirectory(Output);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
                if(!p)throw new IOException("双站源配方缺失。");
                var paths=new[]{"Assets/LocalWinterSettledStations/G1cSnowJourney.unity","Assets/LocalWinterSettledStations/G1cClassroomDemo.unity",
                    "Assets/LocalWinterHighlands/G1cSnowJourney.unity","Assets/LocalWinterHighlands/G1cClassroomDemo.unity"};
                var hashes=paths.ToDictionary(x=>x,PcgGenerationFingerprint.HashFile);
                var report=new List<string>();
                using(var hold=new PcgGenerationAssetLease(p))
                {
                    WinterSettledStations.Build(p,Destination);
                    foreach(string file in new[]{"MineralCrust.asset","Footprints.asset","Sinter.asset","WarmWater.asset"})
                    {
                        var original=AssetDatabase.LoadAssetAtPath<Mesh>(Kit+"/WarmSpring/Geometry/"+file);
                        var fresh=AssetDatabase.LoadAssetAtPath<Mesh>(Destination+"/ThermalShore/"+file);
                        if(!original||!fresh||!original.vertices.SequenceEqual(fresh.vertices)||!original.triangles.SequenceEqual(fresh.triangles)||
                            !original.colors.SequenceEqual(fresh.colors)||!original.normals.SequenceEqual(fresh.normals)||!original.uv.SequenceEqual(fresh.uv))
                            throw new InvalidDataException("源重建网格与当前温泉不一致："+file);
                        report.Add(file+": vertices/indices/colors/normals/UV exactly match current source mesh; vertices="+fresh.vertexCount);
                    }
                    foreach(string file in new[]{"vent-cells.json","approach.json","sinter.json","warm-water.json"})
                    {
                        if(File.ReadAllText(Kit+"/WarmSpring/Geometry/"+file)!=File.ReadAllText(Destination+"/ThermalShore/"+file))
                            throw new InvalidDataException("源重建泉口/路径/水格不同："+file);
                        report.Add(file+": exact match");
                    }
                    foreach(string name in new[]{"G1cSnowJourney.unity","G1cClassroomDemo.unity"})
                    {
                        var scene=EditorSceneManager.OpenScene(Destination+"/"+name);
                        report.Add(name+": "+PcgSavedWorldScene.Verify(scene));WinterScenePresentation.Verify(p);
                        var boot=Object.FindObjectOfType<Snowrail.Map.PCG.PcgWorldBootstrap>();
                        if(boot.world!=p.world||boot.mapSystem.generationSettings!=p.world.settings)throw new Exception("恢复世界绑定错误。");
                        foreach(var a in p.world.settings.siteAppearances)
                        {
                            bool found=Object.FindObjectsOfType<Transform>().Any(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&
                                PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==a.prefab&&Vector3.Distance(t.position,a.position+p.world.mapSource.RootOffset)<.005f);
                            if(!found)throw new Exception("恢复场景未接当前城镇 "+a.centerCell);
                        }
                        var shore=Object.FindObjectOfType<PcgThermalShoreLayer>();
                        var systems=shore.GetComponentsInChildren<ParticleSystem>();
                        if(shore.ventCells.Length!=14||systems.Count(s=>s.name.StartsWith("水面热汽 "))!=16)throw new Exception("恢复场景泉岸与水面热汽数量不符。");
                        report.Add(name+": current two towns, 14 vents, 16 water plumes, three relic prefabs connected.");
                    }
                    foreach(var item in hashes)if(item.Value!=PcgGenerationFingerprint.HashFile(item.Key))throw new Exception("保留场景被修改："+item.Key);
                    report.Add("All four existing scenes unchanged. Rebuilt optional presentation from source; reused V05 terrain/forest/rail caches. Not a fresh full-world build or drive.");
                    var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();
                    foreach(var system in layer.GetComponentsInChildren<ParticleSystem>()){system.Simulate(8,true,true);system.Pause();}
                    var water=layer.transform.Find(PcgThermalWaterBuilder.Name).GetComponent<MeshRenderer>().bounds;
                    WinterTeamViews.Close(Camera.main,Object.FindObjectsOfType<MapStreamChunk>(),"recovered-spring",water.center+new Vector3(-70,85,-110),water.center,53);
                    File.WriteAllLines(Path.Combine(Output,"recovery-passed.txt"),report);
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
