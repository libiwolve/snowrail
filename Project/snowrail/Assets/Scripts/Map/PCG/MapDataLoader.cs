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
        // 2026-11-05 换成 256×64 的【横条】图（16384 格，一格 1.73 米 ⇒ 约 443×166 米）：
        // 列车要跑得远，方形图放不下像样的铁路。
        // 想回 128×128 方形图：把 _baseline\before-64x256-1105\map_winter128.json 拷回 StreamingAssets，
        // 现役是 304×216 格（世界 526.5 × 324 米 = 黄金分割比 1.625 : 1，RELIEF 66）。
        // ★ 换地图尺寸必须同时重算所有绝对阈值：PcgBiome.asset 的碎石坡 minSlope、
        //   温泉温度下界、聚落的 capitalCells/townCells —— 它们都是按某一张图的量级定的。
        //   想回旧图就把 _baseline 里对应的那份拷回来并改这一行。
        public const string DefaultFileName = "map_winter304x216.json";

        /// <summary>StreamingAssets 下的默认路径（编辑器与打包后都成立）。</summary>
        public static string DefaultPath
        {
            get { return Path.Combine(Application.streamingAssetsPath, DefaultFileName); }
        }

        /// <summary>
        /// 当前地图的**区域名**，例如 `winter304x216`。
        /// 所有配套数据文件名（`rail_*` / `rail_curve_*` / `settlement_*`）都由它拼出来，
        /// 换一张图只要换 <see cref="DefaultFileName"/>，不用到处改常量。
        /// </summary>
        public static string Region
        {
            get { return RegionOf(DefaultFileName); }
        }

        /// <summary>`map_winter304x216.json` → `winter304x216`（去掉目录、`map_` 前缀与扩展名）。</summary>
        public static string RegionOf(string mapFileName)
        {
            if (string.IsNullOrEmpty(mapFileName)) return "map";
            string name = Path.GetFileNameWithoutExtension(mapFileName);
            const string prefix = "map_";
            if (name.StartsWith(prefix, System.StringComparison.Ordinal))
                name = name.Substring(prefix.Length);
            return string.IsNullOrEmpty(name) ? "map" : name;
        }

        /// <summary>按当前区域拼一个数据文件名：`FileFor("rail_")` → `rail_winter304x216.json`。</summary>
        public static string FileFor(string prefix, string extension = ".json")
        {
            return prefix + Region + extension;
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
                data.Cols, data.Rows, data.Cells.Length, data.CellW, data.MinHeight, data.MaxHeight));
            return data;
        }
    }
}
