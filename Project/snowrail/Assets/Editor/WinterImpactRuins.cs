using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterImpactRuins
    {
        public const string Art = "Assets/Art/WinterImpactRuins";
        public const string Id = "p1-city-impact-ruins";
        const string Main = "Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        static string Output => Path.GetFullPath("../../美术/主项目集成-2026-11-13/impact-ruins");
        [Serializable] public sealed class Site { public int cell; public Vector3 position; public float cityDistance, relief; public int[] footprint; }
        internal static PcgWorldPresentation Recipe => AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        static void RequireScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (Application.isPlaying || EditorSceneManager.sceneCount != 1 || scene.isDirty || scene.path != Main)
                throw new InvalidOperationException("请在干净、已保存的正常沙盘编辑状态使用。");
        }
        static MapProtectedSurface Surface(out MapData map)
        {
            var p = Recipe; map = p.world.LoadMapData(); var rail = p.world.LoadFinalRail(map);
            var stations = p.world.LoadStations(map, rail);
            var landscape = p.landscape.Read(map, p.world.mapSource.Revision, rail.File.pHash, stations.SourceHash);
            var surface = new MapProtectedSurface(map, p.sharedSurface, landscape.Delta);
            PcgPlacePreparation.Apply(p.places, p.world, map, surface, rail.File.pHash, stations.SourceHash, p.landscape);
            PcgBranchPreparation.Apply(p.branches, p.world, map, rail, p.landscape);
            return surface;
        }
        [MenuItem("Snowrail/聚落与沿线/寻找城市旁旧弹坑落点")]
        public static void Scout()
        {
            RequireScene(); Directory.CreateDirectory(Output);
            try
            {
                var surface = Surface(out var map); var p = Recipe;
                var city = p.places.bindings.Single(b => b.placeId.Contains("city")).appearance;
                var trees = new List<Vector3>();
                foreach (var chunk in Object.FindObjectsOfType<MapStreamChunk>().Where(c => c.forestInstances))
                {
                    if (chunk.WorldBounds.SqrDistance(city.position + p.world.mapSource.RootOffset) > 340 * 340) continue;
                    var data = MapForestFile.Read(Application.streamingAssetsPath + "/WildernessChunks/" + chunk.relativeFile, 48L << 20, chunk.forestInstances.revision);
                    trees.AddRange(data.trees.Select(t => t.position));
                }
                var options = new List<Site>();
                // The whole exterior fits in this box: crater on the west, silo and bunker on the east.
                foreach (int distance in new[] { 110, 135, 160, 190, 220, 250 })
                for (int angle = 0; angle < 360; angle += 10)
                {
                    var desired = city.position + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), 0, Mathf.Cos(angle * Mathf.Deg2Rad)) * distance;
                    if (desired.x < 55 || desired.z < 42 || desired.x > (map.Cols - 1) * map.CellW - 55 || desired.z > (map.Rows - 1) * 1.5f - 42) continue;
                    var c = SettlementCompositionBaker.CellAt(map, desired.x, desired.z);
                    var box = new Bounds(new Vector3(c.X + 8, 0, c.Z), new Vector3(88, 2, 74));
                    var ids = PcgFootprintCells.Cover(map, new[] { box }, Array.Empty<int>());
                    if (ids.Length == 0 || ids.Any(id => map.Cells[id].HasWater || map.Cells[id].IsLake || map.Layout.IsSettlementCell(id) || map.Placement.Blocks(map.Cells[id].X, map.Cells[id].Z, false))) continue;
                    if (trees.Any(t => t.x > box.min.x - 4 && t.x < box.max.x + 4 && t.z > box.min.z - 4 && t.z < box.max.z + 4)) continue;
                    var heights = ids.Select(id => { var q = map.Cells[id]; return SettlementCompositionBaker.Height(map, q.X, q.Z, surface); }).ToArray();
                    float relief = heights.Max() - heights.Min(); if (relief > 1.8f) continue;
                    options.Add(new Site { cell = c.Index, position = new Vector3(c.X, heights.Max(), c.Z), cityDistance = distance, relief = relief, footprint = ids });
                }
                var best = options.OrderBy(s => s.relief * 40 + Mathf.Abs(s.cityDistance - 160)).FirstOrDefault();
                if (best == null) throw new InvalidOperationException("城市周边没有同时避开现有树林、水域、地点及铁路的完整遗址落点。");
                File.WriteAllText(Output + "/site.json", JsonUtility.ToJson(best, true));
                File.WriteAllText(Output + "/scout.txt", $"City {city.centerCell} {city.position}; candidates {options.Count}; selected {best.cell}; distance {best.cityDistance}; relief {best.relief}. No source or scene mutation.");
            }
            catch (Exception e) { File.WriteAllText(Output + "/failure.txt", e.ToString()); throw; }
        }

        [MenuItem("Snowrail/聚落与沿线/接入城市旁旧弹坑遗址")]
        public static void Install()
        {
            RequireScene(); Directory.CreateDirectory(Output);
            string original=EditorSceneManager.GetActiveScene().path;
            try
            {
                var site=JsonUtility.FromJson<Site>(File.ReadAllText(Output+"/site.json"));
                var p=Recipe;
                var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Art+"/Appearance.asset");
                if(!appearance)
                {
                    if(Directory.Exists(Art))throw new IOException("遗址目录已存在但配置不完整，请保留现场。");
                    Directory.CreateDirectory(Art);AssetDatabase.Refresh();
                    var model=WinterImpactRuinModels.Create(Art);
                    try
                    {
                        appearance=ScriptableObject.CreateInstance<PcgSiteAppearance>();
                        appearance.centerCell=site.cell;appearance.position=site.position;appearance.reservedCells=site.footprint;
                        appearance.prefab=PrefabUtility.SaveAsPrefabAsset(model,Art+"/ImpactRuins.prefab");
                        var bounds=PcgLandmarkPlacement.PrefabBounds(appearance.prefab);bounds.center+=site.position;
                        appearance.zones=new[]{new PcgSiteZone{purpose="旧弹坑与军事遗址外观，无污染机制",bounds=bounds}};
                        AssetDatabase.CreateAsset(appearance,Art+"/Appearance.asset");
                    }
                    finally { Object.DestroyImmediate(model); }
                }
                WinterCraterPerimeter.AttachToSource();
                var profile=AssetDatabase.LoadAssetAtPath<PcgLandmarkProfile>(Art+"/Landmarks.asset");
                if(!profile)
                {
                    if(!p.landmarks)throw new InvalidDataException("当前世界必须明确绑定原有景观配置。");
                    profile=Object.Instantiate(p.landmarks);
                    profile.landmarks=profile.landmarks.Concat(new[]{new PcgLandmarkRequest{id=Id,prefab=appearance.prefab,fixedAppearance=appearance}}).ToArray();
                    AssetDatabase.CreateAsset(profile,Art+"/Landmarks.asset");
                }
                profile.landmarks.Single(x=>x.id==Id).prefab=appearance.prefab;
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
                var surface=Surface(out var map);var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                var planned=PcgLandmarkPlacement.Plan(map,p,profile,rail,landscape,surface);
                var placed=planned.Single(x=>x.id==Id);
                File.WriteAllText(Output+"/placement-verified.json",JsonUtility.ToJson(placed,true));
                string presentationPath=AssetDatabase.GetAssetPath(p);
                if(!File.Exists(Output+"/Presentation-before.asset"))File.Copy(presentationPath,Output+"/Presentation-before.asset");
                p.landmarks=profile;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
                var notes=new List<string>();
                foreach(string file in new[]{"G1cSnowJourney.unity","G1cClassroomDemo.unity","G1cExplorationJourney.unity","GrainDelivery.unity"})
                {
                    string path="Assets/LocalWinterFoodWorldV01/"+file;
                    if(!File.Exists(Output+"/before-"+file))File.Copy(path,Output+"/before-"+file);
                    var scene=EditorSceneManager.OpenScene(path);PcgSavedWorldScene.Verify(scene);
                    var layer=Object.FindObjectsOfType<PcgLandmarkLayer>().Single();
                    if(!layer.transform.Find(Id))
                    {
                        var go=(GameObject)PrefabUtility.InstantiatePrefab(appearance.prefab,layer.transform);
                        go.name=Id;go.transform.localPosition=placed.position;go.transform.localRotation=Quaternion.identity;
                    }
                    layer.transform.Find(Id).localPosition=placed.position;
                    layer.profile=profile;EditorUtility.SetDirty(layer);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("遗址场景保存失败。");
                    scene=EditorSceneManager.OpenScene(path);notes.Add(file+": "+PcgSavedWorldScene.Verify(scene));
                    var saved=Object.FindObjectsOfType<PcgLandmarkLayer>().Single();
                    if(saved.profile!=profile||saved.transform.Cast<Transform>().Count(t=>t.name==Id)!=1)
                        throw new InvalidDataException("保存重开后遗址来源或数量不符。");
                }
                EditorSceneManager.OpenScene(original);Pictures();
                File.WriteAllLines(Output+"/installed.txt",notes.Concat(new[]{
                    "Original production placement planner validates the fixed footprint against shared surface, water, reserved places/rail and freshly derived forest. Source presentation references the same recipe and prefab as four saved scenes.",
                    "Exterior crater uses a raised broken rim over a sealed shallow bowl; no change to authoritative terrain heights. No mushroom cloud, contamination simulation, resource invalidation, weapon behavior or underground interior."}));
            }
            catch(Exception e){File.WriteAllText(Output+"/failure.txt",e.ToString());throw;}
            finally{if(EditorSceneManager.GetActiveScene().path!=original)EditorSceneManager.OpenScene(original);}
        }

        [MenuItem("Snowrail/聚落与沿线/查看城市旁旧弹坑遗址")]
        public static void Pictures()
        {
            RequireScene();Directory.CreateDirectory(Output);
            var layer=Object.FindObjectsOfType<PcgLandmarkLayer>().Single();var model=layer.transform.Find(Id);
            if(!model)throw new InvalidDataException("当前地图尚未接入遗址。");
            var root=new GameObject("临时遗址外观相机"){hideFlags=HideFlags.HideAndDontSave};
            string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output);
                var camera=root.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();var at=model.position;
                WinterTeamViews.Close(camera,chunks,"crater-and-silo",at+new Vector3(75,63,-78),at+new Vector3(7,0,0),55);
                WinterTeamViews.Close(camera,chunks,"silo-detail",at+new Vector3(58,18,-19),at+new Vector3(39,0,0),58);
                var city=Recipe.places.bindings.Single(b=>b.placeId.Contains("city")).appearance.position+Recipe.world.mapSource.RootOffset;
                var midpoint=(at+city)*.5f;var direction=city-at;direction.y=0;
                var side=Vector3.Cross(Vector3.up,direction.normalized);
                WinterTeamViews.Close(camera,chunks,"city-and-crater",midpoint+side*170+Vector3.up*150,midpoint,58);
            }finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(root);}
        }

        [MenuItem("Snowrail/聚落与沿线/更新旧弹坑遗址外观")]
        public static void RefreshModels()
        {
            RequireScene();
            var a=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Art+"/Appearance.asset");
            if(!a||!a.prefab)throw new InvalidDataException("请先安装遗址。");
            foreach(string name in new[]{"Crater.asset","MilitaryRemains.asset","ImpactRuins.prefab","Appearance.asset"})
                if(!File.Exists(Output+"/initial-"+name))File.Copy(Art+"/"+name,Output+"/initial-"+name);
            var site=JsonUtility.FromJson<Site>(File.ReadAllText(Output+"/site.json"));
            var root=WinterImpactRuinModels.Create(Art);
            if(!PrefabUtility.SaveAsPrefabAsset(root,Art+"/ImpactRuins.prefab"))throw new IOException("遗址模型保存失败。");
            Object.DestroyImmediate(root);
            a.centerCell=site.cell;a.position=site.position;a.reservedCells=site.footprint;
            var b=PcgLandmarkPlacement.PrefabBounds(a.prefab);b.center+=site.position;
            a.zones=new[]{new PcgSiteZone{purpose="旧弹坑与军事遗址外观，无污染机制",bounds=b}};
            EditorUtility.SetDirty(a);
            var profile=AssetDatabase.LoadAssetAtPath<PcgLandmarkProfile>(Art+"/Landmarks.asset");
            profile.landmarks.Single(x=>x.id==Id).prefab=a.prefab;EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Main);Install();
        }
    }
}
