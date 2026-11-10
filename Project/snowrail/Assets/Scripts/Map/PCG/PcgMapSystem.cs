// =============================================================================
//  PcgMapSystem.cs —— IMapSystem 的 PCG 实现
//  归属：Map/PCG。把 MapData 包一层，让 Services.Map 有值（事件系统靠它挑牌）。
//
//  ★ 坐标契约（2026-11-02 实测核过，别改）：
//     MapData 的格子是 pointy-top + **odd-r offset** ——
//     row 为奇数时 x 偏半格（row0: 0 / 1.73 / 3.46…，row1: 0.87 / 2.60 / 4.33…）。
//     而 MapUtils.GetPositionForHexFromCoordinate 是 **even-r**（row 偶数偏半格），
//     两者差半格、不能混用，所以这里自己算。
//       axial = (q, r)：q = col - ((row - (row & 1)) >> 1)，r = row
//       index = row * grid + col
//     已用 JSON 里的 nb[]（邻居索引）做交叉校验：Directions 的六个方向 100% 命中。
//
//  用法：挂在 [PCG] 根物体上（或任意空物体），Map Root 拖成 [PCG]。
//        Start 里自注册；世界里没有 GameManager 也能用（直接 Services.Register）。
// =============================================================================
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>把 MapData 包成 IMapSystem：地形 / 区域 / 迷雾 / 世界坐标。</summary>
    /// <remarks>
    /// 地形与区域**不写死在这里**，走 IMapExtension 认领表（见 IMapExtension.cs）：
    /// 加人工矿洞 / 遗迹 / 温室时，自己写一个 IMapExtension 认领对应枚举值再注册进来，
    /// 不用改这个文件。内置的四条（水面/基础地形/聚落/温泉）也是按同一套注册的。
    /// 「谁盖住谁」只由下面 TerrainOrder / RegionOrder 两张表决定，扩展自己不带优先级数字。
    /// </remarks>
    public sealed class PcgMapSystem : MonoBehaviour, IMapSystem, IMapExtensionHost
    {
        [Tooltip("PCG 地图根物体（世界坐标 = 它的 TransformPoint(格局部坐标)）。留空 = 用本物体。")]
        [SerializeField] private Transform mapRoot;

        /// <summary>真正承载格局部坐标的那个根（mapRoot 留空时就是本物体）。列车等外部系统据此对齐世界坐标。</summary>
        public Transform Root
        {
            get { return mapRoot != null ? mapRoot : transform; }
        }

        [Tooltip("与地图生成器共享的配置；据点与铁路从同一个布局源读取。")]
        public PcgSettings generationSettings;

        [Tooltip("RevealAround 的默认半径（0 = 只揭本格）")]
        [SerializeField] private int revealRadius = 1;

        [Tooltip("加载时在 Console 打印自检结果")]
        [SerializeField] private bool logOnLoad = true;

        private MapData _data;
        private bool[] _explored;
        private bool _loadTried;
        private bool _registered;
        private readonly System.Collections.Generic.List<IMapExtension> _extensions =
            new System.Collections.Generic.List<IMapExtension>();
        private readonly System.Collections.Generic.Dictionary<TerrainType, IMapExtension> _terrainByKind =
            new System.Collections.Generic.Dictionary<TerrainType, IMapExtension>();
        private readonly System.Collections.Generic.Dictionary<RegionType, IMapExtension> _regionByKind =
            new System.Collections.Generic.Dictionary<RegionType, IMapExtension>();

        // ★ 全项目唯一的判定顺序表（改这里一次，所有扩展都跟着变）。
        //   规则：人工压过自然（铁轨/车站/工业/遗迹在最前）→ 水面 → 山 → 林 → 雪原兜底。
        private static readonly TerrainType[] TerrainOrder =
        {
            TerrainType.Rail, TerrainType.Station, TerrainType.IndustrialSite, TerrainType.Ruins,
            TerrainType.Water, TerrainType.Ice, TerrainType.Mountain, TerrainType.Forest, TerrainType.Snowfield
        };

        // ★ 区域同理：具体地标 → 半人工（聚落/温泉）→ Wilderness 兜底。
        private static readonly RegionType[] RegionOrder =
        {
            RegionType.ArkApproach, RegionType.Ruins, RegionType.Mine, RegionType.OldIndustrial,
            RegionType.Greenhouse, RegionType.Settlement, RegionType.Geothermal, RegionType.Wilderness
        };

        public string SystemName { get { return "Map"; } }
        public bool IsReady { get { return _data != null; } }
        public MapData Data { get { return _data; } }
        public int Grid { get { return _data != null ? _data.Cols : 0; } }
        /// <summary>列数（x 方向格数）。长条图 64×256 时 = 64</summary>
        public int Cols { get { return _data != null ? _data.Cols : 0; } }
        /// <summary>行数（z 方向格数）。长条图 64×256 时 = 256</summary>
        public int Rows { get { return _data != null ? _data.Rows : 0; } }

        // ===================== IGameSystem =====================
        public void OnRegister(GameManager manager) { Services.Register<IMapSystem>(this); }
        public void OnSceneChanged(GameSceneId from, GameSceneId to) { }

        private void Awake() { RegisterBuiltins(); }

        private void Start()
        {
            EnsureLoaded();
            if (_registered) return;
            _registered = true;
            if (GameManager.Instance != null) GameManager.Instance.RegisterSystem(this);
            else Services.Register<IMapSystem>(this);
        }

        // ===================== 扩展链 =====================
        /// <summary>注册内置四条。想加自己的扩展不要改这里，调 RegisterExtension。</summary>
        private void RegisterBuiltins()
        {
            RegisterExtension(new PcgWaterTerrainExtension());
            RegisterExtension(new PcgBaseTerrainExtension());
            RegisterExtension(new PcgSettlementExtension());
            RegisterExtension(new PcgGeothermalExtension());
        }

        public int ExtensionCount { get { return _extensions.Count; } }

        public void RegisterExtension(IMapExtension ext)
        {
            if (ext == null) return;
            if (_extensions.Contains(ext)) return;
            _extensions.Add(ext);

            TerrainType[] tClaims = ext.TerrainClaims;
            if (tClaims != null)
            {
                for (int i = 0; i < tClaims.Length; i++)
                {
                    IMapExtension owner;
                    if (_terrainByKind.TryGetValue(tClaims[i], out owner) && owner != ext)
                        UnityEngine.Debug.LogWarning("[PCG] 地形 " + tClaims[i] + " 原本由 " + owner.ExtensionName +
                                                     " 认领，现在被 " + ext.ExtensionName + " 覆盖");
                    _terrainByKind[tClaims[i]] = ext;
                }
            }

            RegionType[] rClaims = ext.RegionClaims;
            if (rClaims != null)
            {
                for (int i = 0; i < rClaims.Length; i++)
                {
                    IMapExtension owner;
                    if (_regionByKind.TryGetValue(rClaims[i], out owner) && owner != ext)
                        UnityEngine.Debug.LogWarning("[PCG] 区域 " + rClaims[i] + " 原本由 " + owner.ExtensionName +
                                                     " 认领，现在被 " + ext.ExtensionName + " 覆盖");
                    _regionByKind[rClaims[i]] = ext;
                }
            }
        }

        public bool UnregisterExtension(IMapExtension ext)
        {
            if (ext == null || !_extensions.Remove(ext)) return false;
            DropClaims(_terrainByKind, ext.TerrainClaims, ext);
            DropClaims(_regionByKind, ext.RegionClaims, ext);
            return true;
        }

        private static void DropClaims<TKey>(System.Collections.Generic.Dictionary<TKey, IMapExtension> map,
                                             TKey[] claims, IMapExtension ext)
        {
            if (claims == null) return;
            for (int i = 0; i < claims.Length; i++)
            {
                IMapExtension owner;
                if (map.TryGetValue(claims[i], out owner) && owner == ext) map.Remove(claims[i]);
            }
        }

        /// <summary>给外部用的便捷入口：从 Services.Map 拿宿主并注册。拿不到返回 false。</summary>
        public static bool TryRegisterExtension(IMapExtension ext)
        {
            IMapExtensionHost host = Services.Map as IMapExtensionHost;
            if (host == null) return false;
            host.RegisterExtension(ext);
            return true;
        }

        /// <summary>当前认领表（诊断用）：按判定顺序列出「枚举值:谁认领」。</summary>
        public string ExtensionSummary()
        {
            if (_extensions.Count == 0) return "（空）";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < TerrainOrder.Length; i++)
            {
                IMapExtension ext;
                if (!_terrainByKind.TryGetValue(TerrainOrder[i], out ext)) continue;
                if (sb.Length > 0) sb.Append(" → ");
                sb.Append(TerrainOrder[i]).Append(':').Append(ext.ExtensionName);
            }
            for (int i = 0; i < RegionOrder.Length; i++)
            {
                IMapExtension ext;
                if (!_regionByKind.TryGetValue(RegionOrder[i], out ext)) continue;
                sb.Append(sb.Length > 0 ? " · " : string.Empty);
                sb.Append(RegionOrder[i]).Append(':').Append(ext.ExtensionName);
            }
            return sb.Length > 0 ? sb.ToString() : "（空）";
        }

        // ===================== 加载 =====================
        public bool EnsureLoaded()
        {
            if (_data != null) return true;
            if (_loadTried) return false;
            _loadTried = true;

            _data = MapDataLoader.LoadFromStreamingAssets();
            if (_data == null || _data.Cells == null || _data.Cells.Length == 0)
            {
                _data = null;
                Debug.LogError("[PcgMapSystem] 地图数据没读到。检查 Assets/StreamingAssets/map_winter304x216.json 是否存在。");
                return false;
            }
            try
            {
                PcgLayoutPreparation.Apply(_data, generationSettings);
            }
            catch (System.Exception error)
            {
                _data = null;
                Debug.LogError("[PcgMapSystem] 统一布局加载失败：" + error.Message);
                return false;
            }
            _explored = new bool[_data.Cells.Length];
            if (logOnLoad) Debug.Log(Verify(true));
            return true;
        }

        // ===================== 坐标换算 =====================
        /// <summary>轴向坐标 → MapData 的格子下标（越界返回 -1）。</summary>
        public int IndexOf(HexCoord hex)
        {
            if (_data == null) return -1;
            int row = hex.R;
            int col = hex.Q + ((row - (row & 1)) >> 1);
            if (col < 0 || col >= _data.Cols || row < 0 || row >= _data.Rows) return -1;
            return row * _data.Cols + col;
        }

        /// <summary>格子下标 → 轴向坐标。</summary>
        public HexCoord HexOf(int index)
        {
            if (_data == null || index < 0) return HexCoord.None;
            int cols = _data.Cols;
            int row = index / cols;
            int col = index % cols;
            return new HexCoord(col - ((row - (row & 1)) >> 1), row);
        }

        /// <summary>轴向坐标 → 一格的局部坐标（米，未加根物体偏移）。</summary>
        public bool TryGetLocalPosition(HexCoord hex, out Vector3 local)
        {
            local = Vector3.zero;
            int i = IndexOf(hex);
            if (i < 0) return false;
            MapCell c = _data.Cells[i];
            local = new Vector3(c.X, c.Height, c.Z);
            return true;
        }

        // ===================== IMapSystem =====================
        public TerrainType GetTerrain(HexCoord hex)
        {
            int i = IndexOf(hex);
            if (i < 0) return TerrainType.Snowfield;
            MapCell c = _data.Cells[i];

            // 按 TerrainOrder 的顺序，只问"认领了这个值"的扩展；谁认领先问谁。
            for (int k = 0; k < TerrainOrder.Length; k++)
            {
                IMapExtension ext;
                if (!_terrainByKind.TryGetValue(TerrainOrder[k], out ext)) continue;
                TerrainType t;
                if (ext.TryGetTerrain(hex, c, out t)) return t;
            }
            return TerrainType.Snowfield;
        }

        /// <summary>
        /// 区域。走同一张认领表 —— 现在内置的只有聚落和温泉，
        /// 剩下 5 种（Mine / OldIndustrial / Greenhouse / Ruins / ArkApproach）
        /// 由人文景观层各自写一个 IMapExtension 认领自己的枚举值，本文件不用再改。
        /// </summary>
        public RegionType GetRegion(HexCoord hex)
        {
            int i = IndexOf(hex);
            if (i < 0) return RegionType.Unassigned;
            MapCell c = _data.Cells[i];

            for (int k = 0; k < RegionOrder.Length; k++)
            {
                IMapExtension ext;
                if (!_regionByKind.TryGetValue(RegionOrder[k], out ext)) continue;
                RegionType r;
                if (ext.TryGetRegion(hex, c, out r)) return r;
            }
            return RegionType.Wilderness;
        }

        public bool IsExplored(HexCoord hex)
        {
            int i = IndexOf(hex);
            if (i < 0 || _explored == null) return false;
            return _explored[i];
        }

        public void RevealAround(HexCoord center, int radius)
        {
            if (_explored == null || _data == null) return;
            int r = radius > 0 ? radius : revealRadius;
            for (int dq = -r; dq <= r; dq++)
            {
                int lo = dq - r < 0 ? 0 : dq - r;      // max(dq-r, -r)
                int hi = dq + r > r ? r : dq + r;      // min(dq+r, r)
                for (int dr = lo; dr <= hi; dr++)
                {
                    int i = IndexOf(new HexCoord(center.Q + dq, center.R + dr));
                    if (i >= 0 && i < _explored.Length) _explored[i] = true;
                }
            }
        }

        public bool TryGetWorldPosition(HexCoord hex, out float x, out float y, out float z)
        {
            x = 0f; y = 0f; z = 0f;
            Vector3 local;
            if (!TryGetLocalPosition(hex, out local)) return false;

            Transform root = mapRoot != null ? mapRoot : transform;
            Vector3 w = root != null ? root.TransformPoint(local) : local;
            x = w.x; y = w.y; z = w.z;
            return true;
        }

        // ===================== 给事件系统的附加查询（不在 IMapSystem 里） =====================
        /// <summary>群落索引（-1 = 没算过）。事件系统想要"苔原/冻沼"这种粒度时用它。</summary>
        public int GetBiome(HexCoord hex)
        {
            int i = IndexOf(hex);
            return i < 0 ? -1 : _data.Cells[i].Biome;
        }

        /// <summary>温度（℃）。NaN = 气候层没跑过。</summary>
        public float GetTemperature(HexCoord hex)
        {
            int i = IndexOf(hex);
            return i < 0 ? float.NaN : _data.Cells[i].Temperature;
        }

        /// <summary>聚落等级：0 = 无 / 1 村 / 2 镇 / 3 城。</summary>
        public int GetSettlementLevel(HexCoord hex)
        {
            int i = IndexOf(hex);
            return i < 0 ? 0 : _data.Cells[i].Settlement;
        }

        // ---- 资源查询（2026-11-04 补；数据由 PcgResource 在生成时写进 MapCell）----

        public int GetResources(HexCoord hex)
        {
            int i = IndexOf(hex);
            return i < 0 ? 0 : _data.Cells[i].Resources;
        }

        public string[] ResourceIds => _data != null ? _data.ResourceIds : new string[0];

        public int ResourceIndexOf(string resourceId)
        {
            return _data != null ? _data.ResourceIndexOf(resourceId) : -1;
        }

        public bool HasResource(HexCoord hex, string resourceId)
        {
            int i = IndexOf(hex);
            if (i < 0) return false;
            int k = ResourceIndexOf(resourceId);
            return k >= 0 && PcgResource.Has(_data.Cells[i], k);
        }

        public int GetResourceAmount(HexCoord hex, string resourceId)
        {
            int i = IndexOf(hex);
            if (i < 0) return 0;
            int k = ResourceIndexOf(resourceId);
            return k < 0 ? 0 : PcgResource.AmountOf(_data.Cells[i], k);
        }

        /// <summary>从世界坐标反查最近的一格（停车判定用）。</summary>
        public bool TryWorldToHex(float wx, float wy, float wz, out HexCoord hex)
        {
            hex = HexCoord.None;
            if (_data == null) return false;
            Transform root = mapRoot != null ? mapRoot : transform;
            Vector3 local = root != null ? root.InverseTransformPoint(new Vector3(wx, wy, wz)) : new Vector3(wx, wy, wz);

            // odd-r offset 反算：row 由 z 定，col 再由 x 减去该行的半格偏移。
            float rowF = local.z / 1.5f;
            int row = Mathf.RoundToInt(rowF);
            if (row < 0 || row >= _data.Rows) return false;

            float offset = (row & 1) == 1 ? _data.CellW * 0.5f : 0f;
            float colF = (local.x - offset) / _data.CellW;
            int col = Mathf.RoundToInt(colF);
            if (col < 0 || col >= _data.Cols) return false;

            hex = new HexCoord(col - ((row - (row & 1)) >> 1), row);
            return true;
        }

        // ===================== 自检 =====================
        /// <summary>
        /// 坐标契约自检：拿 JSON 里的 nb[]（邻居索引）校验 Directions 的六个方向。
        /// 命中率不是 100% 就说明 odd-r / even-r 搞反了 —— 那比任何 bug 都严重。
        /// </summary>
        public string Verify(bool verbose)
        {
            if (_data == null) return "[PcgMapSystem] 无数据，无法自检。";

            int cells = _data.Cells.Length;
            int probed = 0, hit = 0, miss = 0;
            int[] terrCount = new int[MapData.TerrainCount];

            for (int i = 0; i < cells; i += 97)          // 质数步长，避开和 128 对齐
            {
                MapCell c = _data.Cells[i];
                if (c.Terrain >= 0 && c.Terrain < terrCount.Length) terrCount[c.Terrain]++;
                if (c.Neighbours == null || c.Neighbours.Length == 0) continue;

                HexCoord h = HexOf(i);
                for (int d = 0; d < 6; d++)
                {
                    int ni = IndexOf(h + HexCoord.Directions[d]);
                    if (ni < 0) continue;                // 边界格，跳过
                    probed++;
                    if (System.Array.IndexOf(c.Neighbours, ni) >= 0) hit++;
                    else miss++;
                }
            }

            float rate = probed > 0 ? (float)hit / probed : 0f;
            string head = string.Format(
                "[PcgMapSystem] 就绪：{0}×{1} / {2} 格；邻居方向自检 {3}/{4}（{5:P1}）",
                _data.Cols, _data.Rows, cells, hit, probed, rate);

            if (miss > 0)
            {
                Debug.LogError(head + " —— 有方向对不上，odd-r 契约可能被改坏了。");
            }
            if (!verbose) return head;

            return head + string.Format(
                "\n  地形分布：山 {0} / 雪原 {1} / 平原 {2} / 森林 {3} / 湖 {4} / 河 {5}" +
                "\n  扩展链：{6}",
                terrCount[0], terrCount[1], terrCount[2], terrCount[3], terrCount[4], terrCount[5],
                ExtensionSummary());
        }

        // ===================== 菜单自检（不开 Play 也能测） =====================
        /// <summary>
        /// Inspector 右上角齿轮 →「自检：坐标契约 + 扩展链」，或组件右键菜单。
        /// 不需要进 Play 模式：数据是从 StreamingAssets 读的，扩展链在 Awake 就注册好了。
        /// </summary>
        [ContextMenu("自检：坐标契约 + 扩展链")]
        private void VerifyFromMenu()
        {
            if (_extensions.Count == 0) RegisterBuiltins();   // 编辑器里 Awake 可能还没跑
            if (!EnsureLoaded()) return;
            Debug.Log(Verify(true));
        }
    }
}
