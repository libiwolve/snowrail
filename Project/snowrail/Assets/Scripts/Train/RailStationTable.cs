using System;
using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>
    /// 站区表（`long_stations_*.json`）。**只描述"车在哪停"**，停多久属运营配置，不绑几何。
    /// 2026-11-09 与 Codex 约定：根级 `pHash` 必须与对应曲线文件的最终 pHash 相同（由发布器写），
    /// 每站带 `centerCell`（聚落格号）与 `terminal`（终点站停稳后保持停车）。
    /// </summary>
    [Serializable]
    public sealed class RailStationTable
    {
        public int schemaVersion;
        public string map;
        public string pathId;
        public float railTopOffset;
        public string mapRevision;
        public string pHash;      // 与曲线文件的整包 pHash 相同；发布器填
        public RailStationEntry[] stations;
    }

    [Serializable]
    public sealed class RailStationEntry
    {
        public string siteId;         // 聚落身份：p1-west / p1-east
        public string stationId;      // 站身份：p1-west-0 / p1-east-0（唯一）
        public int centerCell;        // 该站所属聚落中心格号
        public string pathId;         // 停在哪条权威曲线上
        public float stopS;           // 车头停的弧长
        public float platformStartS;
        public float platformEndS;
        public int direction;         // +1 = 顺弧长方向进站，-1 = 反向
        public bool terminal;         // 终点站：停稳后保持 Stopped
        public float platformSurfaceAboveRail; // 站台面 = 轨顶 + 这个值
        public string name;
        public string mapRevision;
    }
}
