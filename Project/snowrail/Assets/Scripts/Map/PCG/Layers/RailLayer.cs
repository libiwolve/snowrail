using System;
using System.IO;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 铁轨层：把离线算好的路网（A* + 分层 MST）铺成沙盘上的轨道。
    ///
    /// 数据来自 Assets/StreamingAssets/rail_winter304x216.json（rail-probe.py 产出）：
    ///   trunk[]     { p: [格号…] }   主干（城/矿/地下/起终点之间的 MST）
    ///   branches[]  { p: [...] }     支线（镇村挂上去）
    ///   loops[]     { p: [...] }     成环（末端接回主干，玩家可以绕）
    ///   dead_ends[] { p: [...] }     无头铁路（尽头什么都没有）
    ///   bridges[]   格号             桥面所在格
    ///   tunnels[]   格号             隧道所在格
    ///
    /// 为什么要包成 {p:[…]}（2026-11-06 踩的坑）：Unity 的 JsonUtility **不支持 int[][]**，
    /// 直接读 [[1,2],[3]] 会静默给 null。所以 Python 侧导出时把每条路径包成对象。
    ///
    /// 形态纪律：
    ///   - 轨道 = 每格一个扁六边形（半径 0.34），只抬高 12 毫米，贴着地面走
    ///   - 四种线的颜色分开（主干深、支线偏黄、环青、无头灰白），一眼能看出哪段是死路
    ///   - 桥：桥面抬到 10 厘米 + 桥体，比地面高，远处能看出「这儿是桥」
    ///   - 隧道：洞口立一个矮拱柱，比地面高 30 厘米，暗示「车从山里过」
    /// </summary>
    public sealed class RailLayer : IPcgLayer
    {
        public string Name { get { return "铁轨"; } }
        public bool Enabled { get { return true; } }

        /// <summary>铁轨数据文件名。公开是为了让 RuinLayer 读同一份（"沿铁路的人迹"不能两套判据）。
        /// 按当前地图区域自动拼（`rail_winter304x216.json`）—— 换图不用改常量。</summary>
        public static string FileName { get { return MapDataLoader.FileFor("rail_"); } }

        private static readonly Color32 TrunkCol = new Color32(84, 78, 72, 255);
        private static readonly Color32 BranchCol = new Color32(120, 106, 78, 255);
        private static readonly Color32 LoopCol = new Color32(74, 118, 118, 255);
        private static readonly Color32 DeadCol = new Color32(146, 146, 146, 255);
        private static readonly Color32 BridgeCol = new Color32(150, 144, 136, 255);
        private static readonly Color32 TunnelCol = new Color32(38, 36, 40, 255);
        /// <summary>枕木：深褐。每隔两格铺一根横条，压在钢轨下面。</summary>
        private static readonly Color32 SleeperCol = new Color32(104, 82, 62, 255);

        [Serializable]
        public sealed class PathDto
        {
            public int[] p;
        }

        [Serializable]
        public sealed class RailDto
        {
            public PathDto[] trunk;
            public PathDto[] branches;
            public PathDto[] loops;
            public PathDto[] dead_ends;
            public int[] bridges;
            public int[] tunnels;
            public float total_cost;
        }

        public GameObject Build(PcgContext ctx)
        {
            if (ctx.Settings.railwayAppearance) return ctx.Settings.railwayAppearance.Build(ctx);
            var root = ctx.CreateChild("[PCG铁轨]");
            if (ctx.Data.Layout == null) throw new InvalidOperationException("铁路层需要先准备统一布局。");
            RailDto dto = ctx.Data.Layout.Railway;

            MapCell[] cells = ctx.Data.Cells;
            var mb = new MeshBuilder();
            int tiles = 0;

            tiles += DrawPaths(mb, cells, dto.trunk, TrunkCol);
            tiles += DrawPaths(mb, cells, dto.branches, BranchCol);
            tiles += DrawPaths(mb, cells, dto.loops, LoopCol);
            tiles += DrawPaths(mb, cells, dto.dead_ends, DeadCol);

            int bridgeN = 0;
            if (dto.bridges != null)
            {
                for (int k = 0; k < dto.bridges.Length; k++)
                {
                    int i = dto.bridges[k];
                    if (i < 0 || i >= cells.Length) continue;
                    MapCell c = cells[i];
                    mb.Tint(BridgeCol);
                    // 桥面：底在离地 2 厘米、顶在 10 厘米 —— 比地面高，远处能看出来
                    mb.AddHexPrism(c.X, c.Z, c.Height + 0.10f, c.Height + 0.02f, 0.44f);
                    bridgeN++;
                }
            }

            int tunnelN = 0;
            if (dto.tunnels != null)
            {
                for (int k = 0; k < dto.tunnels.Length; k++)
                {
                    int i = dto.tunnels[k];
                    if (i < 0 || i >= cells.Length) continue;
                    MapCell c = cells[i];
                    mb.Tint(TunnelCol);
                    // 洞口：立一个矮拱柱（比地面高 30 厘米），暗示"车从山里过"
                    mb.AddHexPrism(c.X, c.Z, c.Height + 0.30f, c.Height + 0.02f, 0.40f);
                    tunnelN++;
                }
            }

            if (!mb.IsEmpty)
            {
                Material mat = (ctx.TerrainMats != null && ctx.TerrainMats.Length > 0) ? ctx.TerrainMats[0] : null;
                GameObject go = TerrainLayer.Attach(root.transform, "轨道", mb, mat);
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Debug.Log(string.Format("[PCG] 铁轨层完成：{0} 格轨道 / 桥 {1} 格 / 隧道 {2} 格 / 代价 {3:F0}",
                                    tiles, bridgeN, tunnelN, dto.total_cost));
            return root;
        }

        /// <summary>把一组路径都铺成扁六边形，返回铺了多少格（同格出现两次只算一次）。</summary>
        private static int DrawPaths(MeshBuilder mb, MapCell[] cells, PathDto[] list, Color32 col)
        {
            if (list == null) return 0;
            int n = 0;
            for (int a = 0; a < list.Length; a++)
            {
                PathDto d = list[a];
                if (d == null || d.p == null) continue;
                for (int k = 0; k < d.p.Length; k++)
                {
                    int i = d.p[k];
                    if (i < 0 || i >= cells.Length) continue;
                    MapCell c = cells[i];
                    n++;

                    if (k + 1 >= d.p.Length) continue;
                    int j = d.p[k + 1];
                    if (j < 0 || j >= cells.Length) continue;
                    MapCell nx = cells[j];

                    // ★ 枕木（2026-11-06 用户：「路基出现 z-buffer 共面问题了……建议路基不要是
                    //   一个完整的格，而是在我们的格子下面铺枕木」）。
                    //   之前的"路基"是一整格半径 0.88 的六边形，跟地形只差 6 毫米 —— 远看就闪。
                    //   正解是**不做整格的东西**：每两格铺一根横条（垂直于轨道方向），像真正的枕木。
                    if ((k & 1) == 0)
                    {
                        float dx = nx.X - c.X, dz = nx.Z - c.Z;
                        float len = Mathf.Sqrt(dx * dx + dz * dz);
                        if (len > 1e-4f)
                        {
                            float px = -dz / len, pz = dx / len;   // 垂直方向
                            mb.Tint(SleeperCol);
                            mb.AddQuad(c.X - px * 0.36f, c.Z - pz * 0.36f, c.Height + 0.014f,
                                       c.X + px * 0.36f, c.Z + pz * 0.36f, c.Height + 0.014f,
                                       0.055f, 0.055f);
                        }
                    }

                    // 钢轨：两格中心之间拉一条窄带（半宽 0.11 ⇒ 带宽 0.22 米）
                    mb.Tint(col);
                    mb.AddQuad(c.X, c.Z, c.Height + 0.020f,
                               nx.X, nx.Z, nx.Height + 0.020f, 0.11f, 0.11f);

                    // 单格路径没有"下一格"可拉，补一个圆点当终点帽
                    if (d.p.Length == 1)
                    {
                        mb.AddHexDisc(c.X, c.Height + 0.020f, c.Z, 0.14f);
                    }
                }
            }
            return n;
        }
    }
}
