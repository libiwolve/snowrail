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
    /// 地形与区域**不写死在这里**，走 IMapExtension 扩展链（见 IMapExtension.cs）：
    /// 加人工矿洞 / 遗迹 / 温室时，自己写一个 IMapExtension 注册进来就行，
    /// 不用改这个文件。内置的四条（水面/基础地形/聚落/温泉）也是按同一套注册的。
    /// </remarks>
    public sealed class PcgMapSystem : MonoBehaviour, IMapSystem, IMapExtensionHost
    {
        [Tooltip("PCG 地图根物体（世界坐标 = 它的 TransformPoint(格局部坐标)）。留空 = 用本物体。")]
        [SerializeField] private Transform mapRoot;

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

        public string SystemName { get { return "Map"; } }
        public bool IsReady { get { return _data != null; } }
        public MapData Data { get { return _data; } }
        public int Grid { get { return _data != null ? _data.Grid : 0; } }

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
            // 按优先级降序：大的先被问到；同优先级保持注册先后（稳定排序靠插入位置）。
            _extensions.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        }

        public bool UnregisterExtension(IMapExtension ext)
        {
            return ext != null && _extensions.Remove(ext);
        }

        /// <summary>给外部用的便捷入口：从 Services.Map 拿宿主并注册。拿不到返回 false。</summary>
        public static bool TryRegisterExtension(IMapExtension ext)
        {
            IMapExtensionHost host = Services.Map as IMapExtensionHost;
            if (host == null) return false;
            host.RegisterExtension(ext);
            return true;
        }

        /// <summary>扩展链的当前顺序（诊断用）。</summary>
        public string ExtensionSummary()
        {
            if (_extensions.Count == 0) return "（空）";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _extensions.Count; i++)
            {
                if (i > 0) sb.Append(" → ");
                sb.Append(_extensions[i].ExtensionName).Append('(').Append(_extensions[i].Priority).Append(')');
            }
            return sb.ToString();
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
                Debug.LogError("[PcgMapSystem] 地图数据没读到。检查 Assets/StreamingAssets/map_winter128.json 是否存在。");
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
            int g = _data.Grid;
            if (col < 0 || col >= g || row < 0 || row >= g) return -1;
            return row * g + col;
        }

        /// <summary>格子下标 → 轴向坐标。</summary>
        public HexCoord HexOf(int index)
        {
            if (_data == null || index < 0) return HexCoord.None;
            int g = _data.Grid;
            int row = index / g;
            int col = index % g;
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

            // 按优先级问一圈扩展，第一个认领的生效；没人认领就是雪原。
            for (int k = 0; k < _extensions.Count; k++)
            {
                TerrainType t;
                if (_extensions[k].TryGetTerrain(hex, c, out t)) return t;
            }
            return TerrainType.Snowfield;
        }

        /// <summary>
        /// 区域。走同一条扩展链 —— 现在内置的只有聚落(100)和温泉(80)，
        /// 剩下 5 种（Mine / OldIndustrial / Greenhouse / Ruins / ArkApproach）
        /// 由人文景观层各自写一个 IMapExtension 注册进来，本文件不用再改。
        /// </summary>
        public RegionType GetRegion(HexCoord hex)
        {
            int i = IndexOf(hex);
            if (i < 0) return RegionType.Unassigned;
            MapCell c = _data.Cells[i];

            for (int k = 0; k < _extensions.Count; k++)
            {
                RegionType r;
                if (_extensions[k].TryGetRegion(hex, c, out r)) return r;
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
            if (_explored == null) return;
            int r = radius > 0 ? radius : revealRadius;
            int g = _data.Grid;
            for (int dq = -r; dq <= r; dq++)
            {
                int lo = dq - r < 0 ? 0 : dq - r;      // max(dq-r, -r)
                int hi = dq + r > r ? r : dq + r;      // min(dq+r, r)
                for (int dr = lo; dr <= hi; dr++)
                {
                    int i = IndexOf(new HexCoord(center.Q + dq, center.R + dr));
                    if (i >= 0 && i < _explored.Length) _explored[i] = true;
                }
                if (g <= 0) break;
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
            int g = _data.Grid;
            if (row < 0 || row >= g) return false;

            float offset = (row & 1) == 1 ? _data.CellW * 0.5f : 0f;
            float colF = (local.x - offset) / _data.CellW;
            int col = Mathf.RoundToInt(colF);
            if (col < 0 || col >= g) return false;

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

            int grid = _data.Grid;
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
                "[PcgMapSystem] 就绪：{0}×{0} / {1} 格；邻居方向自检 {2}/{3}（{4:P1}）",
                grid, cells, hit, probed, rate);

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
