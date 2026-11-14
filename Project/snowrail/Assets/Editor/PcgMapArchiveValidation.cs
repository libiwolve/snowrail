using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    public static class PcgMapArchiveValidation
    {
        public static void Run()
        {
            Directory.CreateDirectory("Library/MapArchiveEvidence");
            try
            {
                var args = Environment.GetCommandLineArgs(); int source = Array.IndexOf(args, "-mapOriginal");
                if (source < 0 || source + 1 >= args.Length) throw new ArgumentException("Supply -mapOriginal for full source equivalence validation");
                int archive = Array.IndexOf(args, "-mapArchive");
                string manifest = archive >= 0 && archive + 1 < args.Length ? args[archive + 1] : "Assets/StreamingAssets/MapArchives/P1/manifest.json";
                var metadata = PcgMapArchive.ReadManifest(manifest);
                using (var sha = SHA256.Create()) using (var input = File.OpenRead(args[source + 1]))
                    if (!string.Equals(BitConverter.ToString(sha.ComputeHash(input)).Replace("-", ""), metadata.sourceSha256, StringComparison.OrdinalIgnoreCase))
                        throw new Exception("Archive source fingerprint differs from supplied original");
                var timer = System.Diagnostics.Stopwatch.StartNew();
                var packed = PcgMapArchive.Load(manifest); timer.Stop();
                var original = MapDataLoader.Load(args[source + 1]);
                if (original == null || original.Cols != packed.Cols || original.Rows != packed.Rows || original.CellW != packed.CellW || original.Relief != packed.Relief)
                    throw new Exception("Archive dimensions differ from original data");
                for (int i = 0; i < packed.Cells.Length; i++)
                {
                    var a = original.Cells[i]; var b = packed.Cells[i];
                    if (a.Index != b.Index || a.X != b.X || a.Z != b.Z || a.Height != b.Height || a.Level != b.Level || a.Ice != b.Ice ||
                        a.Flat != b.Flat || a.Band != b.Band || a.Downstream != b.Downstream || a.Moisture != b.Moisture || a.Forest != b.Forest ||
                        a.Terrain != b.Terrain || a.Geo != b.Geo || a.WaterDist != b.WaterDist || a.WaterWidth != b.WaterWidth || !a.Neighbours.SequenceEqual(b.Neighbours))
                        throw new Exception("Source cell differs after chunk loading: " + i);
                }
                // Exercise the real natural preparation on both inputs, without republishing a candidate map.
                var profile = AssetDatabase.LoadAssetAtPath<Snowrail.Map.Presentation.PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                if (!profile || !profile.world || !profile.world.settings) throw new Exception("World preparation settings missing");
                var settings = profile.world.settings;
                foreach (var map in new[] { original, packed })
                {
                    PcgClimate.Apply(map, settings.climate);
                    PcgLakeBasin.Apply(map, settings);
                    PcgBiome.Apply(map, settings.biome);
                }
                for (int i = 0; i < packed.Cells.Length; i++)
                {
                    var a = original.Cells[i]; var b = packed.Cells[i];
                    if (PcgWorldTerrainGeometry.Surface(a) != PcgWorldTerrainGeometry.Surface(b) || a.HasWater != b.HasWater || a.IsLake != b.IsLake || a.Terrain != b.Terrain)
                        throw new Exception("Prepared surface differs after archive loading: " + i);
                }
                int rejected = CheckCorruption();
                CheckFinalRailMask();
                File.WriteAllText("Library/MapArchiveEvidence/verified.txt", "PASS: all original fields and neighbours equal for every cell; malformed inputs rejected.\n" +
                    $"Manifest={Path.GetFullPath(manifest)}\nSourceSha256={metadata.sourceSha256}\nRevision={metadata.mapRevision}\nCells={packed.Cells.Length}\nDimensions={packed.Cols}x{packed.Rows}\nArchiveLoadMs={timer.ElapsedMilliseconds}\nPreparedSurfaces=all cells exactly equal\nRejectedCorruptions={rejected}\nFinalCurveClearance=PASS (synthetic fixture only)\nCandidate publication and visual acceptance are separate.\n");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                File.WriteAllText("Library/MapArchiveEvidence/verified.txt", "FAIL\n" + error);
                EditorApplication.Exit(1);
            }
        }

        static int CheckCorruption()
        {
            string folder = "Library/MapArchiveEvidence/fixture";
            Directory.CreateDirectory(folder);
            byte[] decoded = Encoding.UTF8.GetBytes("{\"cells\":[{\"i\":0,\"x\":0,\"z\":0,\"h\":4,\"nb\":[1]},{\"i\":1,\"x\":1.732,\"z\":0,\"h\":5,\"nb\":[0]}]}");
            string chunkPath = Path.Combine(folder, "cells.gz");
            using (var output = File.Create(chunkPath))
            using (var gzip = new GZipStream(output, CompressionMode.Compress)) gzip.Write(decoded, 0, decoded.Length);
            string hash;
            using (var sha = SHA256.Create()) using (var input = File.OpenRead(chunkPath)) hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
            var chunk = new PcgMapArchiveChunk { file = "cells.gz", sha256 = hash, columns = 2, rows = 1, decodedBytes = decoded.Length };
            var manifest = new PcgMapArchiveManifest { schemaVersion = 1, cols = 2, rows = 1, cellW = 1.732f, relief = 6,
                mapRevision = "fixture", rootOffset = new float[3], chunks = new[] { chunk } };
            string path = Path.Combine(folder, "manifest.json");
            File.WriteAllText(path, JsonUtility.ToJson(manifest));
            if (PcgMapArchive.Load(path).Cells.Length != 2) throw new Exception("Valid fixture failed");
            int rejected = 0;
            Action check = () => {
                File.WriteAllText(path, JsonUtility.ToJson(manifest));
                try { PcgMapArchive.Load(path); }
                catch (InvalidDataException) { rejected++; return; }
                throw new Exception("Corrupt archive was accepted");
            };
            chunk.sha256 = "bad"; check(); chunk.sha256 = hash;
            chunk.decodedBytes--; check(); chunk.decodedBytes++;
            manifest.chunks = new[] { chunk, chunk }; check(); manifest.chunks = new[] { chunk };
            manifest.cols = 3; check(); manifest.cols = 2;
            chunk.file = "../escape.gz"; check(); chunk.file = "cells.gz";
            manifest.cellW = 0; check();
            return rejected;
        }

        static void CheckFinalRailMask()
        {
            var cells = new[] { new MapCellDto { i = 0, x = 0, nb = new[] { 1 } }, new MapCellDto { i = 1, x = 2, nb = new[] { 0 } } };
            var map = new MapData(new MapDataDto { cols = 2, rows = 1, cellW = 2, cells = cells });
            var settlements = new SettlementLayer.SettlementDto { level = new int[2], centers = new SettlementLayer.CenterDto[0] };
            var railway = new RailLayer.RailDto { trunk = new[] { new RailLayer.PathDto { p = new[] { 0, 1 } } } };
            var layout = new PcgWorldLayout(map, settlements, railway);
            var settings = ScriptableObject.CreateInstance<PcgClearanceSettings>();
            try
            {
                var legacy = new PcgPlacementMask(map, layout, settings);
                var final = new PcgPlacementMask(map, layout, settings, new[] { new[] { new Vector3(0, 4, 10), new Vector3(2, 4, 10) } });
                if (legacy.RailDistance(1, 0) > .001f || final.RailDistance(1, 10) > .001f || final.RailDistance(1, 0, 12) < 9.99f)
                    throw new Exception("Final clearance reused the legacy centerline");
            }
            finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
    }
}
