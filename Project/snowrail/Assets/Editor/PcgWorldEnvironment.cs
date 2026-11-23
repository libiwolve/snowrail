using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Combines persistent towns, rail surface and filtered ecology using one local world recipe.</summary>
    public static class PcgWorldEnvironment
    {
        public const string Folder="Assets/LocalP1World/Environment";
        public const string ScenePath=PcgLocalScenePaths.BuildStages+"/P1EnvironmentLocal.unity";
        public const string ProfilePath=Folder+"/Presentation.asset";
        [Serializable] sealed class Manifest
        {
            public string terrainRevision,pHash,stationHash,sourceProfileHash,sourceProfilePath;
            public int towns,forestChunks,railChunks;
            public long forestNearBytes;
        }

        [MenuItem("Snowrail/开发诊断/P1生成中间层/生成或打开环境")]
        public static void OpenOrBuild()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请在编辑状态打开环境场景。");
            PcgLocalScenePaths.Ensure();
            if(File.Exists(ScenePath)) { VerifyExisting();EditorSceneManager.OpenScene(ScenePath,UnityEditor.SceneManagement.OpenSceneMode.Additive);return; }
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Build();
        }

        internal static void Build(string sourcePath=PcgWorldTerrainReview.ProfilePath)
        {
            PcgLocalScenePaths.Ensure();
            if(Directory.Exists(Folder) || File.Exists(ScenePath))throw new InvalidOperationException("本地环境已存在；先校验复用，不覆盖。");
            EditorSceneManager.OpenScene(PcgWorldTerrainReview.ScenePath);
            var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(sourcePath);
            var world=PcgWorldTowns.BuildLocal(source,out _);
            var data=world.LoadMapData();var rail=world.LoadFinalRail(data);var stations=world.LoadStations(data,rail);
            var railPrefab=PcgWorldRailSurface.BuildLocal(source,out _);
            var sourceHash=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(source)).ToString();
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var presentation=Object.Instantiate(source);presentation.name="LocalP1Environment";presentation.world=world;
            if(source.sharedSurface)
            {
                presentation.sharedSurface=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/LocalP1World/SharedSurface/Surface.asset");
                if(!presentation.sharedSurface||presentation.sharedSurface.world!=world)throw new InvalidOperationException("首次生成的地形没有绑定最终城镇世界。");
            }
            AssetDatabase.CreateAsset(presentation,ProfilePath);
            var root=new GameObject("P1 Environment · 统一占地与最终线路");
            foreach(var appearance in world.settings.siteAppearances)
            {
                var town=(GameObject)PrefabUtility.InstantiatePrefab(appearance.prefab,root.transform);
                town.transform.localPosition=appearance.position;town.transform.localRotation=Quaternion.Euler(appearance.rotation);
            }
            var surface=(GameObject)PrefabUtility.InstantiatePrefab(railPrefab,root.transform);
            surface.transform.localPosition=Vector3.zero;
            var ground=presentation.sharedSurface?new MapProtectedSurface(data,presentation.sharedSurface):null;
            var forest=PcgWorldForest.BuildInto(root.transform,data,presentation,Folder+"/Forest",ground!=null?"P1SharedSurface/Forest":"P1ForestLocal",ground,ground!=null?presentation.groundForestOverviewMaterial:null);
            var manifest=new Manifest {terrainRevision=world.mapSource.Revision,pHash=rail.File.pHash,stationHash=stations.SourceHash,sourceProfileHash=sourceHash,sourceProfilePath=AssetDatabase.GetAssetPath(source),
                towns=world.settings.siteAppearances.Length,forestChunks=forest.chunks.Length,
                forestNearBytes=forest.chunks.Sum(c=>c.meshBytes),railChunks=surface.GetComponent<MapStreamController>().chunks.Length};
            PrefabUtility.SaveAsPrefabAssetAndConnect(root,Folder+"/Environment.prefab",InteractionMode.AutomatedAction);
            root.transform.position=world.mapSource.RootOffset;
            var west=world.settings.siteAppearances.Single(a=>a.centerCell==76851);
            var focus=new GameObject("P1 Environment Focus").transform;focus.position=root.transform.position+west.position;
            var camera=Camera.main;camera.orthographic=true;camera.orthographicSize=34;
            camera.transform.position=focus.position+new Vector3(25,65,-45);camera.transform.LookAt(focus.position);
            foreach(var stream in Object.FindObjectsOfType<MapStreamController>())
            {
                stream.detail.observers=new[]{camera};stream.detail.detailFoci=new[]{focus};
                PrefabUtility.RecordPrefabInstancePropertyModifications(stream.detail);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),ScenePath);
            File.WriteAllText(Folder+"/manifest.json",JsonUtility.ToJson(manifest,true));AssetDatabase.Refresh();
        }

        public static string VerifyExisting()
        {
            PcgLocalScenePaths.Ensure();
            if(!File.Exists(ScenePath) || !File.Exists(Folder+"/manifest.json"))throw new InvalidOperationException("本地环境尚未完整生成。");
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Folder+"/manifest.json"));
            if(manifest==null)throw new InvalidOperationException("环境生成清单缺失。");
            var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(string.IsNullOrEmpty(manifest.sourceProfilePath)?PcgWorldTerrainReview.ProfilePath:manifest.sourceProfilePath);
            var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(ProfilePath);
            if(!presentation || !presentation.world || AssetDatabase.GetAssetPath(presentation.world)!=PcgWorldTowns.WorldPath)
                throw new InvalidOperationException("环境没有接到已保存城镇的本地世界。");
            var data=presentation.world.LoadMapData();var rail=presentation.world.LoadFinalRail(data);var stations=presentation.world.LoadStations(data,rail);
            if(manifest==null || manifest.pHash!=rail.File.pHash || manifest.stationHash!=stations.SourceHash || manifest.terrainRevision!=presentation.world.mapSource.Revision ||
                manifest.sourceProfileHash!=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(source)).ToString())
                throw new InvalidOperationException("本地环境与源版本不同，需显式备份重生成。");
            var prefab=PcgEnvironmentReferences.LoadVerified();
            var streams=prefab.GetComponentsInChildren<MapStreamController>();
            if(streams.Length!=2 || streams.Sum(s=>s.chunks.Length)!=manifest.forestChunks+manifest.railChunks)
                throw new InvalidOperationException("环境的铁路/植被分块引用不完整。");
            foreach(var appearance in presentation.world.settings.siteAppearances)
                if(!data.Layout.ReservedFootprint(appearance.centerCell).OrderBy(id=>id).SequenceEqual(appearance.reservedCells.OrderBy(id=>id)))
                    throw new InvalidOperationException("环境世界没有共享城镇最终预留格。");
            foreach(var stream in streams)foreach(var chunk in stream.chunks)
            {
                // References have been checked (and stale imports retried) before accessing chunks.
                string path=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile);
                if(!File.Exists(path))throw new FileNotFoundException("环境分块文件缺失",path);
            }
            return "PASS: persistent environment, local town world, shared reserved footprint, final rail and forest references.\n"+
                "No runtime train, bridge supports, full rendered world performance or journey acceptance yet.\n"+JsonUtility.ToJson(manifest,true);
        }

        public static void BuildAndVerify()
        {
            const string evidence="Library/P1EnvironmentEvidence";Directory.CreateDirectory(evidence);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent validation project.");
                if(!File.Exists(ScenePath))Build();
                string report=VerifyExisting();File.WriteAllText(evidence+"/verified.txt",report);EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(evidence+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }

        // Explicit repair for locally generated scenes saved before nested-prefab observer overrides were recorded.
        public static void RepairObserverBindings()
        {
            VerifyExisting();EditorSceneManager.OpenScene(ScenePath);
            var camera=Camera.main;var focus=GameObject.Find("P1 Environment Focus").transform;
            foreach(var stream in Object.FindObjectsOfType<MapStreamController>())
            {
                stream.detail.observers=new[]{camera};stream.detail.detailFoci=new[]{focus};
                PrefabUtility.RecordPrefabInstancePropertyModifications(stream.detail);
            }
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            EditorSceneManager.OpenScene(ScenePath);
            if(Object.FindObjectsOfType<MapStreamController>().Any(s=>s.detail.observers.Length!=1 || !s.detail.observers[0] || s.detail.detailFoci.Length!=1 || !s.detail.detailFoci[0]))
                throw new InvalidOperationException("Saved environment lost observer/focus references.");
        }
    }
}
