using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.PCG
{
    [CreateAssetMenu(menuName = "Snowrail/PCG/世界数据配方")]
    public sealed class PcgWorldRecipe : ScriptableObject
    {
        public PcgMapSource mapSource;
        public PcgSettings settings;
        public string curveFile;
        public string stationFile;

        public PcgStationTable LoadStations(MapData data, RailCurveSource rail)
        {
            if (string.IsNullOrWhiteSpace(stationFile) || !mapSource) throw new InvalidOperationException("未绑定站区或地图输入。");
            string root = Path.GetFullPath(Application.streamingAssetsPath);
            string path = Path.GetFullPath(Path.Combine(root, stationFile));
            if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("站区文件必须位于StreamingAssets内。");
            return PcgStationTable.Load(path, data, rail, mapSource.Revision);
        }

        /// <summary>Prepares the shared logical world before any visual layer is built.</summary>
        public MapData LoadMapData()
        {
            if (!mapSource || !settings || !settings.climate || !settings.biome || !settings.water ||
                !settings.layoutSource || !settings.clearance)
                throw new InvalidOperationException(name + ": 世界输入或自然/布局配置不完整。");
            var data = mapSource.Load();
            PcgClimate.Apply(data, settings.climate);
            PcgLakeBasin.Apply(data, settings);
            PcgBiome.Apply(data, settings.biome);
            PcgLayoutPreparation.Apply(data, settings);
            if (settings.resource && settings.resource.applyOnLoad) PcgResource.Apply(data, settings.resource, settings.biome);
            return data;
        }

        /// <summary>No fallback anchors: final track, vegetation and buildings use this verified world.</summary>
        public RailCurveSource LoadFinalRail(MapData data)
        {
            if (data == null || data.Layout == null) throw new ArgumentException("先加载配方的统一地图与布局。");
            if (string.IsNullOrWhiteSpace(curveFile) || string.IsNullOrWhiteSpace(stationFile))
                throw new InvalidOperationException(name + ": 未绑定最终曲线和站区文件。");
            var source = RailCurveSource.Load(data, curveFile);
            if (!source.IsValid || string.IsNullOrWhiteSpace(source.File.signature))
                throw new InvalidDataException(name + ": 最终曲线尚未通过同源校验。" + source.Reject);
            if (Vector3.Distance(source.RootOffset, mapSource.RootOffset) > .001f)
                throw new InvalidDataException(name + ": 曲线与地图归档的原点不一致。");
            var paths = new List<Vector3[]>();
            foreach (var curve in source.Curves)
            {
                var points = new Vector3[curve.p.Length / 3];
                for (int i = 0; i < points.Length; i++)
                    points[i] = new Vector3(curve.p[i * 3], curve.p[i * 3 + 1], curve.p[i * 3 + 2]) - source.RootOffset;
                paths.Add(points);
            }
            foreach(var branch in data.Branches)
            {
                var points=new Vector3[branch.LocalPoints.Count];
                for(int i=0;i<points.Length;i++)points[i]=branch.LocalPoints[i];
                paths.Add(points);
            }
            data.Placement = new PcgPlacementMask(data, data.Layout, settings.clearance, paths);
            return source;
        }
    }
}
