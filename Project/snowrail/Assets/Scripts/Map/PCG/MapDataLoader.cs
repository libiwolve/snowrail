using System.IO;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 只干一件事：把 JSON 变成 MapData。
    /// 将来 evan 的 C# 生成器接手时，**只换这一个文件**（读 JSON → 读 ScriptableObject），
    /// 上面的两个 Builder 一行都不用改。
    /// </summary>
    public static class MapDataLoader
    {
        // 128×128 大图（16384 格，2026-10-30 换）：为了能放下 10 个村落。
        // 想回 64×64 就把这里填回 "map_winter16.json" —— ★同时要把 PcgBiome.asset 的两条阈值改回去
        // （碎石坡 minSlope 1.00 → 2.00、地热温泉温度下界 4 → 1），坡度与温度的量级是配地图尺寸的。
        public const string DefaultFileName = "map_winter128.json";

        /// <summary>StreamingAssets 下的默认路径（编辑器与打包后都成立）。</summary>
        public static string DefaultPath
        {
            get { return Path.Combine(Application.streamingAssetsPath, DefaultFileName); }
        }

        public static MapData LoadFromStreamingAssets()
        {
            return Load(DefaultPath);
        }

        public static MapData Load(string absolutePath)
        {
            if (!File.Exists(absolutePath))
            {
                Debug.LogError("[PCG] 找不到地图数据：" + absolutePath);
                return null;
            }

            string json = File.ReadAllText(absolutePath, System.Text.Encoding.UTF8);
            MapDataDto dto = JsonUtility.FromJson<MapDataDto>(json);
            if (dto == null || dto.cells == null || dto.cells.Length == 0)
            {
                Debug.LogError("[PCG] 解析失败或 cells 为空：" + absolutePath);
                return null;
            }

            var data = new MapData(dto);
            Debug.Log(string.Format(
                "[PCG] 读到地图：{0}×{1} 格（{2} 个 cell），格宽 {3:F4}，高差 {4:F2}~{5:F2}",
                data.Grid, data.Grid, data.Cells.Length, data.CellW, data.MinHeight, data.MaxHeight));
            return data;
        }
    }
}
