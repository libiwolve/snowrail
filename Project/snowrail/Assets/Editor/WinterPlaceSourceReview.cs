using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    public static class WinterPlaceSourceReview
    {
        const string Key="Snowrail.PlaceSourceReview";
        const string Scene="Assets/LocalWinterPlaceContract/PlaceContract.unity";
        const string SourcePath=WinterLandscapeSource.Folder+"/Places.asset";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [Serializable] sealed class Receipt { public Entry[] places; public bool sourceValidated, savedReopened, runtimeReady, levelsUnchanged, duplicateRejected, surfaceUnchanged; public int footprintQueries,forestRemoved; public string scope="Place registration, shared occupancy, forest filtering and actual Play query contract. Full cold map and driving acceptance are separate."; }
        [Serializable] sealed class Entry { public string placeId, appearanceGuid, status; public int reservedCells, overlapCells; public bool routeConnected; }
        static WinterPlaceSourceReview(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
        public static void Start()
        {
            try
            {
                if(File.Exists(Scene)||File.Exists(SourcePath))throw new IOException("保留已有地点源与验收场景，请勿覆盖。");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
                // StreamingAssets is copied raw by Unity; import a frozen, portable source beside the recipe.
                string input=WinterLandscapeSource.Folder+"/Inputs/places.json";
                File.Copy("Assets/StreamingAssets/places-v01/p1-places-v01.json",input,false);
                AssetDatabase.ImportAsset(input,ImportAssetOptions.ForceSynchronousImport);
                var doc=AssetDatabase.LoadAssetAtPath<TextAsset>(input);
                if(!p||!doc)throw new InvalidDataException("统一表现配方或地点 TextAsset 尚未导入。");
                var parsed=JsonUtility.FromJson<PcgPlaceDocument>(doc.text);
                var source=ScriptableObject.CreateInstance<PcgPlaceSource>();source.document=doc;
                source.bindings=parsed.places.Select(v=>
                {
                    if(AssetDatabase.AssetPathToGUID(v.appearance.path)!=v.appearance.guid)throw new Exception("地点 GUID 与实际路径不一致："+v.id);
                    var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(v.appearance.path);
                    return new PcgPlaceBinding{placeId=v.id,appearanceGuid=v.appearance.guid,appearance=appearance,
                        prefabGuid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(appearance.prefab))};
                }).ToArray();
                AssetDatabase.CreateAsset(source,SourcePath);p.places=source;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
                if(AssetDatabase.GetDependencies(WinterLandscapeSource.Presentation,true).Any(s=>s.StartsWith("Assets/Local",StringComparison.Ordinal)))throw new Exception("源配置仍依赖本地缓存。");
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                    var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                    var surface=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
                    var heights=landscape.Delta.Keys.ToDictionary(id=>id,id=>surface.Corner(id,0).y);
                    var levels=(int[])map.Layout.Settlements.level.Clone();
                    var candidates=source.bindings.SelectMany(b=>
                    {
                        int r=b.appearance.centerCell/map.Cols,c=b.appearance.centerCell%map.Cols;
                        return PcgForestScatter.Candidates(map,p.world.settings.biome,p.vegetation,Math.Max(0,c-45),Math.Max(0,r-45),90,90,landscape);
                    }).ToList();
                    int before=PcgForestScatter.Filter(map,candidates,p.vegetation).Count;
                    PcgPlacePreparation.Apply(source,p.world,map,surface,rail.File.pHash,stations.SourceHash,p.landscape);
                    var report=new Receipt{sourceValidated=true,levelsUnchanged=levels.SequenceEqual(map.Layout.Settlements.level),
                        surfaceUnchanged=heights.All(pair=>surface.Corner(pair.Key,0).y==pair.Value),forestRemoved=before-PcgForestScatter.Filter(map,candidates,p.vegetation).Count};
                    try{map.Layout.RegisterPlaces(map.Layout.Places.ToArray(),map.Placement);}catch(ArgumentException){report.duplicateRejected=true;}
                    if(!report.levelsUnchanged||!report.surfaceUnchanged||!report.duplicateRejected||report.forestRemoved<=0)throw new Exception("地点登记改变地表/等级、重复未拒绝或树林未避让。");
                    File.WriteAllText(Path.Combine(Output,"source-check.json"),JsonUtility.ToJson(report,true));
                    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                    var root=new GameObject("实际地点外观");root.transform.position=p.world.mapSource.RootOffset;
                    foreach(var a in map.Layout.Appearances)
                    {
                        var go=(GameObject)PrefabUtility.InstantiatePrefab(a.prefab,root.transform);
                        go.transform.localPosition=a.position;go.transform.localRotation=Quaternion.Euler(a.rotation);
                    }
                    var service=new GameObject("同源地点查询").AddComponent<PcgMapSystem>();service.enabled=false;
                    service.transform.position=p.world.mapSource.RootOffset;service.mapSource=p.world.mapSource;service.generationSettings=p.world.settings;
                    var boot=new GameObject("地点运行时接线").AddComponent<PcgWorldBootstrap>();boot.world=p.world;boot.mapSystem=service;
                    boot.consumers=new GameObject("地点就绪后启用");boot.consumers.SetActive(false);
                    boot.surfaceProfile=p.sharedSurface;boot.landscape=p.landscape;boot.expectedLandscapeFingerprint=p.landscape.ContentFingerprint;
                    boot.places=source;boot.expectedPlaceFingerprint=source.ContentFingerprint;
                    boot.expectedTerrainRevision=p.world.mapSource.Revision;boot.expectedCurveHash=rail.File.pHash;boot.expectedStationHash=stations.SourceHash;
                    Directory.CreateDirectory(Path.GetDirectoryName(Scene));AssetDatabase.Refresh();
                    if(!EditorSceneManager.SaveScene(scene,Scene))throw new IOException("地点验收场景保存失败。");
                    EditorSceneManager.OpenScene(Scene);
                    if(Object.FindObjectOfType<PcgWorldBootstrap>().expectedPlaceFingerprint!=source.ContentFingerprint)throw new Exception("重开后地点来源不符。");
                }
                SessionState.SetBool(Key,true);SessionState.SetInt(Key+"Exit",-1);SessionState.SetString(Key+"Output",Output);
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||SessionState.GetInt(Key+"Exit",-1)>=0)return;
            string output=SessionState.GetString(Key+"Output","");
            try
            {
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>();
                if(!boot||!string.IsNullOrEmpty(boot.Failure))throw new Exception(boot?boot.Failure:"地点运行时入口缺失。");
                if(!boot.IsReady)return;
                var map=boot.mapSystem.Data;
                var report=JsonUtility.FromJson<Receipt>(File.ReadAllText(Path.Combine(output,"source-check.json")));
                report.savedReopened=true;report.runtimeReady=boot.consumers.activeSelf;
                var sites=map.Layout.Places.ToArray();
                if(sites.Length!=4||map.Layout.Appearances.Count()!=6)throw new Exception("四处新地点或原两镇丢失/重复。");
                report.places=sites.Select(p=>new Entry{placeId=p.PlaceId,appearanceGuid=p.AppearanceGuid,status=p.Status.ToString(),
                    reservedCells=p.ReservedCells.Count,routeConnected=p.RouteConnected,
                    overlapCells=p.ReservedCells.Intersect(sites.Where(other=>other!=p).SelectMany(other=>other.ReservedCells)
                        .Concat(map.Layout.Settlements.centers.SelectMany(c=>map.Layout.ReservedFootprint(c.i)))).Count()}).ToArray();
                foreach(var p in sites)foreach(int id in p.ReservedCells)
                {
                    var cell=map.Cells[id];
                    if(map.Layout.LevelAt(id)!=0 || !map.Layout.TryGetPlaceAtCell(id,out var found) || found!=p ||
                        !boot.mapSystem.TryGetPlaceAtLocalPosition(cell.X,cell.Z,out var local)||local!=p || !map.Placement.Blocks(cell.X,cell.Z,true))
                        throw new Exception("地点占地/任意位置查询与树林净空不同源："+id);
                    report.footprintQueries++;
                }
                if(!report.runtimeReady||report.places.Any(p=>p.overlapCells!=0))throw new Exception("地点重叠或消费方未启用。");
                File.WriteAllText(Path.Combine(output,"receipt.json"),JsonUtility.ToJson(report,true));
                SessionState.SetInt(Key+"Exit",0);EditorApplication.ExitPlaymode();
            }
            catch(Exception e){File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());SessionState.SetInt(Key+"Exit",1);EditorApplication.ExitPlaymode();}
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredEditMode||!SessionState.GetBool(Key,false))return;
            int exit=SessionState.GetInt(Key+"Exit",-1);if(exit<0)return;
            SessionState.SetBool(Key,false);EditorApplication.Exit(exit);
        }
    }
}
