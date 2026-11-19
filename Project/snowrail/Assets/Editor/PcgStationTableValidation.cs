using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    public static class PcgStationTableValidation
    {
        [Serializable] sealed class Station
        {
            public string siteId = "fixture-town", stationId = "fixture-stop", pathId = "fixture:a", name = "Fixture";
            public int centerCell = 528, direction = 1;
            public float stopS = 10, platformStartS = 1, platformEndS = 19, platformSurfaceAboveRail = .18f;
            public bool terminal = true;
        }
        [Serializable] sealed class StationFile
        {
            public string mapRevision = "station-fixture", pHash;
            public float railTopOffset = RailCurveContract.RailTopOffset;
            public Station[] stations = { new Station() };
        }
        const string Folder = "Library/P1StationTableEvidence";
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Use the independent validation project.");
                var map = SettlementGenerationPreview.PreviewMap(0);
                var file = new RailCurveFile { schemaVersion = RailCurveContract.SchemaVersion, map = "fixture", cols = map.Cols, rows = map.Rows,
                    cellW = map.CellW, rootOffset = new float[3], railTopOffset = RailCurveContract.RailTopOffset, step = 20, blend = 1,
                    alignment = "continuous", algorithm = "test:straight", terrainRevision = "station-fixture", curves = new[] {
                        new RailCurve { pathId = "fixture:a", length = 20, step = 20, p = new float[] {0,1,0,20,1,0}, t = new float[] {1,0,1,0} },
                        new RailCurve { pathId = "fixture:b", length = 20, step = 20, p = new float[] {0,1,5,20,1,5}, t = new float[] {1,0,1,0} } } };
                // Synthetic fixture only, in Library. This never publishes or signs P1/world data.
                file.pHash = RailCurveContract.HashPackage(file.curves);
                file.signature = RailCurveContract.SignPublished(RailCurveContract.Compute(map, file.step, file.blend, 0, 0, Vector3.zero),
                    file.pHash, file.algorithm, file.terrainRevision);
                string curvePath = Path.GetFullPath(Folder + "/fixture-curves.json");
                File.WriteAllText(curvePath, JsonUtility.ToJson(file));
                var rail = RailCurveSource.Load(map, curvePath);
                if (!rail.IsValid) throw new Exception("Synthetic verified curve fixture failed: " + rail.Reject);
                string path = Path.GetFullPath(Folder + "/fixture-stations.json");
                PcgStationTable Load(StationFile stations)
                {
                    File.WriteAllText(path, JsonUtility.ToJson(stations));
                    return PcgStationTable.Load(path, map, rail, "station-fixture");
                }
                StationFile New() => new StationFile { pHash = file.pHash };
                var accepted = Load(New());
                var changedHeight = New(); changedHeight.stations[0].platformSurfaceAboveRail = .25f;
                var changed = Load(changedHeight);
                if (string.IsNullOrEmpty(accepted.SourceHash) || accepted.SourceHash == changed.SourceHash || accepted.SourceHash != Load(New()).SourceHash)
                    throw new Exception("Station source fingerprint must detect platform changes and remain stable for unchanged input");
                if (accepted.Stations.Count != 1 || accepted.Stations[0].CenterCell != 528 || !accepted.Stations[0].Terminal || accepted.Stations[0].StopS != 10 || accepted.Stations[0].PlatformSurfaceAboveRail != .18f)
                    throw new Exception("Accepted station values differ from source");
                try { ((IList<PcgWorldStation>)accepted.Stations).Clear(); throw new Exception("Station query exposes mutable list"); }
                catch (NotSupportedException) { }
                int rejected = 0;
                void Reject(Action<StationFile> change, string label)
                {
                    var data = New(); change(data);
                    try { Load(data); }
                    catch (InvalidDataException) { rejected++; return; }
                    throw new Exception("Accepted invalid station input: " + label);
                }
                Reject(s => s.pHash = "", "missing curve binding");
                Reject(s => s.pHash = "wrong", "stale curve binding");
                Reject(s => s.mapRevision = "old", "stale terrain");
                Reject(s => s.railTopOffset = 1, "rail elevation mismatch");
                Reject(s => s.stations[0].centerCell = -1, "unknown settlement");
                Reject(s => s.stations[0].pathId = "unknown", "unknown path");
                Reject(s => s.stations[0].stopS = 30, "out-of-track stop");
                Reject(s => s.stations[0].platformEndS = 21, "out-of-track platform");
                Reject(s => s.stations[0].direction = 0, "invalid direction");
                Reject(s => s.stations[0].platformSurfaceAboveRail = -1, "invalid platform height");
                Reject(s => s.stations = new[] {s.stations[0],s.stations[0]}, "duplicate station identity");
                // A missing field is distinct from an explicitly configured zero-height platform.
                var missingHeight = System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(New()),
                    ",\"platformSurfaceAboveRail\":[^,}]+", "");
                File.WriteAllText(path, missingHeight);
                bool missingRejected = false;
                try { PcgStationTable.Load(path, map, rail, "station-fixture"); }
                catch (InvalidDataException) { missingRejected = true; rejected++; }
                if (!missingRejected) throw new Exception("Accepted absent per-station platform height as zero");
                if (accepted.Stations.Count != 1 || accepted.Stations[0].StopS != 10) throw new Exception("Existing snapshot changed after later reads");
                File.WriteAllText(Folder + "/verified.txt", "PASS: synthetic two-path signed input accepted by real curve reader; immutable station snapshot and centerCell mapping; " + rejected +
                    " invalid station bundles rejected.\nSynthetic fixture only, not acceptance of the formal P1 publication or actual train initialization.\n");
                EditorApplication.Exit(0);
            }
            catch (Exception error) { File.WriteAllText(Folder + "/verified.txt", "FAIL\n" + error); EditorApplication.Exit(1); }
        }
    }
}
