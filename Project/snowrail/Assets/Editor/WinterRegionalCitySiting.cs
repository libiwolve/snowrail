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
    public static class WinterRegionalCitySiting
    {
        const string MainScene = "Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        const float Separation = 340f;

        [MenuItem("Snowrail/聚落/选址并烘焙两座区域城市")]
        public static void Apply()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != MainScene || scene.isDirty)
                throw new InvalidOperationException("请在已保存的正常长途沙盘编辑状态运行；选址须读取当前已摆放的沿途地标。");
            var p = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            if (!p || !p.world || !p.sharedSurface || !p.landscape || !p.places || p.branches == null || p.branches.Length == 0)
                throw new InvalidOperationException("缺少现役地图、地表、地点或支线配置。");
            var keys = new[] { "Transport", "Mining" };
            if (keys.All(k => Existing(k))) { Debug.Log("两座区域城市已烘焙，保留既有选址和编辑。"); return; }
            var map = p.world.LoadMapData(); var rail = p.world.LoadFinalRail(map); var stations = p.world.LoadStations(map, rail);
            var landscape = p.landscape.Read(map, p.world.mapSource.Revision, rail.File.pHash, stations.SourceHash);
            var surface = new MapProtectedSurface(map, p.sharedSurface, landscape.Delta);
            PcgPlacePreparation.Apply(p.places, p.world, map, surface, rail.File.pHash, stations.SourceHash, p.landscape);
            PcgBranchPreparation.Apply(p.branches, p.world, map, rail, p.landscape);
            var route = rail.Curves.SelectMany(c => Thin(PcgBranchPresentation.Points(c).Select(v => v - rail.RootOffset))).ToArray();
            var branches = map.Branches.SelectMany(b => Thin(b.LocalPoints)).ToArray();
            if (route.Length == 0 || branches.Length == 0) throw new InvalidDataException("现役线路坐标不完整。");
            var keep = new List<(Vector2 at, float distance)>();
            foreach (var c in map.Layout.Settlements.centers) keep.Add((At(map.Cells[c.i]), 130));
            foreach (var a in map.Layout.Appearances) if (a) keep.Add((Flat(a.position), 145));
            foreach (var b in p.places.bindings) keep.Add((Flat(b.appearance.position), b.placeId.Contains("city") ? 280 : 145));
            foreach (var layer in Object.FindObjectsOfType<PcgSettlementExteriorLayer>().Where(l => l.gameObject.scene == scene))
                foreach (var a in layer.appearances.Where(a => a)) keep.Add((Flat(a.position), 145));
            // Use saved landmark transforms, without re-scattering forests or replanning landmarks.
            var layers = Object.FindObjectsOfType<PcgLandmarkLayer>().Where(l => l.gameObject.scene == scene).ToArray();
            if (layers.Length != 1 || layers[0].terrainRevision != p.world.mapSource.Revision || layers[0].curveHash != rail.File.pHash)
                throw new InvalidDataException("当前地标层与线路/地表源不一致，停止选址。");
            foreach (Transform t in layers[0].transform) keep.Add((Flat(t.position - rail.RootOffset), 120));
            var cascades = AssetDatabase.LoadAssetAtPath<PcgFrozenCascadeProfile>(PcgFrozenCascadeAssets.ProfilePath);
            if (cascades) foreach (var cascade in cascades.sites) keep.Add((At(map.Cells[cascade.upstreamCell]), 120));
            var mine = p.places.bindings.Single(b => b.placeId.StartsWith("p1-mine-", StringComparison.Ordinal));
            foreach (string k in keys) if (Existing(k)) keep.Add((Flat(Load<PcgSiteAppearance>(Site(k) + "/Appearance.asset").position), Separation));
            var failures = new List<string>();
            // Site the more constrained mining city first, near the published mine but outside its estate.
            foreach (string key in new[] { "Mining", "Transport" })
            {
                if (Existing(key)) continue;
                var chosen = Bake(key, map, surface, route, branches, keep, Flat(mine.appearance.position), p.world.mapSource.Revision, rail.File.pHash);
                if (!chosen) failures.Add(key); else keep.Add((Flat(chosen.position), Separation));
            }
            if (failures.Count > 0) throw new InvalidOperationException("未找到满足地表、间隔、既有占地和生计条件的城市：" + string.Join(", ", failures) + "；已成功的城市资产保留，未登记地点或修改场景。");
        }

        readonly struct Candidate
        {
            public readonly MapCell cell; public readonly float score, rail, branch, mine, relief;
            public Candidate(MapCell cell, float score, float rail, float branch, float mine, float relief)
            { this.cell = cell; this.score = score; this.rail = rail; this.branch = branch; this.mine = mine; this.relief = relief; }
        }

        static PcgSiteAppearance Bake(string key, MapData map, IMapSurface surface, Vector2[] route, Vector2[] branches,
            List<(Vector2 at, float distance)> keep, Vector2 mine, string revision, string railHash)
        {
            bool mining = key == "Mining"; string folder = WinterRegionalCityTemplates.Folder + "/" + key;
            var template = Load<SettlementGenerationRequest>(folder + "/Request.asset");
            var source = Load<SettlementComposition>(folder + "/Composition.asset");
            var candidates = new List<Candidate>();
            for (int r = 34; r < map.Rows - 34; r += 7) for (int c = 30; c < map.Cols - 30; c += 7)
            {
                var cell = map.Cells[r * map.Cols + c]; var at = At(cell);
                if (cell.HasWater || cell.IsLake || cell.WaterDist < 10 || keep.Any(k => (k.at-at).sqrMagnitude < k.distance*k.distance)) continue;
                float dMine = Vector2.Distance(at, mine);
                if (mining && (dMine < 145 || dMine > 450)) continue;
                float dRail = Nearest(at, route);
                if (dRail < (mining ? 140 : 100) || dRail > (mining ? 520 : 255)) continue;
                float dBranch = Nearest(at, branches); if (dBranch < 112) continue;
                float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
                for (int dz = -32; dz <= 32; dz += 16) for (int dx = -31; dx <= 31; dx += 15)
                {
                    if (!surface.TrySample(at.x + dx, at.y + dz, out float y)) { hi = float.PositiveInfinity; continue; }
                    lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                }
                if (hi-lo > 4.0f) continue;
                float cost = (hi-lo)*22 + (mining ? Mathf.Abs(dMine-245)*.09f + Mathf.Abs(dRail-230)*.025f : Mathf.Abs(dRail-135)*.15f);
                candidates.Add(new Candidate(cell, cost, dRail, dBranch, dMine, hi-lo));
            }
            string last = "初筛无合适地点"; int attempts = 0;
            foreach (var candidate in candidates.OrderBy(v => v.score).ThenBy(v => v.cell.Index))
            {
                if (attempts >= 120) { last = "120处逐幢落地候选均未通过，未强行选址"; break; }
                var cell = candidate.cell; var envelope = new Bounds(new Vector3(cell.X, 0, cell.Z), new Vector3(86, 1, 94));
                int[] cover = PcgFootprintCells.Cover(map, new[] { envelope }, Array.Empty<int>());
                if (cover.Any(id => map.Cells[id].HasWater || map.Cells[id].IsLake || map.Layout.IsSettlementCell(id))) continue;
                if (cover.Any(id => map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z,false))) continue;
                var request = Object.Instantiate(template); request.siteId = cell.Index; request.name = "Request";
                var recipe = Object.Instantiate(source); recipe.centerCell = cell.Index; recipe.name = "Composition";
                SettlementCompositionBaker.Result built = null;
                try
                {
                    attempts++;
                    try
                    {
                        built = SettlementCompositionBaker.Build(recipe, map, surface);
                        SettlementGenerationChecks.Geometry(recipe, built, map);
                    }
                    catch (InvalidOperationException e) { last = e.Message; continue; }
                    var bounds = SettlementCompositionBaker.BoundsOf(built.root); bounds.Expand(new Vector3(.8f, 0, .8f));
                    int[] ids = PcgFootprintCells.Cover(map, new[] { bounds }, Array.Empty<int>());
                    if (ids.Any(id => map.Cells[id].HasWater || map.Cells[id].IsLake || map.Layout.IsSettlementCell(id) || map.Placement.Blocks(map.Cells[id].X, map.Cells[id].Z, false))) continue;
                    var origin = built.root.transform.position; built.root.transform.position = Vector3.zero;
                    string dir = Site(key); Directory.CreateDirectory(dir); AssetDatabase.Refresh();
                    var prefab = PrefabUtility.SaveAsPrefabAsset(built.root, dir + "/City.prefab");
                    if (!prefab) throw new IOException("区域城市预制体保存失败：" + key);
                    var a = ScriptableObject.CreateInstance<PcgSiteAppearance>(); a.centerCell = cell.Index; a.position = origin; a.prefab = prefab; a.reservedCells = ids;
                    a.zones = new[] { new PcgSiteZone { purpose = "区域城市街区、道路、工业区统一占地", bounds = bounds } };
                    AssetDatabase.CreateAsset(request,dir+"/Request.asset"); AssetDatabase.CreateAsset(recipe,dir+"/Composition.asset"); AssetDatabase.CreateAsset(a,dir+"/Appearance.asset");
                    File.WriteAllText(dir+"/Siting.txt", FormattableString.Invariant($"{key} | cell {cell.Index}; map {revision}; trunk {railHash}\nPosition {origin}; {recipe.modules.Length} modules fitted individually to final surface. Preliminary relief sample {candidate.relief:F2} m.\nApproximate distance to route samples: trunk {candidate.rail:F0} m; branch {candidate.branch:F0} m. Exact distance to published mine {candidate.mine:F0} m. Final whole footprint also checked against prepared branch/mainline placement mask.\n") +
                        (mining ? "Mining upkeep and energy are proposed because a published mine is nearby. No new ore deposit inferred." : "Transfer and storage proposed near the existing route. No rail stop or connection inferred.") +
                        "\nMain line and branch remain free; no world-place document or scene changed.\n" + string.Join("\n", built.notes));
                    AssetDatabase.ImportAsset(dir+"/Siting.txt"); AssetDatabase.SaveAssets();
                    Debug.Log("区域城市地表烘焙完成：" + key + " 格 " + cell.Index + "，" + dir); return a;
                }
                finally
                {
                    if (built != null && built.root) Object.DestroyImmediate(built.root);
                    if (!AssetDatabase.Contains(request)) Object.DestroyImmediate(request);
                    if (!AssetDatabase.Contains(recipe)) Object.DestroyImmediate(recipe);
                }
            }
            Debug.LogWarning("区域城市未烘焙：" + key + "，候选 " + candidates.Count + "，逐幢尝试 " + attempts + "，最后原因：" + last); return null;
        }

        static IEnumerable<Vector2> Thin(IEnumerable<Vector3> points)
        {
            bool first = true; Vector2 prior = default, last = default;
            foreach (var v in points) { last = Flat(v); if (first || (last-prior).sqrMagnitude >= 36) { first = false; prior = last; yield return last; } }
            if (!first && last != prior) yield return last;
        }
        static float Nearest(Vector2 at, Vector2[] samples) { float d = float.PositiveInfinity; foreach (var v in samples) d = Mathf.Min(d,(v-at).sqrMagnitude); return Mathf.Sqrt(d); }
        static Vector2 At(MapCell c) => new Vector2(c.X, c.Z);
        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        static string Site(string key) => WinterRegionalCityTemplates.Folder + "/" + key + "/Site";
        static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("缺少区域城市输入：" + path);
        static bool Existing(string key)
        {
            string dir=Site(key); if(!Directory.Exists(dir)) return false;
            if(new[]{"Appearance.asset","City.prefab","Composition.asset","Request.asset","Siting.txt"}.All(n=>File.Exists(dir+"/"+n))) return true;
            throw new IOException("已有部分城市选址资产，保留以供检查：" + dir);
        }
    }
}
