using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.PCG
{
    public sealed class PcgWorldStation
    {
        public readonly string SiteId, StationId, PathId, Name;
        public readonly int CenterCell, Direction;
        public readonly float StopS, PlatformStartS, PlatformEndS, PlatformSurfaceAboveRail;
        public readonly bool Terminal;
        internal PcgWorldStation(PcgStationTable.Entry entry)
        {
            SiteId = entry.siteId; StationId = entry.stationId; PathId = entry.pathId; Name = entry.name;
            CenterCell = entry.centerCell; Direction = entry.direction; StopS = entry.stopS;
            PlatformStartS = entry.platformStartS; PlatformEndS = entry.platformEndS; Terminal = entry.terminal;
            PlatformSurfaceAboveRail = entry.platformSurfaceAboveRail;
        }
    }

    /// <summary>Station data bound to one verified final curve and terrain revision, with immutable query results.</summary>
    public sealed class PcgStationTable
    {
        [Serializable] internal sealed class Entry
        {
            public string siteId, stationId, pathId, name, mapRevision;
            public int centerCell = -1, direction;
            public float stopS, platformStartS, platformEndS;
            public float platformSurfaceAboveRail = float.NaN;
            public bool terminal;
        }
        [Serializable] sealed class FileData
        {
            public string mapRevision, pHash;
            public float railTopOffset;
            public Entry[] stations;
        }
        public IReadOnlyList<PcgWorldStation> Stations { get; private set; }
        public string MapRevision { get; private set; }
        public string CurvePointsHash { get; private set; }
        public string SourceHash { get; private set; }

        public static PcgStationTable Load(string path, MapData map, RailCurveSource rail, string terrainRevision)
        {
            if (map == null || map.Settlements == null || rail == null || !rail.IsValid ||
                string.IsNullOrWhiteSpace(rail.File.signature) || string.IsNullOrWhiteSpace(rail.File.pHash) || string.IsNullOrWhiteSpace(terrainRevision))
                throw new InvalidDataException("站区需要已验签的最终点数组、统一聚落信息和明确地形版本。");
            string text = System.IO.File.ReadAllText(path);
            var file = JsonUtility.FromJson<FileData>(text);
            if (file == null || file.stations == null || file.stations.Length == 0 || file.mapRevision != terrainRevision ||
                !string.Equals(file.pHash, rail.File.pHash, StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(file.pHash))
                throw new InvalidDataException("站区为空，或其地形版本/最终曲线hash与世界不一致。");
            if (!Finite(file.railTopOffset) || Mathf.Abs(file.railTopOffset - rail.RailTopOffset) > .0001f)
                throw new InvalidDataException("站区与列车的轨面基准不一致。");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var sites = new Dictionary<string, int>(StringComparer.Ordinal);
            var result = new List<PcgWorldStation>();
            foreach (var entry in file.stations)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.stationId) || string.IsNullOrWhiteSpace(entry.siteId) ||
                    string.IsNullOrWhiteSpace(entry.pathId) || !ids.Add(entry.stationId))
                    throw new InvalidDataException("站区身份缺失或stationId重复。");
                if (!map.Settlements.TryGet(entry.centerCell, out _) ||
                    (sites.TryGetValue(entry.siteId, out int cell) && cell != entry.centerCell))
                    throw new InvalidDataException("站区siteId与统一聚落格号映射无效：" + entry.stationId);
                sites[entry.siteId] = entry.centerCell;
                var curve = rail.Find(entry.pathId);
                if (curve == null || !Finite(entry.stopS) || !Finite(entry.platformStartS) || !Finite(entry.platformEndS) ||
                    !Finite(entry.platformSurfaceAboveRail) || entry.platformSurfaceAboveRail < 0 ||
                    entry.platformStartS < 0 || entry.platformEndS > curve.length + .01f || entry.platformStartS >= entry.platformEndS ||
                    entry.stopS < entry.platformStartS || entry.stopS > entry.platformEndS || (entry.direction != 1 && entry.direction != -1) ||
                    (!string.IsNullOrEmpty(entry.mapRevision) && entry.mapRevision != terrainRevision))
                    throw new InvalidDataException("站区弧长、方向或版本无效：" + entry.stationId);
                result.Add(new PcgWorldStation(entry));
            }
            string sourceHash;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                sourceHash = BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-", "");
            return new PcgStationTable { Stations = result.AsReadOnly(), MapRevision = file.mapRevision, CurvePointsHash = file.pHash, SourceHash = sourceHash };
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
