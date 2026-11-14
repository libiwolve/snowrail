using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Read-only scenery route proposal. No rail publication, terrain grading, place
    /// registration, scene edits, runtime routing or train components are produced.</summary>
    public static class WinterMilitaryRailRoute
    {
        const string RuinsPath = "Assets/Art/WinterImpactRuins/Appearance.asset";
        const float Grid = 4, Sample = .25f, OtherRailClearance = 4, GrainJunction = 733.9f;
        [Serializable] public sealed class Junction
        { public string pathId; public float sArc; public Vector3 world, tangent; public int direction; }
        [Serializable] public sealed class Endpoint
        { public string appearancePath; public Vector3 localOffset, world, tangent; public float surfaceHeight, railTopHeight; }
        [Serializable] public sealed class BridgeCrossing
        {
            public float fromArc, toArc, maximumWaterWorldY, minimumClearance, deckDepth, girderDepth;
            public Vector3 fromWorld, toWorld;
        }
        [Serializable] public sealed class CurvatureSample
        { public int pointIndex; public float planarArc, radiusMeters, turnDegrees, halfMeterTurnDegrees; public Vector3 world; }
        [Serializable] sealed class CandidateDiagnostic
        {
            public string status, reason, coordinates = "Controls are map-local XZ; points are world-space rail baseline after engineering when engineeringCompleted=true.";
            public float junctionArc, handleScale; public bool engineeringCompleted;
            public Vector3 rootOffset; public Vector2[] localControls; public Vector3[] worldPoints;
            public CurvatureSample[] curvature;
        }
        [Serializable] public sealed class RouteDocument
        {
            public string schema = "snowrail-military-rail-proposal-v1";
            public bool proposed = true, operational = false;
            public string coordinateConvention = "World-space rail baseline points. Visible rail top = point.y + railTopOffset. Nonuniform samples: consume actual points without a second spline fit.";
            public Vector3 rootOffset;
            public float railTopOffset;
            public string protectedBasinManifest = "Assets/Editor/PeachBasinV07/manifest.json";
            public float protectedBasinRadiusMeters; public Vector3 protectedBasinCentre; public string protectedBasinFingerprint;
            public string terrainRevision, landscapeFingerprint, sharedSurfaceFingerprint, curvePointsHash, curveFileSha256,
                stationHash, placeFingerprint, branchFingerprint, ruinsFingerprint;
            public Junction junction;
            public Endpoint endpoint;
            public Vector3[] worldPoints;
            public Vector2[] bridgeSpans;
            public BridgeCrossing[] bridgeCrossings;
            public float maximumDryFillMeters = 3;
            public string curvatureMethod = "Planar circumcircle through points interpolated at s-2m, s, s+2m; double-precision atan2. Radius below 6m is reported, not an automatic scenery rejection.";
            public CurvatureSample[] tightCurves;
            public float lengthMeters, maxSampleSpacingMeters, maxGrade, maxEightMeterGrade, minHorizontalRadius, corridorHalfWidth;
            public string scope = "Visual proposal only; no terrain edit, operational route or clearance registration. Short bridges cover complete wet footprints with dry banks, at most 80m each. bridgeSpans/fromArc/toArc use cumulative actual 3D polyline distance, unchanged by rootOffset. Rail seat = baselineY + railTopOffset - railHeight - sleeperHeight; bridge soffit = seat - deckDepth - girderDepth. Land approaches require visible fill up to 3m. Exact junction and broken-track endpoint retained.";
        }

        [MenuItem("Snowrail/聚落与沿线/规划主铁路至弹坑的旧军事支线")]
        public static void Plan() => PlanAt(848);
        [MenuItem("Snowrail/聚落与沿线/只规划旧军事支线岔位848")]
        public static void Plan848() => PlanAt(848);
        public static void PlanAt(float requestedJunctionArc)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑状态规划旧军事支线。");
            string output = Path.GetFullPath("../../美术/主项目集成-2026-11-13/military-rail-route/" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(output); var attempts = new List<string>(); var progress = new Progress(output);
            try
            {
                progress.Stage("载入现役地图与地表");
                var p = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
                var ruins = AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(RuinsPath);
                if (!p || !p.world || !p.sharedSurface || !p.landscape || !p.places || !p.railSurface || !ruins || !ruins.prefab)
                    throw new InvalidDataException("现役完整地图/地表/遗址/轨面配置缺失。");
                p.railSurface.Validate();
                if (Vector2.Distance(XZ(ruins.position), new Vector2(229.49673f, 1003.5f)) > .01f ||
                    Quaternion.Angle(Quaternion.Euler(ruins.rotation), Quaternion.identity) > .01f)
                    throw new InvalidDataException("遗址位置或朝向改变，请显式更新端点契约。");
                var map = p.world.LoadMapData(); var rail = p.world.LoadFinalRail(map); var stations = p.world.LoadStations(map, rail);
                var landscape = p.landscape.Read(map, p.world.mapSource.Revision, rail.File.pHash, stations.SourceHash);
                var surface = new MapProtectedSurface(map, p.sharedSurface, landscape.Delta);
                PcgPlacePreparation.Apply(p.places, p.world, map, surface, rail.File.pHash, stations.SourceHash, p.landscape);
                PcgBranchPreparation.Apply(p.branches, p.world, map, rail, p.landscape);
                var trunk = rail.Curves.Where(c => c.group == "trunk").ToArray();
                if (trunk.Length != 1) throw new InvalidDataException("需要唯一现役主干线；不猜测分支主从。");
                var spline = new TrainRailSpline(PcgBranchPresentation.Points(trunk[0]), trunk[0].step, 1, 0, 0, 0);
                var localEnd = ruins.position + new Vector3(45.5f, 0, -6.8f);
                if (!surface.TrySample(localEnd.x, localEnd.z, out float ground)) throw new InvalidDataException("废轨外端没有共同地表。");
                float oldRailTop = ground + p.railSurface.sleeperHeight + p.railSurface.railHeight * .5f + .015f + p.railSurface.railWidth * .5f;
                localEnd.y = oldRailTop - rail.RailTopOffset;
                var endpoint = new Endpoint { appearancePath = RuinsPath, localOffset = new Vector3(45.5f, 0, -6.8f),
                    world = localEnd + rail.RootOffset, tangent = Vector3.left, surfaceHeight = ground + rail.RootOffset.y, railTopHeight = oldRailTop + rail.RootOffset.y };
                progress.Stage("建立占地索引");
                var planner = new Planner(p, map, surface, rail, trunk[0].pathId, ruins, localEnd, progress);
                var candidates = new List<Junction>();
                for (float s = 80; s < spline.Length - 80; s += 24)
                {
                    if (Mathf.Abs(s - GrainJunction) < 60) continue;
                    var world = spline.PositionAt(s); var local = world - rail.RootOffset;
                    if (local.x < localEnd.x + 80 || local.z > localEnd.z - 90) continue; // Northwest journey, not a detached spur beside the ruin.
                    var positive = (spline.PositionAt(s + .2f) - spline.PositionAt(s - .2f)).normalized;
                    int sign = Vector3.Dot(positive, localEnd - local) >= 0 ? 1 : -1;
                    var tangent = positive * sign;
                    if (Vector2.Dot(XZ(tangent).normalized, XZ(localEnd - local).normalized) < .2f) continue;
                    candidates.Add(new Junction { pathId = trunk[0].pathId, sArc = s, world = world, tangent = tangent, direction = sign });
                }
                var selected = candidates.Where(j => Mathf.Abs(j.sArc - requestedJunctionArc) < .01f).ToArray();
                if (selected.Length != 1) throw new InvalidOperationException("指定岔位不在有效候选中：" + requestedJunctionArc);
                foreach (var junction in selected)
                {
                    planner.junction = junction;
                    attempts.Add(FormattableString.Invariant($"BEGIN s={junction.sArc:F2}, direction={junction.direction}"));
                    File.WriteAllLines(Path.Combine(output, "attempts.txt"), attempts);
                    progress.Stage(FormattableString.Invariant($"岔口 s={junction.sArc:F2}"));
                    try
                    {
                        var points = planner.Find();
                        var report = new RouteDocument { rootOffset = rail.RootOffset, railTopOffset = rail.RailTopOffset,
                            terrainRevision = p.world.mapSource.Revision, landscapeFingerprint = p.landscape.ContentFingerprint,
                            sharedSurfaceFingerprint = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.sharedSurface)).ToString(),
                            curvePointsHash = rail.File.pHash, curveFileSha256 = PcgGenerationFingerprint.HashFile(Path.Combine(Application.streamingAssetsPath, p.world.curveFile)),
                            stationHash = stations.SourceHash, placeFingerprint = p.places.ContentFingerprint, branchFingerprint = PcgBranchPreparation.ContentFingerprint(p.branches),
                            ruinsFingerprint = AssetDatabase.GetAssetDependencyHash(RuinsPath).ToString(), junction = junction, endpoint = endpoint,
                            worldPoints = points.Select(v => v + rail.RootOffset).ToArray(), corridorHalfWidth = planner.halfWidth };
                        planner.Validate(points, report);
                        // Endpoint vertical tangent is the actual common-surface slope toward the crater.
                        report.endpoint.tangent = (points[points.Count - 1] - points[points.Count - 2]).normalized;
                        File.WriteAllText(Path.Combine(output, "route-proposal.json"), JsonUtility.ToJson(report, true));
                        attempts.Add(FormattableString.Invariant($"SUCCESS s={junction.sArc:F2}, direction={junction.direction}; length={report.lengthMeters:F2}m; samples={points.Count}."));
                        Debug.Log("旧军事支线候选已规划（尚未铺轨/登记/运营）：" + output); return;
                    }
                    catch (InvalidOperationException error) { attempts.Add(FormattableString.Invariant($"s={junction.sArc:F2}: {error.Message}")); File.WriteAllLines(Path.Combine(output, "attempts.txt"), attempts); }
                }
                throw new InvalidOperationException("指定岔位未通过短桥、净空与接合验证：" + requestedJunctionArc + "；仅尝试该岔位，详见候选点列与实测弯曲记录。");
            }
            catch (OperationCanceledException) { File.WriteAllText(Path.Combine(output, "cancelled.txt"), "用户取消规划；未写路线或修改场景。"); Debug.Log("军事支线规划已取消：" + output); }
            catch (Exception error) { File.WriteAllText(Path.Combine(output, "failure.txt"), error.ToString()); Debug.LogError("军事支线规划未完成：" + error.Message + "\n" + output); throw; }
            finally { File.WriteAllLines(Path.Combine(output, "attempts.txt"), attempts); EditorUtility.ClearProgressBar(); }
        }

        [Serializable] sealed class BasinManifest { public int centerCell; public BasinCenter center; public BasinRim rim; }
        [Serializable] sealed class BasinCenter { public float x, z; }
        [Serializable] sealed class BasinRim { public float radiusOuterM; }

        internal sealed class Planner
        {
            readonly MapData map; readonly IMapSurface surface; readonly Vector3 offset, end;
            readonly string trunkId; readonly BoundsIndex forbidden = new BoundsIndex();
            readonly Bounds[] ruinBounds; readonly Vector2 terminalHeading; readonly Vector2 basin; readonly float basinRadius;
            readonly HashSet<int> ruinCells; readonly RailIndex rails = new RailIndex();
            readonly float minX, maxX, minZ, maxZ, baselineLift;
            readonly float deckDepth, girderDepth, waterClearance, seatOffset;
            readonly Progress progress;
            readonly bool industrial; readonly Vector3[] trunkPoints;
            BridgeCrossing[] crossings = Array.Empty<BridgeCrossing>();
            List<Vector3> sampledPoints;
            CurvatureSample[] measuredCurvature = Array.Empty<CurvatureSample>();
            string corridorFailure;
            public readonly float halfWidth;
            public Junction junction;
            public Planner(PcgWorldPresentation p, MapData map, IMapSurface surface, RailCurveSource rail, string trunkId, PcgSiteAppearance ruins, Vector3 end, Progress progress, IEnumerable<Bounds> additionalObstacles=null, Vector2? terminalHeading=null)
            {
                this.map = map; this.surface = surface; offset = rail.RootOffset; this.end = end; this.trunkId = trunkId;
                this.progress = progress;
                this.terminalHeading = (terminalHeading ?? Vector2.left).normalized;
                industrial=terminalHeading.HasValue;
                trunkPoints=PcgBranchPresentation.Points(rail.Curves.Single(c=>c.pathId==trunkId)).Select(v=>v-rail.RootOffset).ToArray();
                if (!p.railEngineering || p.railEngineering.railSurface != p.railSurface) throw new InvalidDataException("短桥需要现役共同轨面及桥梁承托配置。");
                p.railEngineering.Validate(); deckDepth = p.railEngineering.deckDepth; girderDepth = p.railEngineering.girderDepth;
                waterClearance = Mathf.Max(.8f, p.railEngineering.culvertMinimumOpening);
                seatOffset = rail.RailTopOffset - p.railSurface.railHeight - p.railSurface.sleeperHeight;
                halfWidth = Mathf.Max(1.2f, p.railSurface.HalfWidth + .5f, p.railEngineering.roadbedFootHalfWidth + .8f, p.railEngineering.deckHalfWidth);
                baselineLift = p.railSurface.sleeperHeight + p.railSurface.railHeight + .02f - rail.RailTopOffset;
                minX = map.Cells.Min(c => c.X) + 3; maxX = map.Cells.Max(c => c.X) - 3;
                minZ = map.Cells.Min(c => c.Z) + 3; maxZ = map.Cells.Max(c => c.Z) - 3;
                ruinCells = new HashSet<int>(ruins.reservedCells);
                if(additionalObstacles!=null)forbidden.AddRange(additionalObstacles);
                foreach (var a in map.Layout.Appearances.Where(a => a != ruins)) forbidden.AddRange(a.zones.Select(z => z.bounds));
                foreach (var branch in map.Branches) { forbidden.AddRange(branch.Clearance.Select(z => z.bounds)); rails.Add(branch.LocalPoints, "branch", false); }
                foreach (var curve in rail.Curves) rails.Add(PcgBranchPresentation.Points(curve).Select(v => v - offset).ToArray(), curve.pathId, curve.pathId == trunkId);
                if (p.landmarks) foreach (var entry in p.landmarks.landmarks.Where(e => e.enabled && e.fixedAppearance && e.fixedAppearance != ruins))
                    forbidden.AddRange(entry.fixedAppearance.zones.Select(z => z.bounds));
                // Entire ruins estate is blocked except the narrow explicit eastern track connector.
                ruinBounds = ruins.zones.Select(z => z.bounds).ToArray();
                const string basinPath = "Assets/Editor/PeachBasinV07/manifest.json";
                var basinSpec = JsonUtility.FromJson<BasinManifest>(File.ReadAllText(basinPath));
                if (basinSpec == null) throw new InvalidDataException("桃花源避让范围文件无效。");
                var farm = p.places.bindings.Single(b => b.appearance.centerCell == basinSpec.centerCell).appearance;
                if (basinSpec.center == null || basinSpec.rim == null || basinSpec.rim.radiusOuterM <= 0 || Vector2.Distance(XZ(farm.position), new Vector2(basinSpec.center.x, basinSpec.center.z)) > 1)
                    throw new InvalidDataException("桃花源避让范围与现役农区不匹配。");
                basin = XZ(farm.position); basinRadius = basinSpec.rim.radiusOuterM;
                foreach (var layer in Object.FindObjectsOfType<PcgLandmarkLayer>())
                {
                    if (layer.gameObject.scene.path != "Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity" ||
                        layer.terrainRevision != p.world.mapSource.Revision || layer.curveHash != rail.File.pHash) continue;
                    foreach (Transform child in layer.transform)
                    {
                        if (PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) == ruins.prefab) continue;
                        foreach (var r in child.GetComponentsInChildren<Renderer>().Where(r => r.enabled))
                        { var b = r.bounds; b.center -= offset; forbidden.Add(b); }
                    }
                }
            }
            bool Gate(Vector2 p)
            {
                var delta = p - XZ(end); float along = Vector2.Dot(delta, -terminalHeading);
                return along >= -.02f && along <= 32 && Mathf.Abs(delta.x * terminalHeading.y - delta.y * terminalHeading.x) <= halfWidth + .3f;
            }
            bool Touches(Bounds b, Vector2 p, float margin) => p.x >= b.min.x - margin && p.x <= b.max.x + margin && p.y >= b.min.z - margin && p.y <= b.max.z + margin;
            bool Wet(Vector2 p) { var c = SettlementCompositionBaker.CellAt(map, p.x, p.y); return c.HasWater || c.IsLake; }
            bool Ground(Vector2 p, out Vector3 result, bool shoulders = true, float footprintMargin = -1)
            {
                result = default;
                float margin = footprintMargin < 0 ? halfWidth : footprintMargin;
                bool Reject(string why) { corridorFailure = why + " at map XZ=" + p; return false; }
                if (Vector2.Distance(p, basin) < basinRadius + margin) return Reject("桃花源保护区");
                if (p.x < minX || p.x > maxX || p.y < minZ || p.y > maxZ || !surface.TrySample(p.x, p.y, out float height)) return Reject("地图外或共同地表无采样");
                var cell = SettlementCompositionBaker.CellAt(map, p.x, p.y);
                if (map.Layout.IsSettlementCell(cell.Index) && !(ruinCells.Contains(cell.Index) && Gate(p))) return Reject("聚落预留格=" + cell.Index);
                // Nearest-cell ownership alone misses a neighbouring reserved hex touched by sleepers/bridge/roadbed.
                // Use precisely the same conservative half-width and hex overlap as the final validation.
                if (margin > 0 && !SettlementFootprint(p, p, margin)) return Reject(corridorFailure);
                // Only the ruin's own bounds are exempted in the explicit terminal lane.
                if (forbidden.Near(p, margin)) return Reject("已登记外观/支线保护Bounds=" + forbidden.LastBounds + ", margin=" + margin);
                if (!Gate(p) && ruinBounds.Any(b => Touches(b, p, margin))) return Reject("遗址端点通道外保护区");
                var j = junction.world - offset;
                bool joining = Vector2.Distance(p, XZ(j)) < 55;
                if (rails.Near(p, OtherRailClearance + margin, joining ? junction.sArc : float.NaN)) return Reject("其它铁路 " + rails.LastReason);
                // Conservative shoulder samples cover sleepers/roadbed, not just the rail centre.
                // Preserve exact joining endpoint Y later; intermediate rail never lowers terrain.
                for (int k = 0; shoulders && k < 16; k++)
                {
                    float angle = k * Mathf.PI / 8;
                    var edge = p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * halfWidth;
                    if (!surface.TrySample(edge.x, edge.y, out float edgeHeight)) return Reject("完整半宽肩部地表无采样");
                    var edgeCell = SettlementCompositionBaker.CellAt(map, edge.x, edge.y);
                    height = Mathf.Max(height, edgeHeight);
                }
                result = new Vector3(p.x, height + baselineLift, p.y); return true;
            }
            bool Corridor(Vector2 a, Vector2 b, out float cost, bool coarse = false)
            {
                corridorFailure = null; cost = 0; float length = Vector2.Distance(a, b); if (length < .001f) return Ground(a, out _);
                var side = new Vector2(-(b - a).y, (b - a).x).normalized * halfWidth;
                int n = Mathf.Max(1, Mathf.CeilToInt(length / (coarse ? 2 : .65f))); Vector3 previous = default, first = default;
                bool previousWet = false, anyWet = false;
                for (int i = 0; i <= n; i++)
                {
                    var at = Vector2.Lerp(a, b, i / (float)n);
                    // Centre reserves the complete footprint. Side samples are already on its edge:
                    // adding halfWidth again there would inflate rail/zone separation twice.
                    if (!Ground(at, out var point, !coarse)) { corridorFailure = "中心：" + corridorFailure; return false; }
                    if (!Ground(at + side, out var left, false, 0)) { corridorFailure = "左缘：" + corridorFailure; return false; }
                    if (!Ground(at - side, out var right, false, 0)) { corridorFailure = "右缘：" + corridorFailure; return false; }
                    bool wet = Wet(at) || Wet(at + side) || Wet(at - side); anyWet |= wet;
                    if (!wet && Mathf.Abs(left.y - right.y) > 3) { corridorFailure = "实际左右缘地表高差=" + Mathf.Abs(left.y - right.y) + "m at " + at; return false; }
                    if (i == 0) first = point;
                    else
                    {
                        if (!SettlementFootprint(XZ(previous), at, halfWidth)) return false;
                        float dx = Vector2.Distance(XZ(previous), at), dy = Mathf.Abs(previous.y - point.y);
                        if (!wet && !previousWet && dy > 3) { corridorFailure = "相邻地表高差=" + dy + "m at " + at; return false; }
                        cost += dx * (wet || previousWet ? 35 : 1) + dy * 7;
                    }
                    previous = point; previousWet = wet;
                }
                if (!anyWet && length > 8 && Mathf.Abs(previous.y - first.y) / length > .45f) { corridorFailure = "整段地表纵坡超过0.45"; return false; }
                return true;
            }
            public List<Vector3> Find()
            {
                var j = junction.world - offset; var heading = XZ(junction.tangent).normalized;
                var toward = (XZ(end) - XZ(j)).normalized;
                var depart = XZ(j) + heading * 24 + toward * 28;
                var goal = XZ(end) - terminalHeading * 36;
                if (!Corridor(goal, XZ(end), out _)) throw new InvalidOperationException("末端接入走廊不满足占地或共同地表约束：" + corridorFailure + "");
                var middle = Search(depart, goal);
                progress.Stage("简化走廊");
                var simplified = new List<Vector2> { middle[0] };
                for (int i = 0; i < middle.Count - 1;)
                {
                    progress.Check();
                    int last = Math.Min(middle.Count - 1, i + 18);
                    while (last > i + 1)
                    {
                        // Do not simplify an inexpensive dry detour into a long water shortcut.
                        float originalCost = 0;
                        for (int k = i; k < last; k++) { Corridor(middle[k], middle[k + 1], out float edgeCost, true); originalCost += edgeCost; }
                        if (Corridor(middle[i], middle[last], out float directCost) && directCost <= originalCost * 1.1f) break;
                        last--;
                    }
                    simplified.Add(middle[last]); i = last;
                }
                var controls = new List<Vector2> { XZ(j), XZ(j) + heading * 12 + (industrial ? toward * 5 : Vector2.zero) };
                controls.AddRange(simplified); controls.Add(XZ(end) - terminalHeading * 16); controls.Add(XZ(end));
                for (int i = controls.Count - 1; i > 0; i--) if ((controls[i] - controls[i - 1]).sqrMagnitude < .01f) controls.RemoveAt(i);
                string lastReason = "平滑走廊不可用";
                foreach (float handles in new[] { .33f, .22f })
                {
                    sampledPoints = new List<Vector3>(); measuredCurvature = Array.Empty<CurvatureSample>(); bool engineered = false;
                    try
                    {
                        progress.Stage("平滑路线与桥梁纵断面");
                        var points = Smooth(controls, heading, handles);
                        Engineer(points); engineered = true;
                        measuredCurvature = MeasureCurvature(points);
                        Validate(points, new RouteDocument());
                        SaveCandidate("accepted", null, controls, handles, engineered); return points;
                    }
                    catch (InvalidOperationException error)
                    {
                        lastReason = error.Message;
                        if (measuredCurvature.Length == 0 && sampledPoints.Count >= 3) measuredCurvature = MeasureCurvature(sampledPoints);
                        SaveCandidate("rejected", error.Message, controls, handles, engineered);
                    }
                }
                throw new InvalidOperationException(lastReason);
            }
            List<Vector2> Search(Vector2 start, Vector2 goal)
            {
                int cols = Mathf.CeilToInt((maxX - minX) / Grid) + 1, rows = Mathf.CeilToInt((maxZ - minZ) / Grid) + 1;
                int Id(Vector2 p) => Mathf.Clamp(Mathf.RoundToInt((p.y - minZ) / Grid), 0, rows - 1) * cols + Mathf.Clamp(Mathf.RoundToInt((p.x - minX) / Grid), 0, cols - 1);
                Vector2 At(int id) => new Vector2(minX + (id % cols) * Grid, minZ + (id / cols) * Grid);
                int from = Id(start), to = Id(goal), serial = 0, expanded = 0;
                if (!Corridor(start, At(from), out _, true) || !Corridor(At(to), goal, out _, true)) throw new InvalidOperationException("搜索栅格与岔出/末端走廊连接失败。");
                var g = Enumerable.Repeat(float.PositiveInfinity, cols * rows).ToArray(); var parents = Enumerable.Repeat(-1, g.Length).ToArray();
                var done = new bool[g.Length]; var open = new SortedSet<(float score, int serial, int id)>();
                g[from] = 0; open.Add((Vector2.Distance(At(from), goal), serial++, from));
                while (open.Count > 0 && expanded < 50000)
                {
                    var item = open.Min; open.Remove(item); int here = item.id; if (done[here]) continue; done[here] = true; expanded++;
                    if (expanded % 128 == 0) progress.Check();
                    if (expanded % 1000 == 0) progress.Stage("岔口 " + junction.sArc + " A* 展开=" + expanded + ", 待查=" + open.Count);
                    if (here == to)
                    {
                        var result = new List<Vector2> { goal }; int current = to;
                        while (current >= 0) { result.Add(At(current)); current = parents[current]; }
                        result.Add(start); result.Reverse(); return result;
                    }
                    int x = here % cols, z = here / cols;
                    for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0 || x + dx < 0 || x + dx >= cols || z + dz < 0 || z + dz >= rows) continue;
                        int next = (z + dz) * cols + x + dx; if (done[next]) continue;
                        if (!Corridor(At(here), At(next), out float cost, true)) continue;
                        if (parents[here] >= 0) cost += Vector2.Angle(At(here) - At(parents[here]), At(next) - At(here)) * .025f;
                        float score = g[here] + cost;
                        if (score >= g[next]) continue;
                        g[next] = score; parents[next] = here; open.Add((score + Vector2.Distance(At(next), goal), serial++, next));
                    }
                }
                throw new InvalidOperationException("粗格A*没有找到陆地/短桥候选通路；展开=" + expanded + "（上限50000）。");
            }
            List<Vector3> Smooth(List<Vector2> controls, Vector2 heading, float handles)
            {
                var result = sampledPoints; var j = junction.world - offset;
                for (int k = 0; k < controls.Count - 1; k++)
                {
                    progress.Check();
                    var a = controls[k]; var b = controls[k + 1]; float length = Vector2.Distance(a, b);
                    var ta = k == 0 ? heading : (b - controls[k - 1]).normalized;
                    var tb = k == controls.Count - 2 ? terminalHeading : (controls[k + 2] - a).normalized;
                    var c = a + ta * length * handles; var d = b - tb * length * handles;
                    int count = Mathf.Max(2, Mathf.CeilToInt(length * 1.5f / Sample));
                    for (int n = k == 0 ? 0 : 1; n <= count; n++)
                    {
                        float t = n / (float)count, u = 1 - t; var xz = u * u * u * a + 3 * u * u * t * c + 3 * u * t * t * d + t * t * t * b;
                        if (!Ground(xz, out var point)) throw new InvalidOperationException("平滑采样触及占地/现役线路。");
                        float from = Vector2.Distance(xz, XZ(j)), remaining = Vector2.Distance(xz, XZ(end));
                        if (from < 12)
                        {
                            float along = Vector2.Dot(xz - XZ(j), heading);
                            float tangentHeight = j.y + along * junction.tangent.y / Mathf.Max(.001f, XZ(junction.tangent).magnitude);
                            float desired = Mathf.Lerp(tangentHeight, point.y, Mathf.SmoothStep(0, 1, from / 12));
                            if (Mathf.Abs(desired - point.y) > 3) throw new InvalidOperationException("岔点接高超过3m可见路基范围。");
                            point.y = desired;
                        }
                        // Same ground-derived baseline convention as the existing broken track at its outer end.
                        if (remaining < 12) point.y += (end.y - (GroundEndHeight())) * (1 - Mathf.SmoothStep(0, 1, remaining / 12));
                        if (result.Count == 0 || Vector3.Distance(result[result.Count - 1], point) > .001f) result.Add(point);
                    }
                }
                result[0] = j; result[result.Count - 1] = end; return result;
            }
            float GroundEndHeight() { if (!Ground(XZ(end), out var p)) throw new InvalidOperationException("末端地表缺失。"); return p.y; }
            void SaveCandidate(string status, string reason, List<Vector2> controls, float handles, bool engineered)
            {
                progress.Save("candidate-s" + junction.sArc.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + "-h" + handles.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + ".json",
                    JsonUtility.ToJson(new CandidateDiagnostic { status = status, reason = reason, junctionArc = junction.sArc, handleScale = handles,
                        engineeringCompleted = engineered, rootOffset = offset, localControls = controls.ToArray(),
                        worldPoints = sampledPoints.Select(p => p + offset).ToArray(), curvature = measuredCurvature }, true));
            }
            CurvatureSample[] MeasureCurvature(List<Vector3> points)
            {
                var arc = new double[points.Count];
                for (int i = 1; i < points.Count; i++)
                { double dx = (double)points[i].x - points[i - 1].x, dz = (double)points[i].z - points[i - 1].z; arc[i] = arc[i - 1] + Math.Sqrt(dx * dx + dz * dz); }
                var result = new List<CurvatureSample>();
                // Position interpolation and curvature arithmetic stay in double precision; no acos of near-parallel float vectors.
                (double x, double z) At(double s)
                {
                    int found = Array.BinarySearch(arc, s); if (found >= 0) return (points[found].x, points[found].z);
                    int hi = Math.Min(arc.Length - 1, ~found), lo = Math.Max(0, hi - 1);
                    double t = arc[hi] > arc[lo] ? (s - arc[lo]) / (arc[hi] - arc[lo]) : 0;
                    return (points[lo].x + ((double)points[hi].x - points[lo].x) * t, points[lo].z + ((double)points[hi].z - points[lo].z) * t);
                }
                (double turn, double radius) Bend(double s, double reach)
                {
                    var a = At(s - reach); var b = At(s); var c = At(s + reach);
                    double ux = b.x - a.x, uz = b.z - a.z, vx = c.x - b.x, vz = c.z - b.z;
                    double cross = Math.Abs(ux * vz - uz * vx), dot = ux * vx + uz * vz;
                    double turn = Math.Atan2(cross, dot) * 180 / Math.PI;
                    double chord = Math.Sqrt((c.x - a.x) * (c.x - a.x) + (c.z - a.z) * (c.z - a.z));
                    double radius = cross > 1e-10 ? Math.Sqrt((ux * ux + uz * uz) * (vx * vx + vz * vz)) * chord / (2 * cross) : 1e9;
                    return (turn, radius);
                }
                for (int i = 1; i + 1 < points.Count; i++)
                {
                    double reach = Math.Min(2, Math.Min(arc[i], arc[arc.Length - 1] - arc[i]));
                    if (reach < .5) continue;
                    var bend = Bend(arc[i], reach); var shortBend = Bend(arc[i], .5);
                    result.Add(new CurvatureSample { pointIndex = i, planarArc = (float)arc[i], world = points[i] + offset,
                        radiusMeters = (float)Math.Min(1e9, bend.radius), turnDegrees = (float)bend.turn, halfMeterTurnDegrees = (float)shortBend.turn });
                }
                return result.ToArray();
            }
            IEnumerable<int> Footprint(Vector3 a, Vector3 b)
            {
                var box = new Bounds((a + b) * .5f, new Vector3(Mathf.Abs(a.x - b.x) + 2 * halfWidth, 1, Mathf.Abs(a.z - b.z) + 2 * halfWidth));
                return PcgFootprintCells.Cover(map, new[] { box }, Array.Empty<int>());
            }
            bool SettlementFootprint(Vector2 a, Vector2 b, float margin)
            {
                var box = new Bounds(new Vector3((a.x + b.x) * .5f, 0, (a.y + b.y) * .5f),
                    new Vector3(Mathf.Abs(a.x - b.x) + 2 * margin, 1, Mathf.Abs(a.y - b.y) + 2 * margin));
                foreach (int id in PcgFootprintCells.Cover(map, new[] { box }, Array.Empty<int>()))
                {
                    var cell = map.Cells[id];
                    if (map.Layout.IsSettlementCell(id) && !(ruinCells.Contains(id) && Gate(new Vector2(cell.X, cell.Z))))
                    {
                        corridorFailure = "完整足印碰到聚落预留格=" + id + ", cellXZ=" + new Vector2(cell.X, cell.Z) + ", halfWidth=" + margin;
                        return false;
                    }
                }
                return true;
            }
            float WaterHeight(int id)
            {
                var cell = map.Cells[id]; float h = MapContinuousSurface.Elevation(cell);
                if (surface.TrySample(cell.X, cell.Z, out float shared)) h = Mathf.Max(h, shared);
                // Shared water triangles can slope: include every corner of the same water cell.
                if (surface is MapProtectedSurface protectedSurface)
                    for (int k = 0; k < 6; k++) h = Mathf.Max(h, protectedSurface.Corner(id, k).y);
                return h;
            }
            void Engineer(List<Vector3> points)
            {
                int count = points.Count; var flatArc = new float[count]; var wet = new bool[count];
                var water = Enumerable.Repeat(float.NegativeInfinity, count).ToArray();
                var original = points.Select(v => v.y).ToArray();
                for (int i = 1; i < count; i++)
                {
                    if (i % 500 == 0) progress.Check();
                    flatArc[i] = flatArc[i - 1] + Vector2.Distance(XZ(points[i - 1]), XZ(points[i]));
                    foreach (int id in Footprint(points[i - 1], points[i]))
                        if (map.Cells[id].HasWater || map.Cells[id].IsLake)
                        {
                            wet[i - 1] = wet[i] = true; float h = WaterHeight(id);
                            water[i - 1] = Mathf.Max(water[i - 1], h); water[i] = Mathf.Max(water[i], h);
                        }
                }
                var spans = new List<(int from, int to, float water)>();
                for (int i = 0; i < count; i++)
                {
                    if (!wet[i]) continue;
                    int first = i; float highest = water[i];
                    while (i + 1 < count && wet[i + 1]) { i++; highest = Mathf.Max(highest, water[i]); }
                    int last = i, from = first - 1, to = last + 1;
                    if (from < 0 || to >= count) throw new InvalidOperationException("桥段缺少两端真实干岸。");
                    while (from > 0 && flatArc[first] - flatArc[from] < .8f) from--;
                    while (to + 1 < count && flatArc[to] - flatArc[last] < .8f) to++;
                    if (flatArc[to] - flatArc[from] > 80) throw new InvalidOperationException("连续湿足印及干岸桥段超过80m。");
                    if (spans.Count > 0 && from <= spans[spans.Count - 1].to)
                    {
                        var prior = spans[spans.Count - 1]; spans.RemoveAt(spans.Count - 1);
                        from = prior.from; highest = Mathf.Max(highest, prior.water);
                    }
                    if (flatArc[to] - flatArc[from] > 80) throw new InvalidOperationException("相邻湿足印合并桥段超过80m。");
                    spans.Add((from, to, highest));
                }
                foreach (var span in spans)
                {
                    if (wet[span.from] || wet[span.to]) throw new InvalidOperationException("桥台并非完整干岸。");
                    float level = Mathf.Max(span.water + waterClearance + deckDepth + girderDepth - seatOffset,
                        Mathf.Max(points[span.from].y, points[span.to].y));
                    for (int i = span.from; i <= span.to; i++) { var p = points[i]; p.y = Mathf.Max(p.y, level); points[i] = p; }
                }
                // The lowest upper envelope with a 25% approach grade: only add visible supporting fill.
                for (int i = 1; i < count; i++) Raise(i, points[i - 1].y - .25f * (flatArc[i] - flatArc[i - 1]));
                for (int i = count - 2; i >= 0; i--) Raise(i, points[i + 1].y - .25f * (flatArc[i + 1] - flatArc[i]));
                if (Mathf.Abs(points[0].y - original[0]) > .001f || Mathf.Abs(points[count - 1].y - original[count - 1]) > .001f)
                    throw new InvalidOperationException("桥坡或地形接坡会抬高固定首尾端点，拒绝。");
                for (int i = 0; i < count; i++)
                {
                    if (wet[i]) continue;
                    float seat = points[i].y + seatOffset;
                    for (int k = -1; k < 16; k++)
                    {
                        var at = XZ(points[i]) + (k < 0 ? Vector2.zero : new Vector2(Mathf.Cos(k * Mathf.PI / 8), Mathf.Sin(k * Mathf.PI / 8)) * halfWidth);
                        if (!surface.TrySample(at.x, at.y, out float ground) || seat - ground > 3.001f)
                            throw new InvalidOperationException($"干岸或陆地绝对座面离地填方超过3m：XZ={at}, seat={seat:F3}, ground={ground:F3}, point={i}。");
                    }
                }
                var arcs = new float[count];
                for (int i = 1; i < count; i++) arcs[i] = arcs[i - 1] + Vector3.Distance(points[i - 1], points[i]);
                crossings = spans.Select(span => new BridgeCrossing {
                    fromArc = arcs[span.from], toArc = arcs[span.to], fromWorld = points[span.from] + offset, toWorld = points[span.to] + offset,
                    maximumWaterWorldY = span.water + offset.y, minimumClearance = Enumerable.Range(span.from, span.to - span.from + 1).Min(i => points[i].y + seatOffset - deckDepth - girderDepth - span.water),
                    deckDepth = deckDepth, girderDepth = girderDepth }).ToArray();
                if (crossings.Any(b => b.toArc - b.fromArc > 80 || b.minimumClearance < waterClearance - .001f))
                    throw new InvalidOperationException("桥段实际3D跨度或梁底通水净空失败。");
                void Raise(int i, float y) { var p = points[i]; p.y = Mathf.Max(p.y, y); points[i] = p; }
            }
            public void Validate(List<Vector3> points, RouteDocument doc)
            {
                progress.Stage("最终0.25m折线与完整足印验证");
                if (points.Count < 3 || Vector3.Distance(points[0], junction.world - offset) > .001f || Vector3.Distance(points[points.Count - 1], end) > .001f)
                    throw new InvalidOperationException("首尾端点契约失败。");
                if (Vector3.Angle(points[1] - points[0], junction.tangent) > 3 || Vector2.Angle(XZ(points[points.Count - 1] - points[points.Count - 2]), terminalHeading) > 3)
                    throw new InvalidOperationException("首尾接入切向误差超过3度。");
                doc.protectedBasinRadiusMeters = basinRadius; doc.protectedBasinCentre = new Vector3(basin.x, 0, basin.y) + offset;
                doc.protectedBasinFingerprint = PcgGenerationFingerprint.HashFile(doc.protectedBasinManifest);
                doc.bridgeCrossings = crossings; doc.bridgeSpans = crossings.Select(b => new Vector2(b.fromArc, b.toArc)).ToArray();
                if (measuredCurvature.Length == 0) measuredCurvature = MeasureCurvature(points);
                doc.minHorizontalRadius = measuredCurvature.Length > 0 ? measuredCurvature.Min(c => c.radiusMeters) : 1e9f;
                doc.tightCurves = measuredCurvature.Where(c => c.radiusMeters < 6).ToArray();
                // A tight smooth scenery bend is measurable, not automatically invalid. Reject actual short kinks and hairpins.
                var kink = measuredCurvature.FirstOrDefault(c => c.halfMeterTurnDegrees > 45 || c.turnDegrees > 100);
                if (kink != null) throw new InvalidOperationException(FormattableString.Invariant($"真实急折/回头：point={kink.pointIndex}, arc={kink.planarArc:F2}m, radius={kink.radiusMeters:F2}m, 4m转角={kink.turnDegrees:F1}度, 1m转角={kink.halfMeterTurnDegrees:F1}度, world={kink.world}"));
                var arcs = new float[points.Count];
                float spatialArc = 0;
                for (int i = 1; i < points.Count; i++)
                {
                    if (i % 500 == 0) progress.Check();
                    var a = points[i - 1]; var b = points[i]; float flat = Vector2.Distance(XZ(a), XZ(b));
                    if (flat < .0001f || !Corridor(XZ(a), XZ(b), out _)) throw new InvalidOperationException(FormattableString.Invariant($"最终走廊逐段净空检查失败：point={i}, world={b + offset}, arc={spatialArc:F2}m，原因={(flat < .0001f ? "近零长度段" : corridorFailure)}。"));
                    float nextArc = spatialArc + Vector3.Distance(a, b);
                    foreach (int id in Footprint(a, b))
                    {
                        var cell = map.Cells[id];
                        if (map.Layout.IsSettlementCell(id) && !(ruinCells.Contains(id) && Gate(new Vector2(cell.X, cell.Z))))
                            throw new InvalidOperationException(FormattableString.Invariant($"最终完整足印碰到聚落预留格：{id}, point={i}, world={b + offset}, arc={spatialArc:F2}m。"));
                        if (cell.HasWater || cell.IsLake)
                        {
                            if (!crossings.Any(c => spatialArc >= c.fromArc - .001f && nextArc <= c.toArc + .001f))
                                throw new InvalidOperationException("湿足印不在显式桥段内：" + id);
                            if (Mathf.Min(a.y, b.y) + seatOffset - deckDepth - girderDepth - WaterHeight(id) < waterClearance - .001f)
                                throw new InvalidOperationException("桥梁最低面通水不足：" + id);
                        }
                    }
                    spatialArc = nextArc;
                    float distance = Vector3.Distance(a, b), grade = Mathf.Abs(b.y - a.y) / flat;
                    if (grade > 1.1f || Mathf.Abs(b.y - a.y) > .65f) throw new InvalidOperationException("最终纵断面出现陡坎，未用悬空或挖山兜底。");
                    doc.maxGrade = Mathf.Max(doc.maxGrade, grade); doc.maxSampleSpacingMeters = Mathf.Max(doc.maxSampleSpacingMeters, distance);
                    arcs[i] = arcs[i - 1] + flat; doc.lengthMeters += distance;
                    int back = i - 1; while (back > 0 && arcs[i] - arcs[back] < 8) back--;
                    if (arcs[i] - arcs[back] >= 7.5f)
                    {
                        float g = Mathf.Abs(points[i].y - points[back].y) / (arcs[i] - arcs[back]);
                        if (g > .30f) throw new InvalidOperationException("最终8m纵断面坡度过大，需另找谷地。");
                        doc.maxEightMeterGrade = Mathf.Max(doc.maxEightMeterGrade, g);
                    }
                }
                if(industrial)
                {
                    float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
                    for(int i=1;i<points.Count;i++)
                    {
                        if(arcs[i]<1)continue;
                        var a=XZ(points[i-1]);var b=XZ(points[i]);var ab=b-a;
                        for(int k=1;k<trunkPoints.Length;k++)
                        {
                            var c=XZ(trunkPoints[k-1]);var d=XZ(trunkPoints[k]);var cd=d-c;
                            if(Mathf.Max(a.x,b.x)<Mathf.Min(c.x,d.x)||Mathf.Min(a.x,b.x)>Mathf.Max(c.x,d.x)||Mathf.Max(a.y,b.y)<Mathf.Min(c.y,d.y)||Mathf.Min(a.y,b.y)>Mathf.Max(c.y,d.y))continue;
                            float denominator=Cross(ab,cd);if(Mathf.Abs(denominator)<.000001f)continue;
                            float t=Cross(c-a,cd)/denominator,u=Cross(c-a,ab)/denominator;
                            if(t>=0&&t<=1&&u>=0&&u<=1)throw new InvalidOperationException("工业线岔出后再次穿过主轨："+(a+t*ab));
                        }
                    }
                }
                // Reject nonlocal self-crossings; ruins/branch scenery must not secretly make a second junction.
                for (int i = 1; i < points.Count; i += 4)
                {
                    if (i % 1000 < 4) progress.Check();
                    for (int k = i + 20; k < points.Count; k += 4)
                        if (arcs[k] - arcs[i] > 20 && Vector2.Distance(XZ(points[i]), XZ(points[k])) < 2 * halfWidth)
                            throw new InvalidOperationException("候选路线折返自交，拒绝。");
                }
            }
        }

        internal sealed class Progress
        {
            readonly string directory; string stage; DateTime nextUi;
            public Progress(string directory) { this.directory = directory; }
            public void Save(string filename, string content) => File.WriteAllText(Path.Combine(directory, filename), content);
            public void Stage(string value)
            {
                stage = value; File.WriteAllText(Path.Combine(directory, "progress.txt"), DateTime.Now.ToString("O") + "\n" + value + "\nTo cancel safely, create cancel.txt in this run directory.");
                Check();
            }
            public void Check()
            {
                if (File.Exists(Path.Combine(directory, "cancel.txt"))) throw new OperationCanceledException();
                if (DateTime.UtcNow < nextUi) return;
                nextUi = DateTime.UtcNow.AddMilliseconds(250);
                if (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar("旧军事支线规划", stage, .5f)) throw new OperationCanceledException();
            }
        }
        sealed class BoundsIndex
        {
            public Bounds LastBounds { get; private set; }
            readonly Dictionary<Vector2Int, List<Bounds>> bins = new Dictionary<Vector2Int, List<Bounds>>();
            static Vector2Int Bin(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / 32), Mathf.FloorToInt(p.y / 32));
            public void AddRange(IEnumerable<Bounds> bounds) { foreach (var b in bounds) Add(b); }
            public void Add(Bounds b)
            {
                var lo = Bin(XZ(b.min)); var hi = Bin(XZ(b.max));
                for (int x = lo.x; x <= hi.x; x++) for (int z = lo.y; z <= hi.y; z++)
                { var key = new Vector2Int(x, z); if (!bins.TryGetValue(key, out var list)) bins[key] = list = new List<Bounds>(); list.Add(b); }
            }
            public bool Near(Vector2 p, float margin)
            {
                var lo = Bin(p - Vector2.one * margin); var hi = Bin(p + Vector2.one * margin);
                for (int x = lo.x; x <= hi.x; x++) for (int z = lo.y; z <= hi.y; z++)
                    if (bins.TryGetValue(new Vector2Int(x, z), out var list)) foreach (var b in list)
                        if (p.x >= b.min.x - margin && p.x <= b.max.x + margin && p.y >= b.min.z - margin && p.y <= b.max.z + margin) { LastBounds = b; return true; }
                return false;
            }
        }
        sealed class RailIndex
        {
            struct Edge { public Vector2 a, b; public bool trunk; public float s0, s1; public string id; }
            public string LastReason { get; private set; }
            readonly Dictionary<Vector2Int, List<Edge>> bins = new Dictionary<Vector2Int, List<Edge>>();
            static Vector2Int Bin(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / 12), Mathf.FloorToInt(p.y / 12));
            public void Add(IReadOnlyList<Vector3> points, string id, bool trunk)
            {
                float arc = 0;
                for (int i = 1; i < points.Count; i++)
                {
                    float next = arc + Vector3.Distance(points[i - 1], points[i]);
                    var e = new Edge { a = XZ(points[i - 1]), b = XZ(points[i]), trunk = trunk, s0 = arc, s1 = next, id = id }; arc = next;
                    var a = Bin(Vector2.Min(e.a, e.b)); var b = Bin(Vector2.Max(e.a, e.b));
                    for (int x = a.x; x <= b.x; x++) for (int z = a.y; z <= b.y; z++)
                    { var key = new Vector2Int(x, z); if (!bins.TryGetValue(key, out var list)) bins[key] = list = new List<Edge>(); list.Add(e); }
                }
            }
            public bool Near(Vector2 p, float radius, float junctionArc)
            {
                var lo = Bin(p - Vector2.one * radius); var hi = Bin(p + Vector2.one * radius);
                for (int x = lo.x; x <= hi.x; x++) for (int z = lo.y; z <= hi.y; z++)
                    if (bins.TryGetValue(new Vector2Int(x, z), out var list)) foreach (var edge in list)
                    {
                        if (edge.trunk && !float.IsNaN(junctionArc) && edge.s0 >= junctionArc - 45 && edge.s1 <= junctionArc + 45) continue;
                        var d = edge.b - edge.a; float t = d.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(p - edge.a, d) / d.sqrMagnitude) : 0;
                        float distance = Vector2.Distance(p, edge.a + d * t);
                        if (distance < radius) { LastReason = edge.id + ", actual=" + distance + "m, required=" + radius + "m, railArc=" + (edge.s0 + (edge.s1 - edge.s0) * t); return true; }
                    }
                return false;
            }
        }
        static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);
    }
}
