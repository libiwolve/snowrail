using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Explicit frozen-preview planning only. No appearance registration, formal world build or source edits.</summary>
    public static class PcgTownSitingReview
    {
        [Serializable] sealed class Stations { public Station[] stations; public string pHash, mapRevision; }
        [Serializable] sealed class Station { public string siteId, stationId, pathId, name; public int centerCell, direction; public bool terminal; public float stopS, platformStartS, platformEndS; }
        static string Folder => Environment.GetCommandLineArgs().Contains("-sitingPlatforms") ? "Library/P1StationPlatformEvidence" : "Library/P1TownSitingEvidence";

        // Independent of the historical batch-only geometry review below.
        [MenuItem("Snowrail/聚落/选址参考：正常旅程约五分钟")]
        public static void ShowNormalJourneySpacing()
        {
            var source = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var normal = AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(PcgTrainJourneyScene.ProfilePath);
            if (!source || !source.world || !source.world.mapSource || !normal || normal.useDemoTiming)
                throw new InvalidDataException("缺少现役世界或正常旅程配置；不使用课堂车速代替。");
            normal.Validate();
            string ReadWorldFile(string relative)
            {
                var root = Path.GetFullPath(Application.streamingAssetsPath);
                var path = Path.GetFullPath(Path.Combine(root, relative));
                if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("曲线/站表路径不在 StreamingAssets 内。");
                return File.ReadAllText(path);
            }
            var table = JsonUtility.FromJson<Stations>(ReadWorldFile(source.world.stationFile));
            var rail = JsonUtility.FromJson<RailCurveFile>(ReadWorldFile(source.world.curveFile));
            if (rail?.curves == null || table?.stations == null || string.IsNullOrEmpty(rail.pHash) ||
                rail.mapRevision != source.world.mapSource.Revision || rail.mapRevision != table.mapRevision ||
                !string.Equals(rail.pHash, table.pHash, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(rail.pHash, RailCurveContract.HashPackage(rail.curves), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("现役地图、曲线或停站表版本不一致。");
            // PcgTrainJourney currently operates precisely the configured departure and arrival.
            var first = table.stations.Single(x => x.stationId == normal.departureStationId);
            var last = table.stations.Single(x => x.stationId == normal.arrivalStationId);
            var track = rail.curves.Single(x => x.pathId == first.pathId);
            if (last.pathId != first.pathId || first.direction != 1 || last.direction != 1 || !last.terminal ||
                !(first.stopS >= 0 && last.stopS > first.stopS && last.stopS <= track.length))
                throw new InvalidDataException("正常旅程两端不在同一条正向运营线，或停车弧长无效。");
            float span = last.stopS - first.stopS, spacing = 300f * normal.speed;
            float next = first.stopS + spacing, extension = last.stopS + spacing;
            var lines = new StringBuilder("正常旅程 · 约五分钟选址参考（沿轨弧长；无硬配额）\n");
            lines.AppendLine($"已列入运营：{first.name}（{first.stationId}，格 {first.centerCell}，s={first.stopS:F2} m） → {last.name}（{last.stationId}，格 {last.centerCell}，s={last.stopS:F2} m）。");
            lines.AppendLine($"线路 {track.pathId}，站间 {span:F2} m / 正常巡航 {normal.speed:F2} m/s ≈ {span/normal.speed/60f:F2} 分钟；不含进站制动、停靠或下车时间。");
            lines.AppendLine($"从起点沿轨行驶约 5 分钟：{spacing:F1} m，参考 s={next:F2} m；此处与已设终点相距 {Mathf.Abs(last.stopS-next):F2} m，终点在参考位{(last.stopS>=next ? "之后" : "之前")}。参考位不标为新站。");
            lines.AppendLine(extension > track.length
                ? $"从终点继续：下一处约五分钟参考 s={extension:F2} m，超出现有曲线尾端 {extension-track.length:F2} m；现线没有该候选。"
                : $"从终点继续：下一处约五分钟参考 s={extension:F2} m，在曲线内、当前旅程外，需独立评估是否延伸运营。");
            if (source.places && source.places.document)
            {
                var places = JsonUtility.FromJson<PcgPlaceDocument>(source.places.document.text);
                if (places?.places == null) throw new InvalidDataException("现役外部地点文件缺失地点数组。");
                lines.AppendLine("不计为本趟运营停站的外部地点：" + string.Join("、", places.places.Where(p => p.centerCell != first.centerCell && p.centerCell != last.centerCell).Select(p => p.id)) + "。");
            }
            lines.Append("此处的已设站指正常旅程的出发/抵达配置，不代表交易或互动玩法已接通。支线展示、沿途小景与零散住宅不会增加计数；选址仍须另审自然条件与线路可达性。");
            Debug.Log(lines.ToString());
        }

        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Run planning in the independent validation project.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                byte[] curveBytes = File.ReadAllBytes(Argument("-sitingCurve"));
                byte[] stationBytes = File.ReadAllBytes(Argument("-sitingStations"));
                var file = JsonUtility.FromJson<RailCurveFile>(Encoding.UTF8.GetString(curveBytes));
                var stations = JsonUtility.FromJson<Stations>(Encoding.UTF8.GetString(stationBytes));
                if (file.curves.Length != 1 || stations.stations.Length != 2) throw new Exception("Expected the explicit two-endpoint P1 planning fixture");
                var requests = PcgP1TownAssets.Ensure();
                var profile = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var map = profile.world.LoadMapData();
                var root = new Vector3(file.rootOffset[0], file.rootOffset[1], file.rootOffset[2]);
                var curve = file.curves[0]; var points = new Vector3[curve.p.Length / 3];
                for (int i = 0; i < points.Length; i++) points[i] = new Vector3(curve.p[3*i], curve.p[3*i+1], curve.p[3*i+2]) - root;
                // Test-only fixture injection; formal builders use PcgWorldRecipe.LoadFinalRail instead.
                typeof(MapData).GetProperty("Placement").SetValue(map,
                    new PcgPlacementMask(map, map.Layout, profile.world.settings.clearance, new[] { points }));
                var spline = new TrainRailSpline(points, curve.step, 1, 0, 0, 0);
                bool platforms = Environment.GetCommandLineArgs().Contains("-sitingPlatforms");
                var report = new StringBuilder("PLANNING ONLY: explicit frozen preview, not accepted as formal rail. Town source assets unchanged.\n");
                report.AppendLine("CurveSHA256=" + Hash(curveBytes)); report.AppendLine("StationsSHA256=" + Hash(stationBytes));
                bool allPassed = true;
                for (int index = 0; index < stations.stations.Length; index++)
                {
                    var station = stations.stations[index]; int site = index == 0 ? 76851 : 460694;
                    if (station.siteId != (index == 0 ? "p1-west" : "p1-east") || station.pathId != curve.pathId)
                        throw new Exception("Planning fixture endpoint identity changed; supply explicit new mapping");
                    var request = requests.Single(r => r.siteId == site);
                    foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(go);
                    // Planning anchor at the middle of the currently agreed five-car, 4.2-spacing convoy.
                    float middleS = station.stopS - 8.4f;
                    var anchor = spline.PositionAt(middleS);
                    var direction = spline.PositionAt(middleS + .5f) - spline.PositionAt(middleS - .5f);
                    try
                    {
                        var platform = platforms ? new PcgStationPlatformBuilder.Site { spline = spline,
                            start = station.platformStartS, end = station.platformEndS, railTopOffset = file.railTopOffset, profile = profile.stationPlatform } : null;
                        using (var result = SettlementSiting.Fit(request, map, profile.townSiting, anchor, direction, platform))
                        {
                            var reserved = PcgFootprintCells.Cover(map, result.built.footprints, map.Layout.Footprint(site));
                            report.AppendLine($"SITE {site}: LAYOUT FIT dry-land/rail/building/lane/entrance checks; Attempts={result.attempts}; Offset={result.request.offset:F3}; Yaw={result.request.orientation:F3}; ReservationCells={reserved.Length}");
                            File.WriteAllText(Folder + "/proposal-" + site + ".json", JsonUtility.ToJson(result.request, true));
                            if (platforms) report.AppendLine(PcgStationPlatformValidation.Check(result.platform, platform, station.stopS));
                            Capture(result.built.root, map, profile, points, site);
                        }
                    }
                    catch (InvalidOperationException error) { allPassed = false; report.AppendLine("SITE " + site + ": VALIDATION FAILED\n" + error.Message); }
                }
                report.AppendLine("Formal signed-rail validation and appearance registration still required. Platform/access checks run only with -sitingPlatforms.");
                File.WriteAllText(Folder + "/report.txt", report.ToString()); EditorApplication.Exit(allPassed ? 0 : 1);
            }
            catch (Exception error) { File.WriteAllText(Folder + "/report.txt", "REVIEW ERROR\n" + error); EditorApplication.Exit(1); }
        }

        static void Capture(GameObject town, MapData map, PcgWorldPresentation profile, Vector3[] points, int site)
        {
            var bounds = SettlementCompositionBaker.BoundsOf(town);
            int col = Mathf.RoundToInt(bounds.center.x / map.CellW), row = Mathf.RoundToInt(bounds.center.z / 1.5f);
            int size = profile.chunkCells, cx = col / size, rz = row / size;
            for (int z = Math.Max(0, rz-1); z <= Math.Min((map.Rows-1)/size, rz+1); z++)
            for (int x = Math.Max(0, cx-1); x <= Math.Min((map.Cols-1)/size, cx+1); x++)
            {
                var ground = new GameObject("Local authoritative terrain");
                ground.AddComponent<MeshFilter>().sharedMesh = PcgWorldTerrainGeometry.Detail(map, profile, x*size, z*size, "Town terrain");
                ground.AddComponent<MeshRenderer>().sharedMaterial = profile.terrainMaterial;
            }
            var camera = new GameObject("Town planning camera").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 18;
            camera.transform.position = bounds.center + new Vector3(15, 28, -25); camera.transform.LookAt(bounds.center);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(45,-25,0);
            RenderSettings.ambientLight = new Color(.65f,.72f,.78f);
            var line = new GameObject("Preview route centerline only").AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.positionCount = points.Length; line.SetPositions(points);
            line.startWidth = line.endWidth = .12f;
            var ink = new Material(Shader.Find("Universal Render Pipeline/Unlit")); ink.SetColor("_BaseColor", new Color(.2f,.24f,.25f)); line.sharedMaterial = ink;
            var target = RenderTexture.GetTemporary(1280,720,24); var previous = RenderTexture.active;
            var texture = new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0,0,1280,720),0,0); texture.Apply();
                File.WriteAllBytes(Folder + "/town-" + site + ".png",texture.EncodeToPNG());
            }
            finally { camera.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(texture); }
        }

        static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args,name);
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Supply " + name + " frozen input");
            return args[index+1];
        }
        static string Hash(byte[] bytes) { using (var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
    }
}
