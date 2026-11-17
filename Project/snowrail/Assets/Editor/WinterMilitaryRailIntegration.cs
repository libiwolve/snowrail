using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterMilitaryRailIntegration
    {
        const string Art="Assets/Art/WinterMilitaryRailConnection";
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/military-rail-connection");
        static PcgWorldPresentation World=>AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        static MapProtectedSurface Prepare(PcgWorldPresentation p,out RailCurveSource rail)
        {
            var map=p.world.LoadMapData();rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
            var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(p.places,p.world,map,surface,rail.File.pHash,stations.SourceHash,p.landscape);
            PcgBranchPreparation.Apply(p.branches,p.world,map,rail,p.landscape);return surface;
        }
        static void RequireScene()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!=Main||EditorSceneManager.sceneCount!=1)
                throw new InvalidOperationException("请在单个已保存主沙盘的编辑状态接入军事支线。");
        }

        [MenuItem("Snowrail/聚落与沿线/生成已规划军事支线源外观")]
        public static void CreateSource()
        {
            RequireScene();var world=World;
            string parent=Path.GetFullPath("../../美术/主项目集成-2026-11-13/military-rail-route");
            string latest=Directory.GetDirectories(parent).OrderBy(v=>v,StringComparer.Ordinal).Last();
            string route=latest+"/route-proposal.json";
            if(!File.Exists(route))throw new InvalidOperationException("最近一次规划尚无成功路线，不复用旧候选："+latest);
            var document=JsonUtility.FromJson<PcgAbandonedRailDocument>(File.ReadAllText(route));
            var surface=Prepare(world,out var rail);
            if(document.terrainRevision!=world.world.mapSource.Revision||document.curvePointsHash!=rail.File.pHash||
                document.landscapeFingerprint!=world.landscape.ContentFingerprint)
                throw new InvalidDataException("规划后地形/曲线已变化，停止接入。");
            var profile=AssetDatabase.LoadAssetAtPath<PcgAbandonedRailProfile>(Art+"/Profile.asset");
            if(!profile)
            {
                var appearance=WinterMilitaryRailModels.Build(document.worldPoints,document.rootOffset,document.railTopOffset,world,surface,Art+"/Model",document.bridgeSpans);
                File.Copy(route,Art+"/Route.json",false);AssetDatabase.ImportAsset(Art+"/Route.json",ImportAssetOptions.ForceSynchronousImport);
                profile=ScriptableObject.CreateInstance<PcgAbandonedRailProfile>();profile.name="废弃军事支线";
                profile.routeDocument=AssetDatabase.LoadAssetAtPath<TextAsset>(Art+"/Route.json");
                profile.expectedRouteSha256=PcgPlaceSource.Hash(profile.routeDocument.bytes);
                profile.appearance=appearance;
                profile.railSurface=AssetDatabase.LoadAssetAtPath<PcgRailSurfaceProfile>(Art+"/Model/RailSurface.asset");
                profile.Read();AssetDatabase.CreateAsset(profile,Art+"/Profile.asset");AssetDatabase.SaveAssets();
            }
            else if(PcgPlaceSource.Hash(File.ReadAllBytes(route))!=profile.expectedRouteSha256)
                throw new InvalidOperationException("保留已有军事支线，最新候选与当前源不同。");
            var prior=world.abandonedRails??Array.Empty<PcgAbandonedRailProfile>();
            if(!prior.Contains(profile))
            {
                Directory.CreateDirectory(Output+"/backup");
                string path=AssetDatabase.GetAssetPath(world);
                File.Copy(path,Output+"/backup/Presentation-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".asset");
                world.abandonedRails=prior.Concat(new[]{profile}).ToArray();
                try{PcgAbandonedRailBuilder.Validate(world,rail);}
                catch{world.abandonedRails=prior;throw;}
                EditorUtility.SetDirty(world);AssetDatabase.SaveAssetIfDirty(world);
            }
            PcgAbandonedRailBuilder.Validate(world,rail);
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output+"/source.txt","Source="+Art+"/Profile.asset\nRoute="+profile.expectedRouteSha256+"\nLength="+document.lengthMeters+"\nJunction="+document.junction.pathId+" @ "+document.junction.sArc+"\nActual connected exterior; no new operational route.\n");
            Debug.Log("军事支线源已生成并接入主表现配方："+profile.expectedRouteSha256);
        }

        [MenuItem("Snowrail/聚落与沿线/接入主线至弹坑军事支线（既有八场景）")]
        public static void ApplyScenes()
        {
            RequireScene();var p=World;var surface=Prepare(p,out var rail);PcgAbandonedRailBuilder.Validate(p,rail);
            if(p.abandonedRails==null||p.abandonedRails.Length==0)throw new InvalidOperationException("尚无实际军事支线源。");
            var profilePaths=p.abandonedRails.Select(AssetDatabase.GetAssetPath).ToArray();
            string[] paths=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}
                .SelectMany(f=>new[]{"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"}.Select(s=>f+"/"+s+".unity")).ToArray();
            string backup=Output+"/scene-backups/"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);
            string Name(string path)=>Path.GetFileName(Path.GetDirectoryName(path))+"_"+Path.GetFileName(path);
            foreach(var path in paths)File.Copy(path,backup+"/"+Name(path));
            var saved=new List<string>();var receipt=new List<string>();
            try
            {
                foreach(var path in paths)
                {
                    var scene=EditorSceneManager.OpenScene(path);var roots=scene.GetRootGameObjects();
                    // Opening a scene unloads assets held only by the editor call stack.
                    // Resolve the saved recipe again before using its new scenery dependencies.
                    p=World;
                    p.abandonedRails=profilePaths.Select(AssetDatabase.LoadAssetAtPath<PcgAbandonedRailProfile>).ToArray();
                    var boot=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                    if(boot.world!=p.world||boot.expectedPlaceFingerprint!=p.places.ContentFingerprint||
                        boot.expectedLandscapeFingerprint!=p.landscape.ContentFingerprint||boot.expectedCurveHash!=rail.File.pHash)
                        throw new InvalidDataException("场景地形或地点版本与军用线来源不同："+path);
                    var root=roots.Single(r=>r.name=="白雪长途世界").transform;
                    if(Vector3.Distance(root.position,rail.RootOffset)>.001f||root.rotation!=Quaternion.identity||root.lossyScale!=Vector3.one)
                        throw new InvalidDataException("地图根坐标已改变。");
                    string family=Path.GetFileName(Path.GetDirectoryName(path));
                    int removed=PcgAbandonedRailBuilder.BuildInto(root,p,surface,rail,Path.GetDirectoryName(path).Replace('\\','/')+"/MilitaryRailForest",family+"/MilitaryRailForest");
                    EditorSceneManager.MarkSceneDirty(scene);saved.Add(path);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("军事支线场景保存失败："+path);
                    receipt.Add(path+": connected exterior added; trees removed="+removed+"; active train routes unchanged.");
                }
                File.WriteAllLines(backup+"/applied.txt",receipt);
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                foreach(var path in saved){File.Copy(backup+"/"+Name(path),path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);}
                throw;
            }
            finally{EditorSceneManager.OpenScene(Main);}
            Debug.Log("军事遗址支线已接入现役沙盘："+backup);
        }

        [MenuItem("Snowrail/聚落与沿线/查看军事支线实际接岔与终点")]
        public static void Capture()
        {
            RequireScene();var p=World;var profile=p.abandonedRails.Single(a=>a&&a.enabled&&AssetDatabase.GetAssetPath(a)==Art+"/Profile.asset");var d=profile.Read();
            if(!Object.FindObjectsOfType<PcgAbandonedRailLayer>().Any(l=>l.profile==profile&&l.routeSha256==profile.expectedRouteSha256))
                throw new InvalidOperationException("当前场景尚未接入军事支线。");
            var go=new GameObject("临时军事支线取景"){hideFlags=HideFlags.HideAndDontSave};
            string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            string folder=Output+"/views";Directory.CreateDirectory(folder);
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",folder);
                var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                var junction=d.junction.world;var direction=d.junction.tangent;direction.y=0;direction.Normalize();
                var side=Vector3.Cross(Vector3.up,direction);
                WinterTeamViews.Close(camera,chunks,"junction",junction-direction*22+side*20+Vector3.up*30,junction+direction*12,58);
                WinterTeamViews.Close(camera,chunks,"ruins-approach",d.endpoint.world+new Vector3(48,31,-24),d.endpoint.world+new Vector3(-16,0,0),58);
                var bounds=new Bounds(d.worldPoints[0],Vector3.zero);foreach(var point in d.worldPoints)bounds.Encapsulate(point);
                float span=Mathf.Max(bounds.size.x,bounds.size.z);
                WinterTeamViews.Close(camera,chunks,"route",bounds.center+new Vector3(span*.25f,span*.90f,-span*.52f),bounds.center,60);
                File.WriteAllText(folder+"/capture.txt",Main+"; actual saved military branch and junction. Route="+profile.expectedRouteSha256);
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);}
        }
    }
}
