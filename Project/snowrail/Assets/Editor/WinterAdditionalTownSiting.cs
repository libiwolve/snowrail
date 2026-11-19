using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Fits two additional town sources to the current saved sandbox. Does not publish
    /// places, change rails, register occupancy or modify the saved scene/forest.</summary>
    public static class WinterAdditionalTownSiting
    {
        const string Main = "Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        const string Folder = "Assets/Art/WinterAdditionalTowns";
        const float Separation = 220f;
        static readonly string[] Keys = { "Timber", "Supply" };
        static string Site(string key) => Folder + "/" + key + "/Site";

        [MenuItem("Snowrail/聚落/选址并逐幢烘焙林业镇与补给镇")]
        public static void FitAll()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != Main || scene.isDirty ||
                SceneManager.sceneCount != 1 || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("请在单个已保存的正常主沙盘编辑场景选址。");
            var p = Need<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            if (!p.world || !p.sharedSurface || !p.landscape || !p.places || !p.vegetation)
                throw new InvalidDataException("缺少现役地图、共享地表、地点或森林配置。");
            // Validate both inputs before fitting either; never edit the unsited templates.
            foreach (string key in Keys)
            {
                var composition = Need<SettlementComposition>(Folder + "/" + key + "/Composition.asset");
                var definition = Need<SettlementDefinition>(Folder + "/" + key + "/Definition.asset");
                definition.Validate();
                if (composition.centerCell != -1 || definition.scale != SettlementScale.Town)
                    throw new InvalidDataException(key + " 必须是 centerCell=-1 的未选址城镇模板。");
            }
            var existing = Keys.ToDictionary(key => key, Existing);
            if (existing.Values.All(a => a)) { Debug.Log("两镇已有完整选址资产，保留既有结果。"); return; }
            var transforms = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            var boot = transforms.Select(t => t.GetComponent<PcgWorldBootstrap>()).Where(b => b).Single();
            if (boot.world != p.world || boot.places != p.places || boot.expectedPlaceFingerprint != p.places.ContentFingerprint ||
                boot.expectedLandscapeFingerprint != p.landscape.ContentFingerprint || boot.surfaceProfile != p.sharedSurface ||
                boot.expectedBranchFingerprint != PcgBranchPreparation.ContentFingerprint(p.branches))
                throw new InvalidDataException("主场景尚未接入现役地点或地表版本，停止选址。");
            var map = p.world.LoadMapData(); var rail = p.world.LoadFinalRail(map); var stations = p.world.LoadStations(map, rail);
            if (boot.expectedTerrainRevision != p.world.mapSource.Revision || boot.expectedCurveHash != rail.File.pHash || boot.expectedStationHash != stations.SourceHash)
                throw new InvalidDataException("主场景地图、线路或站表与源不一致。");
            var landscape = p.landscape.Read(map, p.world.mapSource.Revision, rail.File.pHash, stations.SourceHash);
            var surface = new MapProtectedSurface(map, p.sharedSurface, landscape.Delta);
            PcgPlacePreparation.Apply(p.places, p.world, map, surface, rail.File.pHash, stations.SourceHash, p.landscape);
            PcgBranchPreparation.Apply(p.branches, p.world, map, rail, p.landscape);
            var keep = map.Layout.Appearances.Select(a => Flat(a.position)).ToList();
            keep.AddRange(map.Layout.Settlements.centers.Select(c => At(map.Cells[c.i])));
            var occupied = map.Layout.Appearances.SelectMany(a => a.zones.Select(z => z.bounds)).ToList();
            var appearances = map.Layout.Appearances.ToList();
            foreach (var layer in transforms.Select(t => t.GetComponent<PcgSettlementExteriorLayer>()).Where(l => l))
                foreach (var a in layer.appearances.Where(a => a))
                { appearances.Add(a); keep.Add(Flat(a.position)); occupied.AddRange(a.zones.Select(z => z.bounds)); }
            foreach (var t in transforms.Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)))
            {
                var prefab = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (appearances.Any(a => a.prefab == prefab)) keep.Add(Flat(t.position - rail.RootOffset));
                if (PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject) != t.gameObject ||
                    t.GetComponentInParent<PcgSandtableBase>() || t.name == PcgFrozenLakeBuilder.RootName) continue;
                // Combined lakes and scattered scenic prefab roots span empty areas; inspect actual pieces.
                foreach (var renderer in t.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled || renderer.GetComponentInParent<MapStreamChunk>() || renderer.GetComponentInParent<PcgSandtableBase>()) continue;
                    var bounds = renderer.bounds; bounds.center -= rail.RootOffset; occupied.Add(bounds);
                }
            }
            var landmarks = transforms.Select(t => t.GetComponent<PcgLandmarkLayer>()).Where(l => l).ToArray();
            if (landmarks.Length != 1 || landmarks[0].terrainRevision != p.world.mapSource.Revision || landmarks[0].curveHash != rail.File.pHash)
                throw new InvalidDataException("实际地标层未绑定现役世界。");
            foreach (Transform t in landmarks[0].transform) keep.Add(Flat(t.position - rail.RootOffset));
            var cascades = AssetDatabase.LoadAssetAtPath<PcgFrozenCascadeProfile>(PcgFrozenCascadeAssets.ProfilePath);
            if (cascades) foreach (var cascade in cascades.sites) keep.Add(At(map.Cells[cascade.upstreamCell]));
            foreach (var a in existing.Values.Where(a => a)) { keep.Add(Flat(a.position)); occupied.AddRange(a.zones.Select(z => z.bounds)); }
            var evidence = new SavedForest(transforms.Select(t => t.GetComponent<MapStreamChunk>()).Where(c => c && c.forestInstances).ToArray(), rail.RootOffset);
            var report = new List<string>();
            foreach (string key in Keys)
            {
                if (existing[key]) { report.Add(key + ": retained existing fitted source."); continue; }
                var result = Fit(key, p, map, surface, keep, occupied, evidence, rail.File.pHash, out string reason);
                if (result)
                {
                    keep.Add(Flat(result.position)); occupied.AddRange(result.zones.Select(z => z.bounds));
                    report.Add(key + ": fitted cell " + result.centerCell);
                }
                else { report.Add(key + ": SKIPPED — " + reason); Debug.LogWarning(key + " 未强行选址：" + reason); }
            }
            string reportPath = Folder + "/SitingReport.txt";
            File.WriteAllText(reportPath, "Additional town source fitting; no scene, PlaceSource, rail, terrain or forest mutation.\n" +
                "Map=" + p.world.mapSource.Revision + "\nPlacesBefore=" + p.places.ContentFingerprint + "\n" + string.Join("\n", report));
            AssetDatabase.ImportAsset(reportPath); Debug.Log(string.Join("\n", report));
        }

        sealed class Candidate { public MapCell cell; public float score, relief, rail; public int region; }
        static PcgSiteAppearance Fit(string key, PcgWorldPresentation p, MapData map, IMapSurface surface,
            List<Vector2> keep, List<Bounds> occupied, SavedForest evidence, string railHash, out string reason)
        {
            bool timber = key == "Timber";
            var template = Need<SettlementComposition>(Folder + "/" + key + "/Composition.asset");
            var envelope = TemplateBounds(template); envelope.Expand(new Vector3(2, 0, 2));
            float minX = map.Cells.Min(c => c.X), maxX = map.Cells.Max(c => c.X);
            var candidates = new List<Candidate>();
            var rejected = new Dictionary<string, int>();
            void Reject(string why) { rejected.TryGetValue(why, out int n); rejected[why] = n + 1; }
            for (int row = 24; row < map.Rows - 24; row += 8)
            for (int col = 24; col < map.Cols - 24; col += 8)
            {
                var c = map.Cells[row * map.Cols + col]; var at = At(c);
                if (c.HasWater || c.IsLake || map.Placement.Blocks(c.X, c.Z, false)) { Reject("中心水域或统一净空"); continue; }
                if (keep.Any(k => (k - at).sqrMagnitude < Separation * Separation)) { Reject("距既有聚落/地标中心不足220m"); continue; }
                var cover = envelope; cover.center += new Vector3(c.X, 0, c.Z);
                if (occupied.Any(o => Overlap(o, cover, 2))) { Reject("实际模型占地冲突"); continue; }
                float low = float.PositiveInfinity, high = float.NegativeInfinity; bool dry = true;
                foreach (float x in new[] { cover.min.x, cover.center.x, cover.max.x })
                foreach (float z in new[] { cover.min.z, cover.center.z, cover.max.z })
                {
                    if (!surface.TrySample(x, z, out float y)) { dry = false; continue; }
                    var sample = SettlementCompositionBaker.CellAt(map, x, z);
                    if (sample.HasWater || sample.IsLake) dry = false;
                    low = Mathf.Min(low, y); high = Mathf.Max(high, y);
                }
                if (!dry || high - low > 2f) { Reject("无效地表/水域/初筛起伏超过2m"); continue; }
                float distance = map.Placement.RailDistance(c.X, c.Z, timber ? 360 : 260);
                if (distance < 90 || (!timber && distance > 260)) { Reject("现役铁路距离不适宜"); continue; }
                float region = Mathf.InverseLerp(minX, maxX, c.X);
                candidates.Add(new Candidate { cell = c, rail = distance, relief = high - low,
                    region = region <= .66f ? 0 : 1,
                    score = (high - low) * 28 + region * 14 + (timber ? 0 : Mathf.Abs(distance - 155) * .08f) });
            }
            int attempts = 0; string last = "无通过初筛的候选";
            // Western/central viable sites are exhausted before considering the eastern third.
            foreach (var candidate in candidates.OrderBy(c => c.region).ThenBy(c => c.score).ThenBy(c => c.cell.Index))
            {
                if (attempts >= 160) { last = "达到160处逐幢尝试上限，保留空缺"; break; }
                var cell = candidate.cell; var cover = envelope; cover.center += new Vector3(cell.X, 0, cell.Z);
                var preliminary = PcgFootprintCells.Cover(map, new[] { cover }, new[] { cell.Index });
                if (preliminary.Any(id => Blocked(map, id))) { Reject("完整模板覆盖水域/占地/铁路"); continue; }
                int trees = timber ? evidence.Count(At(cell), 140, cover) : -1;
                if (timber && trees < 40) { Reject("140m内镇占地外不足40株已保存树木"); continue; }
                var recipe = Object.Instantiate(template); recipe.centerCell = cell.Index; recipe.name = "Composition";
                SettlementCompositionBaker.Result built = null;
                try
                {
                    attempts++;
                    try { built = SettlementCompositionBaker.Build(recipe, map, surface); SettlementGenerationChecks.Geometry(recipe, built, map); }
                    catch (InvalidOperationException error) { last = error.Message; Reject("逐幢地基/道路/入口检查失败"); continue; }
                    var actual = SettlementCompositionBaker.BoundsOf(built.root);
                    foreach (var footprint in built.footprints) actual.Encapsulate(footprint);
                    actual.Expand(new Vector3(.8f, 0, .8f));
                    int[] ids = PcgFootprintCells.Cover(map, new[] { actual }, new[] { cell.Index });
                    if (ids.Any(id => Blocked(map, id)) || occupied.Any(o => Overlap(o, actual, 1)))
                    { last = "实际统一足印与水域、占地或线路冲突"; Reject(last); continue; }
                    if (timber)
                    {
                        trees = evidence.Count(At(cell), 140, actual);
                        if (trees < 40) { last = "实际镇占地外树木证据不足"; Reject(last); continue; }
                    }
                    var origin = built.root.transform.position;
                    if (keep.Any(k => (k - Flat(origin)).sqrMagnitude < Separation * Separation))
                    { last = "烘焙原点距现有中心不足220m"; Reject(last); continue; }
                    built.root.transform.position = Vector3.zero;
                    string dir = Site(key); Directory.CreateDirectory(dir); AssetDatabase.Refresh();
                    var prefab = PrefabUtility.SaveAsPrefabAsset(built.root, dir + "/Settlement.prefab");
                    if (!prefab) throw new IOException("新城镇 prefab 保存失败：" + key);
                    var appearance = ScriptableObject.CreateInstance<PcgSiteAppearance>(); appearance.name = "Appearance";
                    appearance.centerCell = cell.Index; appearance.position = origin; appearance.prefab = prefab; appearance.reservedCells = ids;
                    appearance.zones = new[] { new PcgSiteZone { purpose = "城镇建筑、作业区、小路与入户连接的实际统一占地", bounds = actual } };
                    recipe.designNotes += " Fitted to active terrain; proposed exterior only, no new operating stop or rail connection.";
                    AssetDatabase.CreateAsset(recipe, dir + "/Composition.asset"); AssetDatabase.CreateAsset(appearance, dir + "/Appearance.asset");
                    string distanceEvidence = float.IsPositiveInfinity(candidate.rail) ? "no segment found within the requested 360m search" : candidate.rail.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "m";
                    string proof = FormattableString.Invariant($"{key}; centerCell={cell.Index}; map position={origin}\nMap={p.world.mapSource.Revision}\nLandscape={p.landscape.ContentFingerprint}\nPlacesBefore={p.places.ContentFingerprint}\nCurve={railHash}\nDefinition={Folder}/{key}/Definition.asset\nModules={recipe.modules.Length}; sampled relief={candidate.relief:F3}m; centre distance to existing main/branch route={distanceEvidence}.\nExisting settlement/landmark centre separation >=220m. Actual whole footprint checked for water, layout, rail and saved visible objects.\n") +
                        (timber ? $"Evidence: {trees} actual saved trees within140m, outside the measured town envelope plus8m. No new forest or timber-production capacity inferred.\n"
                            : "Transport/supply intention only: 90–260m from an existing railway; no new route, connected route state, stop, timetable or service inferred.\n") +
                        "Western/central candidates preferred; terrain, slope and footprint constraints not relaxed. No map, Places, scene or forest saved. Publish this appearance separately.\n" + string.Join("\n", built.notes);
                    File.WriteAllText(dir + "/Siting.txt", proof); AssetDatabase.ImportAsset(dir + "/Siting.txt"); AssetDatabase.SaveAssets();
                    reason = ""; return appearance;
                }
                finally
                {
                    if (built != null && built.root) Object.DestroyImmediate(built.root);
                    if (recipe && !AssetDatabase.Contains(recipe)) Object.DestroyImmediate(recipe);
                }
            }
            reason = "候选=" + candidates.Count + "，逐幢尝试=" + attempts + "；最后原因=" + last + "；拒绝统计：" +
                string.Join("；", rejected.OrderByDescending(r => r.Value).Select(r => r.Key + "=" + r.Value));
            return null;
        }

        // Forest evidence is read from the saved scene cache, not invented around the new town.
        sealed class SavedForest
        {
            readonly MapStreamChunk[] chunks; readonly Vector3 offset;
            readonly Dictionary<MapStreamChunk, MapForestFile> data = new Dictionary<MapStreamChunk, MapForestFile>();
            internal SavedForest(MapStreamChunk[] chunks, Vector3 offset) { this.chunks = chunks; this.offset = offset; }
            internal int Count(Vector2 centre, float radius, Bounds exclude)
            {
                exclude.Expand(new Vector3(16, 0, 16)); int count = 0;
                foreach (var chunk in chunks)
                {
                    if (!chunk.gameObject.activeInHierarchy) continue;
                    var b = chunk.WorldBounds; b.center -= offset;
                    float dx = Mathf.Max(0, Mathf.Max(b.min.x - centre.x, centre.x - b.max.x));
                    float dz = Mathf.Max(0, Mathf.Max(b.min.z - centre.y, centre.y - b.max.z));
                    if (dx * dx + dz * dz > radius * radius) continue;
                    if (!data.TryGetValue(chunk, out var saved))
                    {
                        string root = Path.GetFullPath(Application.streamingAssetsPath + "/WildernessChunks");
                        string path = Path.GetFullPath(Path.Combine(root, chunk.relativeFile));
                        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("森林缓存路径越界：" + chunk.name);
                        saved = MapForestFile.Read(path, 48L << 20, chunk.forestInstances.revision); data.Add(chunk, saved);
                    }
                    foreach (var tree in saved.trees)
                    {
                        var point = chunk.transform.TransformPoint(tree.position) - offset;
                        if ((Flat(point) - centre).sqrMagnitude > radius * radius) continue;
                        if (point.x >= exclude.min.x && point.x <= exclude.max.x && point.z >= exclude.min.z && point.z <= exclude.max.z) continue;
                        count++;
                    }
                }
                return count;
            }
        }
        static bool Blocked(MapData map, int id)
        {
            var c = map.Cells[id]; return c.HasWater || c.IsLake || map.Layout.IsSettlementCell(id) || map.Placement.Blocks(c.X, c.Z, false);
        }
        static Bounds TemplateBounds(SettlementComposition source)
        {
            var root = new GameObject("Temporary additional town envelope") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                foreach (var module in source.modules)
                {
                    var go = Object.Instantiate(module.prefab, root.transform); go.transform.localPosition = module.offset;
                    go.transform.localRotation = Quaternion.Euler(0, module.yaw, 0); go.transform.localScale = module.scale;
                }
                var bounds = SettlementCompositionBaker.BoundsOf(root);
                foreach (var lane in source.lanes) foreach (var point in lane.points)
                    bounds.Encapsulate(new Bounds(new Vector3(point.x, 0, point.y), new Vector3(lane.width, 0, lane.width)));
                foreach (var court in source.openCourts) bounds.Encapsulate(court);
                return bounds;
            }
            finally { Object.DestroyImmediate(root); }
        }
        static PcgSiteAppearance Existing(string key)
        {
            string dir = Site(key); if (!Directory.Exists(dir)) return null;
            if (!new[] { "Composition.asset", "Settlement.prefab", "Appearance.asset", "Siting.txt" }.All(name => File.Exists(dir + "/" + name)))
                throw new IOException("保留未完整写出的选址资产，请先检查：" + dir);
            var a = Need<PcgSiteAppearance>(dir + "/Appearance.asset");
            var c = Need<SettlementComposition>(dir + "/Composition.asset");
            if (!a.prefab || a.centerCell < 0 || c.centerCell != a.centerCell || a.reservedCells == null || !a.reservedCells.Contains(a.centerCell) || a.zones.Length == 0)
                throw new InvalidDataException("已有城镇选址资产不完整：" + key);
            return a;
        }
        static bool Overlap(Bounds a, Bounds b, float padding) => a.min.x - padding < b.max.x && a.max.x + padding > b.min.x && a.min.z - padding < b.max.z && a.max.z + padding > b.min.z;
        static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
        static Vector2 At(MapCell c) => new Vector2(c.X, c.Z);
        static T Need<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("缺少两镇选址输入：" + path);
    }
}
