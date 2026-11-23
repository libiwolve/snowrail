using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [Serializable]
    public sealed class PcgMapArchiveManifest
    {
        public int schemaVersion, cols, rows;
        public string mapRevision, sourceSha256;
        public float cellW, relief;
        public float[] rootOffset;
        public PcgMapArchiveChunk[] chunks;
    }

    [Serializable]
    public sealed class PcgMapArchiveChunk
    {
        public string file, sha256;
        public int col, row, columns, rows, decodedBytes;
    }

    /// <summary>Reads a complete authoritative map from bounded lossless input chunks for generation.
    /// Rendering residency is managed separately; this does not claim to stream logical map cells.</summary>
    public static class PcgMapArchive
    {
        const int MaxDecodedChunk = 16 * 1024 * 1024;

        public static PcgMapArchiveManifest ReadManifest(string path)
        {
            var manifest = JsonUtility.FromJson<PcgMapArchiveManifest>(File.ReadAllText(path, Encoding.UTF8));
            if (manifest == null || manifest.schemaVersion != 1 || string.IsNullOrWhiteSpace(manifest.mapRevision) ||
                manifest.cols <= 0 || manifest.rows <= 0 || (long)manifest.cols * manifest.rows > 4000000 ||
                !Finite(manifest.cellW) || manifest.cellW <= 0 || !Finite(manifest.relief) ||
                manifest.chunks == null || manifest.chunks.Length == 0 ||
                manifest.rootOffset == null || manifest.rootOffset.Length != 3)
                throw new InvalidDataException("Invalid map archive manifest: " + path);
            foreach (float value in manifest.rootOffset) if (!Finite(value)) throw new InvalidDataException("Nonfinite root offset");
            return manifest;
        }

        public static MapData Load(string manifestPath)
        {
            var manifest = ReadManifest(manifestPath);
            string folder = Path.GetDirectoryName(Path.GetFullPath(manifestPath));
            var cells = new MapCellDto[checked(manifest.cols * manifest.rows)];
            int decodedCapacity = 0;
            foreach (var chunk in manifest.chunks)
            {
                if (chunk == null || chunk.decodedBytes <= 0 || chunk.decodedBytes > MaxDecodedChunk)
                    throw new InvalidDataException("Invalid map chunk decoded size");
                decodedCapacity = Math.Max(decodedCapacity, chunk.decodedBytes);
            }
            // One bounded scratch array per load. The returned text owns its data,
            // so later chunks cannot change DTOs already parsed from earlier chunks.
            var decoded = new byte[decodedCapacity];
            int count = 0;
            foreach (var chunk in manifest.chunks)
            {
                if (chunk.columns <= 0 || chunk.rows <= 0 || chunk.col < 0 || chunk.row < 0 ||
                    (long)chunk.col + chunk.columns > manifest.cols || (long)chunk.row + chunk.rows > manifest.rows ||
                    chunk.decodedBytes <= 0 || chunk.decodedBytes > MaxDecodedChunk)
                    throw new InvalidDataException("Invalid map chunk bounds");
                string path = Path.GetFullPath(Path.Combine(folder, chunk.file));
                if (!path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Map chunk is outside the archive");
                var dto = JsonUtility.FromJson<MapDataDto>(ReadChunk(path, chunk, decoded));
                if (dto?.cells == null || dto.cells.Length != (long)chunk.columns * chunk.rows)
                    throw new InvalidDataException("Map chunk cell count mismatch: " + chunk.file);
                foreach (var cell in dto.cells)
                {
                    if (cell == null || cell.i < 0 || cell.i >= cells.Length || cells[cell.i] != null)
                        throw new InvalidDataException("Duplicate, missing or out-of-range cell ID");
                    int row = cell.i / manifest.cols, col = cell.i % manifest.cols;
                    if (row < chunk.row || row >= chunk.row + chunk.rows || col < chunk.col || col >= chunk.col + chunk.columns ||
                        !Finite(cell.x) || !Finite(cell.z) || !Finite(cell.h) || !Finite(cell.moi) || !Finite(cell.frst) || !Finite(cell.geo))
                        throw new InvalidDataException("Invalid cell geometry or chunk membership: " + cell.i);
                    if (cell.nb == null) throw new InvalidDataException("Missing cell neighbour list: " + cell.i);
                    foreach (int neighbour in cell.nb) if (neighbour < 0 || neighbour >= cells.Length)
                        throw new InvalidDataException("Invalid neighbour ID: " + cell.i);
                    cells[cell.i] = cell; count++;
                }
            }
            if (count != cells.Length) throw new InvalidDataException("Archive does not cover the complete world");
            return new MapData(new MapDataDto { grid = manifest.cols, cols = manifest.cols, rows = manifest.rows,
                cellW = manifest.cellW, relief = manifest.relief, cells = cells });
        }

        static string ReadChunk(string path, PcgMapArchiveChunk chunk, byte[] decoded)
        {
            using (var file = File.OpenRead(path))
            {
                if (file.Length > MaxDecodedChunk) throw new InvalidDataException("Oversized compressed map chunk");
                using (var sha = SHA256.Create())
                {
                    string digest = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
                    if (!string.Equals(digest, chunk.sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Map chunk hash mismatch: " + chunk.file);
                }
                file.Position = 0;
                using (var gzip = new GZipStream(file, CompressionMode.Decompress))
                {
                    int total = 0;
                    while (total < chunk.decodedBytes)
                    {
                        int read = gzip.Read(decoded, total, chunk.decodedBytes - total);
                        if (read == 0) break;
                        total += read;
                    }
                    if (total != chunk.decodedBytes) throw new InvalidDataException("Map chunk decoded size mismatch");
                    if (gzip.ReadByte() != -1) throw new InvalidDataException("Map chunk expands beyond declared size");
                    return Encoding.UTF8.GetString(decoded, 0, total);
                }
            }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
