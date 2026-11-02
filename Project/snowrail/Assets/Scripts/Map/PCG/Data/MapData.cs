using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>JSON 里一格（只用来反序列化，业务判断走 MapCell）</summary>
    [Serializable]
    public class MapCellDto
    {
        public int i;
        public float x;
        public float z;
        public float h;
        public int lv;
        public int ice;
        public bool flat;
        public int[] nb;
        public int dn;          // 下游格索引（-1 = 无）
        public float moi;       // 湿度 0~1
        public float frst;      // 森林权重 0~1
        public int terr;        // 地形类型 0 山 / 1 雪原 / 2 平原 / 3 森林 / 4 湖 / 5 河
        public float wn;        // 河宽权重 0~1（按累计汇流量归一）
    }

    /// <summary>JSON 根（只用来反序列化）</summary>
    [Serializable]
    public class MapDataDto
    {
        public int grid;
        public float cellW;
        public float relief;
        public MapCellDto[] cells;
    }

    /// <summary>
    /// 一张地图的只读数据容器：DTO 进来，MapCell 出去。
    /// 高度档（Band）在这里按分位数算好，Layer 直接问 Cell.Band 就行。
    /// </summary>
    public sealed class MapData
    {
        public const int BandCount = 6;
        public const int IceKindCount = 4;
        public const int TerrainCount = 6;

        /// <summary>湖的河道等级（1 主干 / 2 二级 / 3 三级 / 4 湖，Python 侧同口径）</summary>
        public const int LakeLevel = 4;

        private static readonly string[] TerrainNames = { "山", "雪原", "平原", "森林", "湖", "河" };

        /// <summary>地形类型的显示名（拾取时给玩家看的就是这个）</summary>
        public static string TerrainName(int t)
        {
            if (t < 0 || t >= TerrainNames.Length) return "未知";
            return TerrainNames[t];
        }

        public readonly int Grid;
        public readonly float CellW;
        public readonly float Relief;
        public readonly MapCell[] Cells;
        public readonly float MinHeight;
        public readonly float MaxHeight;

        private readonly float[] _bandMin = new float[BandCount];

        public MapData(MapDataDto dto)
        {
            if (dto == null || dto.cells == null || dto.cells.Length == 0)
                throw new ArgumentException("MapDataDto 是空的", "dto");

            Grid = dto.grid;
            CellW = dto.cellW;
            Relief = dto.relief;

            int n = dto.cells.Length;
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                float h = dto.cells[i].h;
                if (h < min) min = h;
                if (h > max) max = h;
            }
            MinHeight = min;
            MaxHeight = max;

            // 按高度分位数定 6 档的边界（比固定区间稳：换地形起伏也不会全挤在一档）
            var sorted = new float[n];
            for (int i = 0; i < n; i++) sorted[i] = dto.cells[i].h;
            Array.Sort(sorted);
            for (int b = 1; b < BandCount; b++)
            {
                int idx = Mathf.Clamp((int)((long)n * b / BandCount), 0, n - 1);
                _bandMin[b] = sorted[idx];
            }

            Cells = new MapCell[n];
            for (int i = 0; i < n; i++)
            {
                MapCellDto d = dto.cells[i];
                Cells[i] = new MapCell(d.i, d.x, d.z, d.h, d.lv, d.ice, d.flat, d.nb, BandOfHeight(d.h),
                               d.dn, d.moi, d.frst, d.terr);
                Cells[i].WaterWidth = Mathf.Clamp(0.20f + 1.15f * d.wn, 0.20f, 1.35f);
            }
        }

        /// <summary>高度 → 档位（0 最低 ~ 5 最高）</summary>
        public int BandOfHeight(float h)
        {
            int band = 0;
            for (int b = 1; b < BandCount; b++)
            {
                if (h >= _bandMin[b]) band = b;
            }
            return band;
        }

        /// <summary>高度归一化到 0~1（给需要插值的地方用）</summary>
        public float Height01(float h)
        {
            float span = MaxHeight - MinHeight;
            if (span <= 1e-5f) return 0f;
            return Mathf.Clamp01((h - MinHeight) / span);
        }
    }
}
