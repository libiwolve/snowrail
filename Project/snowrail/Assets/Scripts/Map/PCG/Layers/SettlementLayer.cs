using System;
using System.Collections.Generic;
using System.IO;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 聚落层：把「离线算好的据点」变成沙盘上的微缩景观。
    ///
    /// 数据来自 Assets/StreamingAssets/settlement_winter304x216.json（Python 侧
    /// settlement-probe.py 产出），字段：
    ///   centers[]  { i 格号, lv 等级, name, lost 是否失落 }
    ///   scatter[]  { i 格号, kind 类型名 }              ← 零散定居点，不成聚落
    ///   lost_cells[]                                    ← 失落据点占的格（只做统计）
    ///
    /// 等级 lv：1 村 / 2 镇 / 3 城 / 4 矿业城 / 5 地下城 / 6 起点 / 7 终点
    ///
    /// 用户口径（2026-11-05）：「像大富翁那样在 5-6 格摆上一些微缩景观，或者只是摆一些
    /// 长方体代表大厦之类的，就是告诉玩家这里有城市其实就行」—— 所以这里不做街道、
    /// 不做贴图，只用一簇大小不一的棱柱表达「这个据点有多大」。
    ///
    /// 形态纪律：
    ///   - 高度按等级拉开（城 0.5~1.1 / 镇 0.28~0.6 / 村 0.2~0.36），远看才有高低差
    ///   - 楼之间在格内极坐标散开（半径 0.55 内），不叠在一起
    ///   - 失落据点用暗灰、高度不变（废墟还是那些楼，只是没人了）
    /// </summary>
    public sealed class SettlementLayer : IPcgLayer
    {
        public string Name { get { return "聚落"; } }
        public bool Enabled { get { return true; } }

        /// <summary>按当前地图区域自动拼（`settlement_winter304x216.json`）—— 换图不用改常量。</summary>
        private static string FileName { get { return MapDataLoader.FileFor("settlement_"); } }

        // 有人 / 失落 / 地下，三套色
        private static readonly Color32 LitWarm = new Color32(150, 132, 110, 255);   // 暖灰（比雪暗一档，才在雪地上立得住）
        private static readonly Color32 LitCool = new Color32(122, 128, 136, 255);   // 冷灰
        private static readonly Color32 LostGrey = new Color32(92, 88, 84, 255);
        private static readonly Color32 UnderDark = new Color32(56, 54, 58, 255);

        [Serializable]
        public sealed class SettlementDto
        {
            public int[] level;
            public CenterDto[] centers;
            public ScatterDto[] scatter;
            public int[] lost_cells;
        }

        [Serializable]
        public sealed class CenterDto
        {
            public int i;
            public int lv;
            public string name;
            public bool lost;
        }

        [Serializable]
        public sealed class ScatterDto
        {
            public int i;
            public string kind;
        }

        public GameObject Build(PcgContext ctx)
        {
            var root = ctx.CreateChild("[PCG聚落]");
            var layout = ctx.Data.Layout;
            if (layout == null) throw new InvalidOperationException("聚落层需要先准备统一布局。");
            SettlementDto dto = layout.Settlements;

            var mb = new MeshBuilder();
            int built = 0, lostN = 0, scatterN = 0;
            MapCell[] cells = ctx.Data.Cells;

            if (dto.centers != null)
            {
                for (int k = 0; k < dto.centers.Length; k++)
                {
                    CenterDto c = dto.centers[k];
                    if (c == null || !layout.Cells.TryGetValue(c.i, out var cell) || layout.HasAppearance(c.i)) continue;
                    BuildSettlement(mb, cell, c.lv, c.lost, ctx.Settings != null ? ctx.Settings.settlement : null);
                    built++;
                    if (c.lost) lostN++;
                }
            }

            if (dto.scatter != null)
            {
                for (int k = 0; k < dto.scatter.Length; k++)
                {
                    ScatterDto s = dto.scatter[k];
                    if (s == null || !layout.Cells.TryGetValue(s.i, out var cell)) continue;
                    BuildScatter(mb, cell);
                    scatterN++;
                }
            }

            // ★ 据点格铺满建筑（2026-11-07 用户：「我感觉平原都点空，咱们的人工建筑呢？」）。
            //   原来只在 centers[] 的中心格建一簇（城 5 栋），可一座城**实际占 20 格**——
            //   于是 20 格里只有 1 格有房子，俯视看是几个孤零零的点，读不出"城镇"。
            //   现在：中心格保留成地标簇（最高的那几栋），其余据点格每格补 1 栋矮楼，
            //   失落据点同样补、只是换成暗灰 —— 废墟要有"一片房子塌在那儿"的量感。
            var isCenter = new HashSet<int>();
            if (dto.centers != null)
            {
                for (int k = 0; k < dto.centers.Length; k++)
                {
                    CenterDto c = dto.centers[k];
                    if (c != null && c.i >= 0) isCenter.Add(c.i);
                }
            }

            var lostCells = new HashSet<int>();
            if (dto.lost_cells != null)
            {
                for (int k = 0; k < dto.lost_cells.Length; k++) lostCells.Add(dto.lost_cells[k]);
            }

            // ★ 聚落地面：格子里还是雪白 ⇒ 一眼看不出"这里是据点"
            //   （2026-11-07 用户：「而且地面格子还是白色」，愤怒）
            //   铺一层踩实的土色薄圆盘，压在地形之上、建筑之下。
            var ground = new MeshBuilder();
            ground.Tint(new Color32(120, 106, 90, 255));
            for (int i = 0; i < cells.Length; i++)
            {
                MapCell c = cells[i];
                if (layout.IsCustomCell(c.Index)) continue;
                if (c.Settlement <= 0) continue;
                if (c.IsRiver || c.IsLake) continue;
                ground.AddHexDisc(c.X, c.Height + 0.03f, c.Z, 0.98f);
            }
            if (!ground.IsEmpty)
            {
                Material gm = (ctx.TerrainMats != null && ctx.TerrainMats.Length > 0) ? ctx.TerrainMats[0] : null;
                GameObject gg = TerrainLayer.Attach(root.transform, "地面", ground, gm);
                var gr = gg.GetComponent<MeshRenderer>();
                if (gr != null) gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            int filler = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                MapCell c = cells[i];
                if (layout.IsCustomCell(c.Index)) continue;
                if (c.Settlement <= 0) continue;
                if (isCenter.Contains(c.Index)) continue;          // 中心格已由上面处理
                if (BuildFiller(mb, c, lostCells.Contains(c.Index))) filler++;
            }

            if (!mb.IsEmpty)
            {
                Material mat = (ctx.TerrainMats != null && ctx.TerrainMats.Length > 0) ? ctx.TerrainMats[0] : null;
                GameObject go = TerrainLayer.Attach(root.transform, "建筑", mb, mat);
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            foreach (var site in layout.Appearances)
            {
                var instance = UnityEngine.Object.Instantiate(site.prefab, root.transform);
                string displayName=ctx.Data.Settlements!=null && ctx.Data.Settlements.TryGet(site.centerCell,out var info) ? info.Name : site.name;
                instance.name = "[Town" + site.centerCell + "] " + displayName;
                instance.transform.localPosition = site.position;
                instance.transform.localRotation = Quaternion.Euler(site.rotation);
            }
            Debug.Log(string.Format("[PCG] 聚落层完成：{0} 个据点（{1} 个已失落）+ {2} 个零散定居点 + {3} 格补楼 → {4} 个三角面",
                                    built, lostN, scatterN, filler, mb.TriangleCount));
            return root;
        }

        /// <summary>一个据点 = 一簇棱柱，数量/半径/高度都按等级来。</summary>
        // ---------------- 局部 PCG：每座据点用自己的 Index 当种子，形态互不重样 ----------------
        //
        // 2026-11-07 用户：「一个格子一个小六边形也看不出来啥呀」
        //              「尽量每个地区的城市也可以根据局部 pcg 生成保证城市不重样能做到么？」
        //
        // 所以不再"撒 n 根圆柱"，而是按等级给**不同的结构**，每个结构的尺寸/位置/朝向
        // 全部由 Hash01(cell.Index, 不同 salt) 决定 ⇒ 同一等级的城"是一类"，但没有两座一样。

        private static void BuildSettlement(MeshBuilder mb, MapCell cell, int lv, bool lost, PcgSettlementSettings spec)
        {
            Color32 wall = LitColor(cell.Index, lv, lost);
            Color32 roof = RoofOf(cell.Index, lost);

            // 规格卡：体量 / 层次从这里读，不在生成逻辑里写死（2026-11-07 重写，治「补丁摞补丁」）
            float spread = spec != null
                ? (lv >= 3 ? spec.citySpread : (lv == 2 ? spec.townSpread : spec.villageSpread))
                : (lv >= 3 ? 4.5f : (lv == 2 ? 3f : 1.5f));
            float maxH = spec != null ? spec.cityMaxHeight : 12f;
            int tiers = spec != null
                ? (lv >= 3 ? spec.cityTiers : spec.townTiers)
                : (lv >= 3 ? 3 : 2);
            if (lv == 2) maxH *= 0.55f;      // 镇比城矮一档
            if (lv <= 1) maxH *= 0.30f;      // 村再矮一档

            if (lv == 5) { BuildBunker(mb, cell, lost); return; }
            if (lv == 4) { BuildMineCamp(mb, cell, wall, roof, lost); return; }
            if (lv == 3) { BuildTown(mb, cell, wall, roof, lost, true, spread, maxH, tiers); return; }
            if (lv == 2) { BuildTown(mb, cell, wall, roof, lost, false, spread, maxH, tiers); return; }
            BuildVillage(mb, cell, wall, roof, lost);
        }

        /// <summary>城 / 镇：中央塔楼 + 一圈按角度分布的房子 + 围墙（只有城有），房子带屋顶。</summary>
        /// <summary>
        /// 城 / 镇：**一片摊开的低矮楼群 + 中心一两座尖塔**。
        ///
        /// 2026-11-07 重写（用户：「感觉就是几个柱子」+ 另一份诊断「高度够、截面错」）。
        /// 旧版把塔和几栋房全挤在中心格半径 0.62 内 ⇒ 12 米高配 1 米宽 = 6:1 的牙签。
        /// 新版按规格卡摊到 citySpread 格，按 cityTiers 做高低层次：
        ///   内环高、外环矮 —— 俯视时是一圈圈的楼群，不是一根柱。
        /// </summary>
        /// <summary>
        /// 城 / 镇：**一格之内挤满方盒建筑**，俯视像坐飞机看下去的一片城区。
        ///
        /// 2026-11-07 两次重写后的定稿：
        ///   第一版 —— 塔 + 几栋六棱柱，全挤在 0.62 格内 ⇒ 「几个柱子」
        ///   第二版 —— 摊到 4.5 格 ⇒ 变成一片稀疏的小柱子（摊过头了）
        ///   本版   —— **回到 1 格内，但把楼换成方盒、加密到 10~16 栋、相互贴着**
        /// 用户原话：「一个格子里可以密集一点，就像坐飞机往下看那一片城市那样」
        /// </summary>
        private static void BuildTown(MeshBuilder mb, MapCell cell, Color32 wall, Color32 roof, bool lost, bool isCity,
                                      float spread, float maxHeight, int tiers)
        {
            float bottom = cell.Height + 0.09f;
            int index = cell.Index;
            const float CELL = 1.7320508f;      // 一格的世界宽度

            // ① 中心尖塔：城市的地标，细高但不夸张（占格内 6% 面积）
            float towerH = maxHeight;
            float towerR = isCity ? 0.30f : 0.22f;
            mb.Tint(wall);
            mb.AddHexPrism(cell.X, cell.Z, bottom + towerH, bottom, towerR);
            mb.Tint(roof);
            mb.AddGable(cell.X, cell.Z, bottom + towerH, towerR * 2.6f, towerR * 2.6f, towerR * 1.9f);

            // ② 楼群：格内密铺。网格 5×5（城）/ 4×4（镇），逐格抖一点，跳过塔占的位置。
            int g = isCity ? 5 : 4;
            float step = spread * 2f / g;                    // 格单位
            for (int gx = 0; gx < g; gx++)
            {
                for (int gz = 0; gz < g; gz++)
                {
                    // 抖 22%，但不越界
                    float ox = (gx + 0.5f - g * 0.5f) * step + (Hash01(index, gx * 71 + gz * 13) - 0.5f) * step * 0.44f;
                    float oz = (gz + 0.5f - g * 0.5f) * step + (Hash01(index, gx * 73 + gz * 17) - 0.5f) * step * 0.44f;
                    // 中心格留给塔
                    if (Mathf.Abs(ox) < 0.10f && Mathf.Abs(oz) < 0.10f) continue;
                    // 抽掉 12% 的空地（院子 / 巷子）
                    if (Hash01(index, gx * 79 + gz * 23) < 0.12f) continue;

                    float px = cell.X + ox * CELL;
                    float pz = cell.Z + oz * CELL;

                    // 高度按「离塔越远越矮」做层次：0.30~1.0 倍 maxHeight
                    float dist = Mathf.Sqrt(ox * ox + oz * oz) / Mathf.Max(0.01f, spread);
                    float tierK = Mathf.Lerp(0.42f, 0.16f, Mathf.Clamp01(dist));
                    float h = maxHeight * tierK * (0.72f + 0.55f * Hash01(index, gx * 83 + gz * 29));

                    // 楼宽：占格宽 22~32%（比楼高宽，才有体量）
                    float w = (isCity ? 0.30f : 0.26f) * CELL * (0.78f + 0.42f * Hash01(index, gx * 89 + gz * 31));
                    float rot = Hash01(index, gx * 97 + gz * 41) * 0.55f - 0.275f;   // 略微歪一点，街道才有错落

                    mb.Tint(wall);
                    mb.AddBox(px, pz, bottom, bottom + h, w, w * (0.75f + 0.5f * Hash01(index, gx * 101 + gz * 43)), rot);
                    // 屋顶：一半人字坡、一半平顶带女儿墙，剪影不平整
                    mb.Tint(roof);
                    if (Hash01(index, gx * 103 + gz * 47) > 0.42f)
                        mb.AddGable(px, pz, bottom + h, w * 1.12f, w * 1.12f, w * (0.62f + 0.35f * Hash01(index, gx * 107 + gz * 53)), rot);
                    else
                        mb.AddBox(px, pz, bottom + h, bottom + h + w * 0.16f, w * 1.12f, w * 1.12f, rot);
                }
            }

            // ③ 城墙：贴着格子边（0.5 格 = 六边形内切圆），故意缺 2 段
            if (isCity)
            {
                int seg = 12;
                int gap = 3 + (int)(Hash01(index, 211) * 3f);
                float wallR = spread * 1.16f * CELL;
                mb.Tint(roof);
                for (int k = 0; k < seg; k++)
                {
                    if (k % 6 == gap % 6) continue;
                    float a = k * 6.2831853f / seg;
                    float px = cell.X + wallR * Mathf.Cos(a);
                    float pz = cell.Z + wallR * Mathf.Sin(a);
                    float h = 0.42f + 0.22f * Hash01(index, k * 97 + 31);
                    mb.AddBox(px, pz, bottom, bottom + h, 0.16f, 0.16f, a);
                }
            }
        }
        /// <summary>村：3~5 间散落木屋，每间带人字坡屋顶和一根烟囱。</summary>
        private static void BuildVillage(MeshBuilder mb, MapCell cell, Color32 wall, Color32 roof, bool lost)
        {
            float bottom = cell.Height + 0.09f;
            int index = cell.Index;
            int n = 3 + (int)(Hash01(index, 131) * 3f);

            for (int k = 0; k < n; k++)
            {
                float a = Hash01(index, k * 71 + 41) * 6.2831853f;
                float d = 0.10f + 0.34f * Hash01(index, k * 71 + 43);
                float px = cell.X + d * Mathf.Cos(a);
                float pz = cell.Z + d * Mathf.Sin(a);

                float h = 1.70f + 0.90f * Hash01(index, k * 71 + 47);
                float r = 0.15f + 0.08f * Hash01(index, k * 71 + 53);

                mb.Tint(wall);
                mb.AddHexPrism(px, pz, bottom + h, bottom, r);

                // 屋顶：先挑檐再收尖（近似人字坡）
                mb.Tint(roof);
                mb.AddHexPrism(px, pz, bottom + h + 0.10f, bottom + h, r * 1.30f);
                mb.AddHexPrism(px, pz, bottom + h + 0.26f, bottom + h + 0.10f, r * 0.45f);

                // 烟囱：细柱贴着一侧，比屋顶高一点
                mb.Tint(wall);
                mb.AddHexPrism(px + r * 0.55f, pz + r * 0.30f,
                               bottom + h + 0.38f, bottom + h - 0.04f, 0.045f);
            }
        }

        /// <summary>矿业城：一座井架（最高的四条腿 + 顶盖）+ 两三条长工棚 + 矿渣堆。</summary>
        private static void BuildMineCamp(MeshBuilder mb, MapCell cell, Color32 wall, Color32 roof, bool lost)
        {
            float bottom = cell.Height + 0.09f;
            int index = cell.Index;

            // 井架：四条斜腿收成一个尖，比工棚高一倍 —— 矿业城的标志
            float headH = 3.60f + 1.40f * Hash01(index, 151);
            float legR = 0.42f;
            mb.Tint(roof);
            for (int k = 0; k < 4; k++)
            {
                float a = k * 1.5707963f + 0.7853982f;
                mb.AddHexPrism(cell.X + legR * Mathf.Cos(a), cell.Z + legR * Mathf.Sin(a),
                               bottom + headH * 0.55f, bottom, 0.055f);
            }
            mb.AddHexPrism(cell.X, cell.Z, bottom + headH + 0.22f, bottom + headH, 0.22f);

            // 工棚：两三条长条，沿一个主方向排开
            float mainA = Hash01(index, 157) * 6.2831853f;
            int sheds = 2 + (int)(Hash01(index, 163) * 2f);
            mb.Tint(wall);
            for (int k = 0; k < sheds; k++)
            {
                float d = 0.22f + 0.20f * k;
                float px = cell.X + d * Mathf.Cos(mainA);
                float pz = cell.Z + d * Mathf.Sin(mainA);
                float h = 1.30f + 0.90f * Hash01(index, k * 103 + 59);
                mb.AddHexPrism(px, pz, bottom + h, bottom, 0.26f + 0.10f * Hash01(index, k * 103 + 61));
            }

            // 矿渣堆：两三个矮锥
            int tips = 2 + (int)(Hash01(index, 167) * 2f);
            mb.Tint(LostGrey);
            for (int k = 0; k < tips; k++)
            {
                float a = Hash01(index, k * 109 + 67) * 6.2831853f;
                float d = 0.30f + 0.22f * Hash01(index, k * 109 + 71);
                mb.AddHexPrism(cell.X + d * Mathf.Cos(a), cell.Z + d * Mathf.Sin(a),
                               bottom + 0.26f, bottom, 0.22f + 0.10f * Hash01(index, k * 109 + 73));
            }
        }

        /// <summary>地下城：一个半埋的铁门拱 + 两三根通风管 + 两间只露屋顶的小屋。</summary>
        private static void BuildBunker(MeshBuilder mb, MapCell cell, bool lost)
        {
            float bottom = cell.Height + 0.09f;
            int index = cell.Index;

            // 洞口：一个扁而宽的拱（用两层棱柱近似）
            mb.Tint(UnderDark);
            mb.AddHexPrism(cell.X, cell.Z, bottom + 0.32f, bottom, 0.42f);
            mb.Tint(lost ? LostGrey : new Color32(118, 108, 96, 255));
            mb.AddHexPrism(cell.X, cell.Z, bottom + 0.46f, bottom + 0.32f, 0.34f);

            // 通风管：两根弯的铁皮管，一根在冒气（冒气交给 SteamLayer，这里只管管子）
            int pipes = 2 + (int)(Hash01(index, 173) * 2f);
            mb.Tint(LostGrey);
            for (int k = 0; k < pipes; k++)
            {
                float a = Hash01(index, k * 113 + 79) * 6.2831853f;
                float d = 0.26f + 0.14f * Hash01(index, k * 113 + 83);
                float h = 0.38f + 0.30f * Hash01(index, k * 113 + 89);
                mb.AddHexPrism(cell.X + d * Mathf.Cos(a), cell.Z + d * Mathf.Sin(a),
                               bottom + h, bottom + 0.04f, 0.045f);
            }

            // 半埋小屋：只露出屋顶那一点点
            int huts = 2;
            mb.Tint(LitColor(index, 5, lost));
            for (int k = 0; k < huts; k++)
            {
                float a = Hash01(index, k * 127 + 97) * 6.2831853f;
                float d = 0.34f + 0.10f * Hash01(index, k * 127 + 101);
                mb.AddHexPrism(cell.X + d * Mathf.Cos(a), cell.Z + d * Mathf.Sin(a),
                               bottom + 0.24f, bottom, 0.18f);
            }
        }

        /// <summary>墙体色：暖灰/冷灰之间由哈希决定；失落 = 暗灰；地下 = 近黑。</summary>
        private static Color32 LitColor(int index, int lv, bool lost)
        {
            if (lv == 5) return UnderDark;
            if (lost) return LostGrey;
            float s = Hash01(index, 301);
            return new Color32(
                (byte)Mathf.Lerp(LitWarm.r, LitCool.r, s),
                (byte)Mathf.Lerp(LitWarm.g, LitCool.g, s),
                (byte)Mathf.Lerp(LitWarm.b, LitCool.b, s),
                255);
        }

        /// <summary>屋顶色：比墙暗一档的深木/深铁，让"墙 + 屋顶"在俯视时分层。</summary>
        private static Color32 RoofOf(int index, bool lost)
        {
            if (lost) return new Color32(74, 70, 66, 255);
            float s = Hash01(index, 307);
            return new Color32(
                (byte)Mathf.Lerp(96f, 112f, s),
                (byte)Mathf.Lerp(84f, 92f, s),
                (byte)Mathf.Lerp(72f, 78f, s),
                255);
        }

        /// <summary>
        /// 据点里的**普通格**：每格一栋矮楼，把据点面积填满。
        /// 城/镇两栋（格子大、房子密），村一栋；高度只有中心地标的一半左右，
        /// 这样俯视时中心依然是"最高那一簇"，但四周不再是空地。
        /// </summary>
        /// <summary>
        /// 据点内**每一格**都铺满建筑（不只是中心那格）。
        ///
        /// 2026-11-07 用户：「每一个格子只有中心位置有城市，这个格子还是好空。
        /// 就是文明6一个格子里面六边形基本都是一个独立建模基本被填满了」
        /// ⇒ 每格改用 4×4 网格密铺方盒，空隙 ≤ 楼宽 20%。
        /// </summary>
        /// <summary>
        /// 据点内**每一格**都铺满建筑 —— 按**六边形扇区**布局，扇区之间留街道。
        ///
        /// 2026-11-07 用户：「每一格只有中心位置有城市，这个格子还是好空」
        ///            「街道在每个城市里面可以按照六边形的边去做或者连接六边形任意边」
        ///            「这个是城市，城镇和村庄还不一样」
        ///
        /// 布局 = 六边形切成 N 个扇区（N 按等级定），扇区之间是 0.12 格宽的街，
        /// 街从格心直通六条边的中点 ⇒ 相邻格同角度的街会接上，整片聚落连成路网。
        /// 每个扇区内部再铺 2~3 栋方盒，楼宽吃满扇区宽度。
        /// </summary>
        private static bool BuildFiller(MeshBuilder mb, MapCell cell, bool lost)
        {
            int lv = cell.Settlement;
            if (lv == 5) return false;                 // 地下城不出地面建筑

            float bottom = cell.Height + 0.09f;
            int index = cell.Index;
            const float CELL = 1.7320508f;
            const float PI6 = 1.0471976f;              // 60°

            // 扇区数 = 街的条数：城 6 条（每条边都有街）、镇 4 条、村 2 条
            int spokes = lv >= 3 ? 6 : (lv == 2 ? 4 : 2);
            float streetW = 0.13f;                      // 街宽（格）

            float maxR = 0.47f;                         // 六边形内切圆 0.5，留边
            for (int k = 0; k < spokes; k++)
            {
                float a0 = k * 2f * PI6 / (spokes / 6f);            // 起始角
                float a1 = a0 + 2f * PI6 / (spokes / 6f);           // 结束角（扇区跨度）
                float mid = (a0 + a1) * 0.5f;
                float arc = (a1 - a0) * 0.5f;                        // 半扇宽（弧度）

                // 扇区内铺 2 层（内圈矮、外圈高）—— 沿街立面才连贯
                for (int ring = 0; ring < 2; ring++)
                {
                    float r = maxR * (ring == 0 ? 0.48f : 0.86f);
                    int n = ring == 0 ? 2 : 3;
                    for (int j = 0; j < n; j++)
                    {
                        float t = (j + 0.5f) / n;                       // 0→1 横向位置
                        float aa = mid - arc * 0.78f + arc * 1.56f * t;  // 留街宽
                        if (arc * r * (1.56f / n) < streetW * 0.6f) continue;

                        float px = cell.X + r * Mathf.Cos(aa) * CELL;
                        float pz = cell.Z + r * Mathf.Sin(aa) * CELL;

                        // 楼的一边贴街（朝向 = 径向），楼宽吃满扇区宽度
                        float w = (2f * arc * r) * 0.86f * CELL / n * 1.55f;
                        float h = (lv >= 3 ? 1.6f + 2.2f * Hash01(index, k * 37 + ring * 11 + j)
                                           : 1.2f + 1.5f * Hash01(index, k * 37 + ring * 11 + j));
                        if (lost) h *= 1f;

                        Color32 col;
                        if (lost) col = LostGrey;
                        else
                        {
                            float s = Hash01(index, k * 41 + ring * 13 + j * 7);
                            col = new Color32(
                                (byte)Mathf.Lerp(LitWarm.r, LitCool.r, s),
                                (byte)Mathf.Lerp(LitWarm.g, LitCool.g, s),
                                (byte)Mathf.Lerp(LitWarm.b, LitCool.b, s), 255);
                        }
                        mb.Tint(col);
                        float ww = Mathf.Max(0.16f * CELL, Mathf.Min(w, 0.30f * CELL));
                        mb.AddBox(px, pz, bottom, bottom + h, ww, ww * 0.82f, aa);
                        mb.Tint(RoofOf(index + k * 29 + ring * 7 + j, lost));
                        if (Hash01(index, k * 43 + ring * 17 + j * 11) > 0.38f)
                            mb.AddGable(px, pz, bottom + h, ww * 1.15f, ww * 1.0f, ww * 0.58f, aa);
                        else
                            mb.AddBox(px, pz, bottom + h, bottom + h + 0.11f, ww * 1.12f, ww * 0.98f, aa);
                    }
                }
            }
            return true;
        }
        /// <summary>零散定居点：一格一栋小方块，比村还矮，一眼能看出「这不是据点」。</summary>
        private static void BuildScatter(MeshBuilder mb, MapCell cell)
        {
            float radius = 0.10f + 0.07f * Hash01(cell.Index, 907);
            float height = 0.12f + 0.13f * Hash01(cell.Index, 913);
            float shade = Hash01(cell.Index, 919);

            mb.Tint(new Color32(
                (byte)Mathf.Lerp(126, 168, shade),
                (byte)Mathf.Lerp(112, 150, shade),
                (byte)Mathf.Lerp(96, 128, shade),
                255));

            float bottom = cell.Height + 0.09f;
            mb.AddHexPrism(cell.X, cell.Z, bottom + height, bottom, radius);
        }

        /// <summary>确定性哈希（0~1），与 StoneLayer / BushLayer 同一套</summary>
        private static float Hash01(int index, int salt)
        {
            uint h = (uint)(index * 73856093) ^ (uint)(salt * 19349663);
            h ^= h >> 13;
            h *= 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777215f;
        }
    }
}
