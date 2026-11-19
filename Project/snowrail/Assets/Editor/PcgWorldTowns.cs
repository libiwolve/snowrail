using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Persists verified town geometry and its placement contract in a local world recipe, preserving source settings.</summary>
    public static class PcgWorldTowns
    {
        public const string Folder = "Assets/LocalP1World/Towns";
        public const string WorldPath = Folder + "/World.asset";
        [Serializable] sealed class Manifest
        {
            public string terrainRevision, pHash, stationHash, presentationHash;
            public int[] sites;
        }

        [MenuItem("Snowrail/沙盘表现/P1 长途地图/生成或校验本地城镇资产")]
        public static void BuildSelected()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请在编辑状态生成本地城镇资产。");
            PcgP1TownAssets.Ensure();
            var profile = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
            var world = BuildLocal(profile, out string report);
            Selection.activeObject = world; Debug.Log(report);
        }

        public static PcgWorldRecipe BuildLocal(PcgWorldPresentation presentation, out string report)
        {
            report = "";
            if (!presentation || !presentation.world || !presentation.stationPlatform || !presentation.townSiting ||
                presentation.settlements == null || presentation.settlements.Length == 0)
                throw new InvalidOperationException("城镇生成需要完整世界、平台、落位配置和聚落清单。");
            var world = presentation.world;
            var data = world.LoadMapData();
            var rail = world.LoadFinalRail(data); var stations = world.LoadStations(data, rail);
            string dependency = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(presentation)).ToString();
            if (Directory.Exists(Folder)) return ReadExisting(presentation, rail, stations, dependency, out report);
            // Do not create output folders until every town has passed actual geometry and train-envelope checks.
            var prepared = new List<SettlementSiting.Result>();
            var text = new StringBuilder("Verified final curves/stations; source world/settings unchanged.\n");
            try
            {
                foreach (var request in presentation.settlements)
                {
                    if (!request) throw new InvalidOperationException("聚落清单含空配置。");
                    var matches = stations.Stations.Where(s => s.CenterCell == request.siteId).ToArray();
                    if (matches.Length != 1) throw new InvalidOperationException("当前城镇入口需要明确的一处站区：" + request.siteId);
                    var station = matches[0]; var curve = rail.Find(station.PathId);
                    if (Mathf.Abs(station.PlatformSurfaceAboveRail - presentation.stationPlatform.FloorAboveRail) > .001f)
                        throw new InvalidOperationException("站区表与站台配置高度不同，请同步权威站区数据和实际车厢配置。");
                    var points = new Vector3[curve.p.Length/3];
                    for (int i=0;i<points.Length;i++) points[i]=new Vector3(curve.p[3*i],curve.p[3*i+1],curve.p[3*i+2])-rail.RootOffset;
                    var spline = new TrainRailSpline(points,curve.step,1,0,0,0);
                    var cars = presentation.stationPlatform.train;
                    float middle=station.StopS-(cars.carCount-1)*cars.carSpacing*.5f;
                    var anchor=spline.PositionAt(spline.Clamp(middle));
                    var direction=spline.PositionAt(spline.Clamp(middle+.5f))-spline.PositionAt(spline.Clamp(middle-.5f));
                    var platform=new PcgStationPlatformBuilder.Site { spline=spline,start=station.PlatformStartS,end=station.PlatformEndS,
                        railTopOffset=rail.RailTopOffset,profile=presentation.stationPlatform };
                    var result=SettlementSiting.Fit(request,data,presentation.townSiting,anchor,direction,platform);
                    prepared.Add(result);
                    text.AppendLine("Site="+request.siteId+"; attempts="+result.attempts+"; "+PcgStationPlatformValidation.Check(result.platform,platform,station.StopS));
                }
                Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
                var appearances = prepared.Select(result => PersistTown(result,data)).ToArray();
                var settings=Object.Instantiate(world.settings); settings.name="LocalP1TownSettings";
                var siteIds=new HashSet<int>(appearances.Select(a=>a.centerCell));
                settings.siteAppearances=(world.settings.siteAppearances ?? new PcgSiteAppearance[0]).Where(a=>a&&!siteIds.Contains(a.centerCell)).Concat(appearances).ToArray();
                AssetDatabase.CreateAsset(settings,Folder+"/Settings.asset");
                var local=Object.Instantiate(world); local.name="LocalP1TownWorld"; local.settings=settings;
                AssetDatabase.CreateAsset(local,WorldPath); AssetDatabase.SaveAssets();
                // Restore the final-curve mask after rebuilding the layout; no consumer sees the grid-path mask.
                PcgLayoutPreparation.Apply(data,settings); local.LoadFinalRail(data);
                VerifyPersisted(data,appearances);
                var manifest=new Manifest { terrainRevision=world.mapSource.Revision,pHash=rail.File.pHash,
                    stationHash=stations.SourceHash,
                    presentationHash=dependency,sites=settings.siteAppearances.Select(a=>a.centerCell).OrderBy(id=>id).ToArray() };
                File.WriteAllText(Folder+"/manifest.json",JsonUtility.ToJson(manifest,true));
                text.AppendLine("PASS: persisted meshes/prefabs and appearance reservations; local settings only; shared layout/placement updated.");
                report=text.ToString(); File.WriteAllText(Folder+"/build-report.txt",report); AssetDatabase.Refresh(); return local;
            }
            finally { foreach(var result in prepared) result.Dispose(); }
        }

        static PcgSiteAppearance PersistTown(SettlementSiting.Result result, MapData map)
        {
            string folder=Folder+"/Town"+result.request.siteId; Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            var cloned=new Dictionary<Mesh,Mesh>(); int number=0;
            foreach(var filter in result.built.root.GetComponentsInChildren<MeshFilter>())
            {
                var source=filter.sharedMesh;
                if (!source) throw new InvalidOperationException("城镇缺少网格。");
                if (EditorUtility.IsPersistent(source)) continue;
                if (!cloned.TryGetValue(source,out var saved))
                {
                    saved=Object.Instantiate(source); saved.name="Mesh"+(number++).ToString("D3");
                    AssetDatabase.CreateAsset(saved,folder+"/"+saved.name+".asset"); cloned.Add(source,saved);
                }
                filter.sharedMesh=saved;
            }
            var origin=result.built.root.transform.position;
            var appearance=ScriptableObject.CreateInstance<PcgSiteAppearance>(); appearance.name="Town"+result.request.siteId+"Appearance";
            appearance.centerCell=result.request.siteId; appearance.position=origin;
            appearance.zones=result.built.footprints.Select((b,i)=>new PcgSiteZone { purpose="Town/platform/access "+i,bounds=b }).ToArray();
            appearance.reservedCells=PcgFootprintCells.Cover(map,result.built.footprints,map.Layout.Footprint(result.request.siteId));
            appearance.treeTransitionWidth=result.request.dressing ? result.request.dressing.treeTransitionWidth : 0;
            appearance.treeEdgeDensity=result.request.dressing ? result.request.dressing.treeEdgeDensity : .15f;
            result.built.root.transform.position=Vector3.zero;
            try { appearance.prefab=PrefabUtility.SaveAsPrefabAsset(result.built.root,folder+"/Town.prefab"); }
            finally { result.built.root.transform.position=origin; }
            AssetDatabase.CreateAsset(appearance,folder+"/Appearance.asset");
            var recipe=Object.Instantiate(result.recipe); recipe.name="ResolvedComposition"; AssetDatabase.CreateAsset(recipe,folder+"/Composition.asset");
            var request=Object.Instantiate(result.request); request.name="ResolvedRequest"; AssetDatabase.CreateAsset(request,folder+"/Request.asset");
            return appearance;
        }

        static PcgWorldRecipe ReadExisting(PcgWorldPresentation presentation, RailCurveSource rail, PcgStationTable stations, string dependency, out string report)
        {
            string path=Folder+"/manifest.json";
            if (!File.Exists(path)) throw new InvalidOperationException("本地城镇缓存不完整；请保留诊断内容，备份后再重生成。");
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
            if (manifest==null || manifest.terrainRevision!=presentation.world.mapSource.Revision || manifest.pHash!=rail.File.pHash || manifest.stationHash!=stations.SourceHash || manifest.presentationHash!=dependency)
                throw new InvalidOperationException("本地城镇对应的地形/线路/站区/表现配方已改变或缺少来源记录；需备份后显式重生成，不能悄悄复用。");
            var local=AssetDatabase.LoadAssetAtPath<PcgWorldRecipe>(WorldPath);
            if (!local || !local.settings) throw new InvalidOperationException("本地城镇世界配方丢失。");
            var data=local.LoadMapData(); var final=local.LoadFinalRail(data); local.LoadStations(data,final);
            var appearances=local.settings.siteAppearances;
            if (!manifest.sites.SequenceEqual(appearances.Select(a=>a.centerCell).OrderBy(id=>id))) throw new InvalidOperationException("本地城镇清单已改变。");
            VerifyPersisted(data,appearances); report="PASS: existing local town assets retained and revalidated; no regeneration."; return local;
        }

        static void VerifyPersisted(MapData map, PcgSiteAppearance[] appearances)
        {
            foreach(var appearance in appearances)
            {
                if (!appearance || !appearance.prefab || !map.Layout.ReservedFootprint(appearance.centerCell).OrderBy(id=>id).SequenceEqual(appearance.reservedCells.OrderBy(id=>id)))
                    throw new InvalidOperationException("持久聚落与共享预留查询不同。");
                if (appearance.reservedCells.Any(id=>!map.Layout.IsReservedCell(id))) throw new InvalidOperationException("共享预留格遗漏。");
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(appearance.prefab);
                try
                {
                    instance.transform.SetPositionAndRotation(appearance.position,Quaternion.Euler(appearance.rotation));
                    foreach(var filter in instance.GetComponentsInChildren<MeshFilter>())
                        if (!filter.sharedMesh || !EditorUtility.IsPersistent(filter.sharedMesh)) throw new InvalidOperationException("持久Prefab仍引用临时网格。");
                    foreach(var renderer in instance.GetComponentsInChildren<Renderer>())
                        if (renderer.sharedMaterials.Any(m=>!m || !EditorUtility.IsPersistent(m))) throw new InvalidOperationException("持久Prefab引用缺失或临时材质。");
                }
                finally { Object.DestroyImmediate(instance); }
            }
        }

        public static void BuildAndVerify()
        {
            const string output="Library/P1TownBuildEvidence"; Directory.CreateDirectory(output);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Use the independent validation project.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                PcgP1TownAssets.Ensure();
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                BuildLocal(profile,out string report); BuildLocal(profile,out string reuse);
                File.WriteAllText(output+"/verified.txt",report+"\n"+reuse+"\nNot full-world/real-time train acceptance."); EditorApplication.Exit(0);
            }
            catch(Exception error) { File.WriteAllText(output+"/verified.txt","FAIL\n"+error); EditorApplication.Exit(1); }
        }
    }
}
