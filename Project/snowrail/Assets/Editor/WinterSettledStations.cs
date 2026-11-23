using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
public static class WinterSettledStations {
    const string Kit="Assets/Art/WinterSettledStations", Local="Assets/LocalWinterSettledStations", Base="Assets/LocalWinterHighlands";
    const string Normal="/G1cSnowJourney.unity",Demo="/G1cClassroomDemo.unity";
    static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
    static T Copy<T>(T asset,string path) where T:ScriptableObject{var copy=Object.Instantiate(asset);AssetDatabase.CreateAsset(copy,path);return copy;}
    static Material Mat(string n,Color c){var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.18f);AssetDatabase.CreateAsset(m,Kit+"/"+n+".mat");return m;}
    static PcgWorldPresentation Make(){
        var old=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterHighlands/Presentation.asset");
        if(!old)throw new IOException("需要 V05 高地配方");
        if(File.Exists(Kit+"/Presentation.asset")){var existing=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");EnsureSurface(existing);return existing;}
        using(var keep=new PcgGenerationAssetLease(old)){
            Directory.CreateDirectory(Kit);AssetDatabase.Refresh();
            Material iron=Mat("炉铁",new Color(.19f,.23f,.25f)),wood=Mat("油木",new Color(.32f,.225f,.145f)),snow=Mat("薄雪",new Color(.81f,.85f,.86f)),brick=Mat("铁锈红",new Color(.53f,.25f,.17f)),green=Mat("前哨灰绿",new Color(.26f,.41f,.40f)),amber=Mat("灯晶",new Color(.96f,.65f,.22f));
            amber.EnableKeyword("_EMISSION");amber.SetColor("_EmissionColor",new Color(.6f,.31f,.07f));
            var apps=old.world.settings.siteAppearances.Select(a=>{
                bool west=a.centerCell==76851;if(!west&&a.centerCell!=460694)throw new Exception("非预期站镇");
                string folder=Kit+"/"+(west?"WestDepot":"EastOutpost");Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                var root=(GameObject)PrefabUtility.InstantiatePrefab(a.prefab);try{
                    root.name=west?"西站补给镇":"方舟站前哨";var mats=new[]{iron,wood,west?brick:green,snow,amber};
                    if(west){new WinterTownRoofArt(root,"depot/0","货仓架高水塔",mats).WaterTower();new WinterTownRoofArt(root,"heat/0","供暖双烟囱",mats).Boiler();}
                    else{new WinterTownRoofArt(root,"station/0","前哨通信塔",mats).Beacon();new WinterTownRoofArt(root,"workshop/0","检修房收讯架",mats).Receivers();}
                    var prefab=PrefabUtility.SaveAsPrefabAsset(root,folder+"/Town.prefab");if(!prefab)throw new Exception("保存聚落失败");
                    var app=Copy(a,folder+"/Appearance.asset");app.prefab=prefab;EditorUtility.SetDirty(app);return app;
                }finally{Object.DestroyImmediate(root);}
            }).ToArray();
            var settings=Copy(old.world.settings,Kit+"/Settings.asset");settings.siteAppearances=apps;
            var world=Copy(old.world,Kit+"/World.asset");world.settings=settings;
            var p=Copy(old,Kit+"/Presentation.asset");p.world=world;
            EnsureSurface(p);

            EditorUtility.SetDirty(settings);EditorUtility.SetDirty(world);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();return p;
        }
    }
    static void EnsureSurface(PcgWorldPresentation p){
        if(p.sharedSurface.world==p.world)return;
        var old=p.sharedSurface;var path=Kit+"/Surface.asset";
        var surface=File.Exists(path)?AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(path):Copy(old,path);
        surface.world=p.world;
        if(old.surroundings){var outerPath=Kit+"/SurroundingSurface.asset";var outer=File.Exists(outerPath)?AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(outerPath):Copy(old.surroundings,outerPath);outer.world=p.world;surface.surroundings=outer;EditorUtility.SetDirty(outer);}
        p.sharedSurface=surface;surface.Validate();EditorUtility.SetDirty(surface);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
    }
    static GameObject Locate(PcgSiteAppearance a,Vector3 offset){
        var t=Object.FindObjectsOfType<Transform>(true).Where(v=>Vector3.Distance(v.position,a.position+offset)<.015f&&PrefabUtility.IsAnyPrefabInstanceRoot(v.gameObject)).OrderByDescending(v=>v.GetComponentsInChildren<MeshFilter>().Length).FirstOrDefault();
        if(!t||!t.GetComponentsInChildren<Transform>().Any(v=>v.name=="station/0"))throw new Exception("场景缺站镇 "+a.centerCell);
        return t.gameObject;
    }
    [MenuItem("Snowrail/聚落/查看当前两座站镇")]
    static void CaptureCurrent(){
        var scene=EditorSceneManager.GetActiveScene();
        if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
            throw new InvalidOperationException("请在已保存的正常长途沙盘中查看站镇。");
        var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        var output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/station-exterior");Directory.CreateDirectory(output);
        var previous=Output;var go=new GameObject("临时站镇观察镜头"){hideFlags=HideFlags.HideAndDontSave};
        try{
            var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
            Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);Pictures(p,"current",camera);
        }finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);}
    }
    internal static void Pictures(PcgWorldPresentation p,string prefix,Camera camera=null){
        if(string.IsNullOrEmpty(Output))return;
        var cam=camera?camera:Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
        foreach(var a in p.world.settings.siteAppearances){
            var town=Locate(a,p.world.mapSource.RootOffset);var ts=town.GetComponentsInChildren<Transform>();var homes=ts.Where(t=>t.name=="station/0"||t.name=="heat/0"||t.name=="depot/0"||t.name=="workshop/0"||t.name=="west/1"||t.name=="east/1"||t.name=="streetEast/1"||t.name=="streetWest/1").ToArray();
            var b=new Bounds(homes[0].position,Vector3.zero);foreach(var h in homes)b.Encapsulate(h.position);
            var center=b.center+Vector3.up;var from=new Vector3(11,11,-16).normalized*Mathf.Max(21,b.size.magnitude*1.25f);WinterTeamViews.Close(cam,chunks,prefix+"-"+a.centerCell,center+from,center,47);
            var railPts=p.world.mapSource.RootOffset;var stop=a.centerCell==76851?new Vector3(106.535f,11.943f,98.259f):new Vector3(1890.6f,6.25f,569.5f);
            var eye=stop+Vector3.up*1.08f;WinterTeamViews.Close(cam,chunks,prefix+"-platform-"+a.centerCell,eye,center+Vector3.up*.65f,64);
        }
    }
    internal static void Build(PcgWorldPresentation p,string destination){
        if(Directory.Exists(destination))throw new IOException("保留已有本地产物，请先打开或另选恢复目录："+destination);
        var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,p.sharedSurface);
        Directory.CreateDirectory(destination);AssetDatabase.Refresh();
        foreach(string suffix in new[]{Normal,Demo}){
            string from=Base+suffix;var hash=PcgGenerationFingerprint.HashFile(from);var sc=EditorSceneManager.OpenScene(from);
            var boot=Object.FindObjectOfType<PcgWorldBootstrap>();var original=boot.world;
            foreach(var a in p.world.settings.siteAppearances){var old=Locate(a,original.mapSource.RootOffset);
                var fresh=(GameObject)PrefabUtility.InstantiatePrefab(a.prefab,old.transform.parent);fresh.transform.SetLocalPositionAndRotation(old.transform.localPosition,old.transform.localRotation);
                fresh.transform.localScale=old.transform.localScale;Object.DestroyImmediate(old);}
            boot.world=p.world;boot.mapSystem.generationSettings=p.world.settings;
            WinterScenePresentation.Restore(p,map,rail,surface,destination,suffix==Normal);
            AssetDatabase.SaveAssets();WinterScenePresentation.Verify(p);
            if(!EditorSceneManager.SaveScene(sc,destination+suffix,true)||hash!=PcgGenerationFingerprint.HashFile(from))throw new IOException("另存失败或源场景被写入");
        }
    }
    static void Check(PcgWorldPresentation p,string suffix){
        PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Local+suffix));var boot=Object.FindObjectOfType<PcgWorldBootstrap>();if(boot.world!=p.world||boot.mapSystem.generationSettings!=p.world.settings)throw new Exception("场景配置不一致");
        foreach(var a in p.world.settings.siteAppearances){var town=Locate(a,p.world.mapSource.RootOffset);
            if(PrefabUtility.GetCorrespondingObjectFromSource(town)!=a.prefab)throw new Exception("缺失新聚落预制体");}
        WinterScenePresentation.Verify(p);
    }
    [MenuItem("Snowrail/聚落/打开长途双站聚落")]
    public static void Open(){
        if(Application.isPlaying||(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()))return;
        var p=Make();using(var keep=new PcgGenerationAssetLease(p)){if(!File.Exists(Local+Normal)){
            if(File.Exists(Base+Normal)&&File.Exists(Base+Demo))Build(p,Local);else PcgSourceWorldBuilder.Build(p,Local,"WinterSettledStations",Debug.Log);}
            Check(p,Demo);Check(p,Normal);}
    }
    public static void Dress(){
        try{var p=Make();using(var hold=new PcgGenerationAssetLease(p)){
            WinterTownYardArt.Apply(p,Kit,Output);
            foreach(var suffix in new[]{Normal,Demo})Check(p,suffix);
            Pictures(p,"yard");File.WriteAllText(Path.Combine(Output,"yard-saved.txt"),"Two town prefabs dressed inside existing reservations and linked to both saved scenes. New surface assets bind same world. Static visual inspection; no train/core edits.");
        }EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"yard-failure.txt"),e.ToString());EditorApplication.Exit(1);}
    }
    public static void Services(){
        try{var p=Make();using(var hold=new PcgGenerationAssetLease(p)){
            WinterTownServiceArt.Apply(p,Kit,Output);
            foreach(var suffix in new[]{Normal,Demo})Check(p,suffix);
            Pictures(p,"services");
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();
            foreach(var a in p.world.settings.siteAppearances){
                var town=Locate(a,p.world.mapSource.RootOffset);
                var host=town.GetComponentsInChildren<Transform>().Single(t=>t.name=="heat/0");
                var target=host.position+Vector3.up*1.1f;
                WinterTeamViews.Close(Camera.main,chunks,"services-close-"+a.centerCell,target+new Vector3(-8,5,-10),target,49);
            }
            File.WriteAllText(Path.Combine(Output,"services-saved.txt"),"Six source service prefabs inside original building envelopes. Both saved town scenes reopened. Static screenshots; no train/core edits.");
        }EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"services-failure.txt"),e.ToString());EditorApplication.Exit(1);}
    }
    public static void IntegrateSpring(){
        try{var p=Make();using(var hold=new PcgGenerationAssetLease(p)){
            const string springScene="Assets/LocalWinterSpringBanks/G1cSnowJourney.unity";
            var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterSpringShelves/Presentation.asset");
            if(!source||!source.thermalShore||!source.thermalShore.shelves||source.world.mapSource.Revision!=p.world.mapSource.Revision)
                throw new IOException("缺少相同地图版本的泉岸矿华源资产");
            var hash=PcgGenerationFingerprint.HashFile(springScene);
            EditorSceneManager.OpenScene(springScene);
            var original=Object.FindObjectOfType<PcgThermalShoreLayer>();
            if(!original||original.profile!=source.thermalShore||!original.transform.Find(PcgSpringShelfBuilder.Name))
                throw new IOException("泉岸场景与源配方不一致");
            string shorePath=Kit+"/ThermalShore.asset";
            var shore=AssetDatabase.LoadAssetAtPath<PcgThermalShoreProfile>(shorePath);
            if(!shore)shore=Copy(source.thermalShore,shorePath);
            shore.Validate();p.thermalShore=shore;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            var copy=Object.Instantiate(original.gameObject);copy.GetComponent<PcgThermalShoreLayer>().profile=shore;
            copy.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var prefab=PrefabUtility.SaveAsPrefabAsset(copy,Kit+"/ThermalShore.prefab");Object.DestroyImmediate(copy);
            if(!prefab)throw new IOException("泉岸预制体保存失败");
            foreach(string suffix in new[]{Normal,Demo}){
                var scene=EditorSceneManager.OpenScene(Local+suffix);var old=Object.FindObjectOfType<PcgThermalShoreLayer>();
                if(!old)throw new IOException("聚落场景缺少原泉岸");
                var replacement=(GameObject)PrefabUtility.InstantiatePrefab(prefab,old.transform.parent);
                replacement.transform.SetLocalPositionAndRotation(old.transform.localPosition,old.transform.localRotation);
                replacement.transform.localScale=old.transform.localScale;Object.DestroyImmediate(old.gameObject);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("合并泉岸场景保存失败");
            }
            foreach(string suffix in new[]{Normal,Demo}){
                Check(p,suffix);var actual=Object.FindObjectOfType<PcgThermalShoreLayer>();
                if(actual.profile!=p.thermalShore||!actual.transform.Find(PcgSpringShelfBuilder.Name)||actual.ventCells.Length!=14)
                    throw new IOException("重开后的泉岸缺失");
            }
            if(hash!=PcgGenerationFingerprint.HashFile(springScene))throw new IOException("原泉岸场景被改写");
            CaptureSpring(p);
            File.WriteAllText(Path.Combine(Output,"integrated.txt"),"Two saved town scenes reopened with six service buildings and 14 spring vents, sinter shelf mesh and approach. Source presentation points to the same shore profile as both scenes. Prior spring scene preserved. Static visual check, no new full generation or runtime claim.");
        }EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"integration-failure.txt"),e.ToString());EditorApplication.Exit(1);}
    }
    static void CaptureSpring(PcgWorldPresentation p){
        var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();
        foreach(var ps in layer.GetComponentsInChildren<ParticleSystem>()){ps.Simulate(4,true,true);ps.Pause();}
        var path=JsonUtility.FromJson<PcgShoreApproachPlanner.PathData>(File.ReadAllText("Assets/LocalWinterSpringBanks/ThermalShore/approach.json"));
        var vent=layer.transform.Find("泉岸气 "+path.vent);
        if(!vent)throw new IOException("泉岸接近路线的泉口缺失");
        var at=vent.position-Vector3.up*p.thermalShore.steam.steamLift;
        var dir=path.points.Last()+layer.transform.position-at;dir.y=0;dir.Normalize();
        var chunks=Object.FindObjectsOfType<MapStreamChunk>();
        WinterTeamViews.Close(Camera.main,chunks,"integrated-spring-detail",at+dir*2.2f+Vector3.up*1.25f,at+Vector3.up*.12f,52);
        WinterTeamViews.Close(Camera.main,chunks,"integrated-spring-shore",at+dir*14+Vector3.up*8,at,56);
    }
    public static void SpringPictures(){try{var p=Make();using(var hold=new PcgGenerationAssetLease(p)){Check(p,Normal);CaptureSpring(p);}EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    public static void Stage(){try{Open();var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");Pictures(p,"after");File.WriteAllText(Path.Combine(Output,"saved.txt"),"Reopened both scenes, two source prefab variants with unchanged footprints, source scene hashes unchanged. Screenshots are static station-side and oblique cameras.");EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
}
}
