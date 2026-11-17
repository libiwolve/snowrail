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
using Snowrail.Map.Presentation;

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

        [Tooltip("可替换的地图输入。旧场景留空时继续使用现役默认地图。")]
        public PcgMapSource mapSource;

        [Tooltip("RevealAround 的默认半径（0 = 只揭本格）")]
        [SerializeField] private int revealRadius = 1;

        [Tooltip("加载时在 Console 打印自检结果")]
        [SerializeField] private bool logOnLoad = true;

        private MapData _data;
        private IMapSurface _surface;
        public IMapSurface Surface => _surface;
        /// <summary>Bind the same prepared surface used to generate the environment, without altering logical cells.</summary>
        public void AdoptPreparedSurface(IMapSurface surface)
        {
            if(surface==null||_data==null||!object.ReferenceEquals(surface.Map,_data))throw new System.ArgumentException("地表查询必须绑定当前已准备地图。");
            if(_surface!=null&&!object.ReferenceEquals(_surface,surface))throw new System.InvalidOperationException("不能替换运行中的地图表面。");
            _surface=surface;
        }
        public bool TryGetLocalSurfaceHeight(float x,float z,out float y)
        {
            y=0;return _surface!=null&&_surface.TrySample(x,z,out y);
        }
        /// <summary>Exterior place at an arbitrary map-local location. Wilderness returns false; no train relocation.</summary>
        public bool TryGetPlaceAtLocalPosition(float x,float z,out PcgPlaceInfo place)
        {
            place=null;
            return _data?.Layout!=null && TryGetSurfaceCell(x,z,out int id) && _data.Layout.TryGetPlaceAtCell(id,out place);
        }
        public bool TryGetSurfaceCell(float x,float z,out int closest)
            => TryGetSurfaceCell(x,z,out closest,out _);
        public bool TryGetSurfaceCell(float x,float z,out int closest,out float height)
        {
            closest=-1;height=0;
            if(_data==null||!TryGetLocalSurfaceHeight(x,z,out height))return false;
            var first=_data.Cells[0];
            int row=Mathf.Clamp(Mathf.RoundToInt((z-first.Z)/(_data.CellW*.8660254f)),0,_data.Rows-1);
            int col=Mathf.Clamp(Mathf.RoundToInt((x-first.X)/_data.CellW-(row&1)*.5f),0,_data.Cols-1);
            var cell=_data.Cells[row*_data.Cols+col];closest=cell.Index;
            float best=(cell.X-x)*(cell.X-x)+(cell.Z-z)*(cell.Z-z);
            foreach(int id in cell.Neighbours)
            {
                var next=_data.Cells[id];float distance=(next.X-x)*(next.X-x)+(next.Z-z)*(next.Z-z);
                if(distance<best || (distance==best&&id<closest)){best=distance;closest=id;}
            }
            return true;
        }
        private byte[] _explored;
        public int ExplorationRevision {get;private set;}
        public int ExploredCount {get;private set;}
        void ResetExploration(int cells){_explored=new byte[cells];ExploredCount=0;ExplorationRevision++;}
        public void CopyExploration(byte[] target)
        {
            if(_explored==null||target==null||target.Length!=_explored.Length)throw new System.ArgumentException("探索记录尺寸不符。");
            System.Buffer.BlockCopy(_explored,0,target,0,target.Length);
        }
        public void MergeExploration(byte[] cells)
        {
            if(_explored==null||cells==null||cells.Length!=_explored.Length)throw new System.ArgumentException("探索记录与当前地图不符。");
            int previous=ExploredCount;
            foreach(byte value in cells)if(value!=0&&value!=255)throw new System.ArgumentException("无效的探索记录。");
            for(int i=0;i<cells.Length;i++)if(cells[i]!=0&&_explored[i]==0){_explored[i]=255;ExploredCount++;}
            if(ExploredCount!=previous)ExplorationRevision++;
        }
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
            RegisterExtension(new PcgSettlementExtension(this));
            RegisterExtension(new PcgGeothermalExtension());
        }

        public int ExtensionCount { get { return _extensions.Count; } }

        System.Collections.Generic.HashSet<int> stationRegionCells;
        System.Collections.Generic.Dictionary<int,PcgPlaceInfo> platformPlaces;
        internal bool TryGetPlatformPlace(int id,out PcgPlaceInfo place)
        {place=null;return platformPlaces!=null&&platformPlaces.TryGetValue(id,out place);}
        internal bool InStationRegion(int id)=>stationRegionCells!=null&&stationRegionCells.Contains(id);
        internal void BindPublishedRegions(Snowrail.Train.RailCurveSource rail,PcgStationTable stations,
            Snowrail.Map.Presentation.PcgSettlementRailStop[] stops=null)
        {
            var layout=_data.Layout;
            stationRegionCells=PcgStationRegionCells.Build(_data,rail,stations);
            platformPlaces=PcgBranchPlatformCells.Build(_data);
            var stopPlaces=Snowrail.Map.Presentation.PcgSettlementStopRegions.Build(_data,rail,stops);
            foreach(var pair in stopPlaces)
            {
                if(platformPlaces.TryGetValue(pair.Key,out var existing)&&existing.PlaceId!=pair.Value.PlaceId)
                    throw new System.InvalidOperationException("聚落停靠点与支线站台的归属冲突："+pair.Key);
            }
            foreach(var pair in stopPlaces)
            {
                platformPlaces[pair.Key]=pair.Value;
                string kind=pair.Value.Kind;
                if(kind=="town"||kind=="city"||kind=="village"||kind=="dwelling")stationRegionCells.Add(pair.Key);
            }
            foreach(var place in layout.Places)
            {
                RegionType region;
                if(place.Kind=="mine")region=RegionType.Mine;
                else if(place.Kind=="farm")region=RegionType.Greenhouse;
                else continue;
                if(!_regionByKind.ContainsKey(region))RegisterExtension(new PcgPlaceKindRegion(this,layout,place.Kind,region));
            }
        }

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
        /// <summary>Uses the exact prepared world owned by the scene bootstrap; does not reload or rebuild its mask.</summary>
        public void AdoptPreparedData(MapData data, PcgSettings settings)
        {
            if (data == null || data.Cells == null || data.Cells.Length == 0 ||
                data.Layout == null || data.Placement == null || data.Settlements == null || !settings)
                throw new System.ArgumentException("地图必须先完成统一布局、净空与信息查询初始化。");
            if (_data != null && !object.ReferenceEquals(_data, data))
                throw new System.InvalidOperationException("地图服务已经初始化，不能替换正在使用的世界。");
            if (object.ReferenceEquals(_data, data)) return;
            generationSettings = settings;
            _data = data;
            ResetExploration(data.Cells.Length);
            _loadTried = true;
        }

        public bool EnsureLoaded()
        {
            if (_data != null) return true;
            if (_loadTried) return false;
            _loadTried = true;

            try { _data = mapSource ? mapSource.Load() : MapDataLoader.LoadFromStreamingAssets(); }
            catch (System.Exception error)
            {
                Debug.LogError("[PcgMapSystem] 地图输入加载失败：" + error.Message);
                return false;
            }
            if (_data == null || _data.Cells == null || _data.Cells.Length == 0)
            {
                _data = null;
                Debug.LogError("[PcgMapSystem] 地图数据没读到。检查绑定的地图输入，或旧场景的默认地图文件。");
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
            ResetExploration(_data.Cells.Length);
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
            float height=c.Height;
            if(_surface!=null&&!_surface.TrySample(c.X,c.Z,out height))return false;
            local = new Vector3(c.X, height, c.Z);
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
        /// 区域按认领表查询。已发布的农区和矿口从地点占地认领 Greenhouse / Mine；
        /// 城镇用实际预留格与站台轨道段，不将周边整片荒野划为聚居地。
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
            return _explored[i]!=0;
        }

        public void RevealAround(HexCoord center, int radius)
        {
            if (_explored == null || _data == null || IndexOf(center)<0) return;
            int r = Mathf.Clamp(radius > 0 ? radius : revealRadius,0,_data.Cols+_data.Rows);
            int previous=ExploredCount;
            for (int dq = -r; dq <= r; dq++)
            {
                int lo = Mathf.Max(-r,-dq-r);
                int hi = Mathf.Min(r,-dq+r);
                for (int dr = lo; dr <= hi; dr++)
                {
                    int i = IndexOf(new HexCoord(center.Q + dq, center.R + dr));
                    if (i >= 0 && _explored[i]==0){_explored[i]=255;ExploredCount++;}
                }
            }
            if(ExploredCount!=previous)ExplorationRevision++;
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
