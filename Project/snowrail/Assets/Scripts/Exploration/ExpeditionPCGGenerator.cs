// =============================================================================
//  ExpeditionPCGGenerator.cs —— 进入「外出探险」时自动生成整张地图
//  归属：Scripts/Exploration/
//
//  顺序（用户口径）：**先生成节点，再在已有节点基础上生成地形**，最后道具。
//
//  它做五件事：
//    ① 用上下文派生的种子调 ExpeditionMapPlanner（节点 → 地形 → 道具 → 规则校验）；
//    ② 写进 ExplorationGraph，并生成 BP_N_<Node_ID>_Top 锚点（installer 靠它找位置）；
//    ③ 画墨线虚线（节点连线）、纸底+墨环节点标记；
//    ④ 把 biome 网格烘焙成一张 RGBA 地形叠加层，盖在羊皮纸上（纸纹仍然透出来）；
//    ⑤ 按规则播撒道具（树簇 / 石 / 小屋），并按种子复现。
//
//  ★ Node_ID 就是 ExplorationNodeDefinition.Id（形如 "N03"），后续分配事件认这个。
//  ★ 坐标系：规划器用「地图板中心」为原点的本地坐标；这里统一加 _mapCenterZ 变世界坐标。
//    尺寸/中心优先从场景里的 MapPlate_Parchment 读（SyncMapFrameFromPlate），
//    板子被挪动也不会错位（R01）；Inspector 里的值只作兜底。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;
using Snowrail.Events;
using UnityEngine;

namespace Snowrail.Exploration
{
    [DefaultExecutionOrder(-9000)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/探险/PCG 生成器 (ExpeditionPCGGenerator)")]
    public sealed class ExpeditionPCGGenerator : MonoBehaviour
    {
        [Header("种子 / 上下文（R09）")]
        [Tooltip("固定种子。关掉「按下车上下文派生」时用它。")]
        [SerializeField] private int _seed = 20261024;

        [Tooltip("按 Core 全局状态派生种子：同一次下车上下文（区域/天数/格子）→ 同一张图。")]
        [SerializeField] private bool _useContextSeed = true;

        [Header("地图板（R01）")]
        [Tooltip("必须和 MapPlate_Parchment 的尺寸、中心一致。")]
        [SerializeField] private float _mapWidth = 25.46f;
        [SerializeField] private float _mapLength = 16.26f;
        [SerializeField] private float _mapCenterZ = -1.6f;

        [Header("约束规则（R01–R10，详见 Docs/探险地形生成规则.md）")]
        [SerializeField] private ExpeditionTerrainRules _rules = ExpeditionTerrainRules.Default();

        [Header("下车点建筑")]
        [Tooltip("留空则从 Resources/Expedition/LandingArt 读；复用沙盘建筑模块 prefab。")]
        [SerializeField] private ExpeditionLandingArt _landingArt;

        [Header("沙盘事实地表")]
        [Tooltip("留空读取 Resources/Expedition/SurfaceArt；必须包含全部 13 种地表。")]
        [SerializeField] private ExpeditionSurfaceArt _surfaceArt;
        [Tooltip("按沙盘地区使用环境地物；关闭可查看旧通用素材。") ]
        [SerializeField] private bool _useBiomeEnvironment = true;
        [Tooltip("留空读取 Resources/Expedition/EnvironmentArt；沙漠素材仅备用。") ]
        [SerializeField] private ExpeditionEnvironmentArt _environmentArt;
        public int EnvironmentPropCount { get; private set; }
        [Tooltip("独立预览用的真实沙盘快照；正式下车上下文优先。")]
        [SerializeField] private TextAsset _previewContext;

        [Header("美术资源（Terrain 套图，8 张）")]
        [SerializeField] private Texture2D _snowTexture;
        [SerializeField] private Texture2D _forestTexture;
        /// <summary>羊皮纸底（R01）：烘焙时直接合成进地形层，避免透明混合把画面洗白。</summary>
        [SerializeField] private Texture2D _paperTexture;
        [Tooltip("顺序固定：Pine_A / Pine_B / Pine_C / PineCluster")]
        [SerializeField] private Texture2D[] _treeSprites;
        /// <summary>整片树丛（6 棵一图），密林的主体；三张轮换。</summary>
        [SerializeField] private Texture2D[] _forestClumps;
        [SerializeField] private Texture2D[] _rockSprites;
        [SerializeField] private Texture2D _cabinSprite;
        [Tooltip("顺序固定：Mountain_A / Mountain_B / Mountain_C")]
        [SerializeField] private Texture2D[] _mountainSprites;
        [SerializeField] private Texture2D _lakeSprite;
        [SerializeField] private Texture2D _slopeSprite;
        [Tooltip("顺序固定：TinySlope_A / TinySlope_B / TinySlope_C（雪白小地形）")]
        [SerializeField] private Texture2D[] _tinySlopes;

        [Header("POI 地标：节点上方建筑插画 + 名牌（2026-10-24）")]
        [SerializeField] private Texture2D[] _poiSprites;
        [SerializeField] private Texture2D[] _poiLabels;
        [SerializeField] private bool _showPoi = true;

        [Header("事件地标 3D（可选，优先于 2D 插画）")]
        [Tooltip("留空则从 Resources/Expedition/EventLandmarks 读；顺序需与 ExpeditionPoiKinds 一致。")]
        [SerializeField] private ExpeditionPoiArt _poiArt;
        [SerializeField] private bool _use3DPoi = true;

        [Header("沙盘美术（P0：与沙盘同一套层系统）")]
        [Tooltip("开启后不再烘焙纸面地形/精灵道具，改用沙盘层系统（地形/雪/水/树/石）。")]
        [SerializeField] private bool _worldArt;
        [SerializeField] private ExpeditionWorldArt _worldArtAsset;

        private Snowrail.Map.PCG.MapData _worldData;
        private GameObject _worldRoot;

        [Header("表现")]
        [Tooltip("进入场景后把镜头对准起点；Civ 式相机仍然可以自由平移。")]
        [SerializeField] private bool _focusCameraOnStart = true;
        [SerializeField] private bool _verboseLog = true;

        // ---------------- 运行时只读 ----------------
        private readonly List<ExpeditionNodeSpec> _specs = new List<ExpeditionNodeSpec>();
        private ExpeditionBiome[] _nodeBiomes;
        private ExpeditionMapPlan _plan;
        private ExpeditionMapReport _report;
        private int _clumpCursor;
        private Texture2D _bakedTerrain;
        private Texture2D _shadowTexture;
        private Color32[] _paperPx;
        private int _paperW, _paperH;
        private bool _paperReady;
        private Transform _generatedRoot;
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly Dictionary<string, Material> _materialCache = new Dictionary<string, Material>();
        private Mesh _propMesh;
        private Mesh _centeredQuad;
        private static readonly int TerrainQueue = 2800;
        private static readonly int FeatureQueue = 2850;
        private static readonly int DriftQueue = 2860;
        private static readonly int LinkQueue = 2900;
        private static readonly int PropQueueBase = 3000;
        private static readonly int MarkerQueue = 3500;

        public IReadOnlyList<ExpeditionNodeSpec> Specs => _specs;
        public ExpeditionMapReport Report => _report;
        public ExpeditionMapPlan Plan => _plan;
        public ExpeditionTerrainRules Rules => _rules;

        // ---------------- 只读贴图访问（编辑器「核对美术尺寸表」用）----------------
        public Texture2D TreeSprite(int i) =>
            _treeSprites != null && i >= 0 && i < _treeSprites.Length ? _treeSprites[i] : null;
        public Texture2D ClumpSprite(int i) =>
            _forestClumps != null && i >= 0 && i < _forestClumps.Length ? _forestClumps[i] : null;
        public Texture2D RockSprite(int i) =>
            _rockSprites != null && i >= 0 && i < _rockSprites.Length ? _rockSprites[i] : null;
        public Texture2D CabinSprite() => _cabinSprite;
        public Texture2D PoiSprite(int i) =>
            _poiSprites != null && i >= 0 && i < _poiSprites.Length ? _poiSprites[i] : null;
        public Texture2D MountainSprite(int i) =>
            _mountainSprites != null && i >= 0 && i < _mountainSprites.Length ? _mountainSprites[i] : null;
        public Texture2D LakeSprite() => _lakeSprite;
        public Texture2D DriftSprite(int i) =>
            _tinySlopes != null && i >= 0 && i < _tinySlopes.Length ? _tinySlopes[i] : null;

        public ExpeditionBiome GetNodeBiome(int index) =>
            _nodeBiomes != null && index >= 0 && index < _nodeBiomes.Length ? _nodeBiomes[index] : ExpeditionBiome.Snow;

        /// <summary>所有 Node_ID（按层序），事件分配就用这个列表。</summary>
        public IEnumerable<string> NodeIds
        {
            get { foreach (var s in _specs) yield return s.Id; }
        }

        // ------------------------------------------------------------------
        private void Awake()
        {
            if (_rules == null) _rules = ExpeditionTerrainRules.Default();
            _rules.Sanitize();
            SyncMapFrameFromPlate();
            CheckPlateMaterial();
#if UNITY_EDITOR
            // 美术资产经常整目录换名（Terrain_C → Terrain_B）。场景里的旧引用一旦断掉，
            // 编辑器里先按路径自动补一次，至少 Play 能出图；正式包装前跑一次「重新绑定」菜单并保存场景。
            if (!_worldArt && !HasAllArt()) EditorAutoBindArt();
#endif
        }

#if UNITY_EDITOR
        private bool HasAllArt()
        {
            return _snowTexture != null && _forestTexture != null && _cabinSprite != null
                && _treeSprites != null && _treeSprites.Length >= 6
                && _rockSprites != null && _rockSprites.Length >= 2
                && _mountainSprites != null && _mountainSprites.Length >= 3
                && _mountainSprites[0] != null && _lakeSprite != null
                && _tinySlopes != null && _tinySlopes.Length >= 3 && _tinySlopes[0] != null
                && _poiSprites != null && _poiSprites.Length >= 6 && _poiSprites[0] != null;
        }

        /// <summary>
        /// 按文件夹重新绑定 Terrain 资产（编辑器专用）。
        /// **当前唯一在用套图是 Terrain_D/**；`Assets/_UnusedArt/` 下归档的旧套图
        /// （Terrain / Terrain_B / TerrainAgnes / TerrainInk / TerrainUnified）**不再参与自动绑定**，
        /// 免得换图时悄悄绑到旧画风。找不到就返回 false，不报错。
        /// </summary>
        public bool EditorAutoBindArt()
        {
            var guids = UnityEditor.AssetDatabase.FindAssets("Ground_Snow t:Texture2D");
            string best = null;
            int bestRank = -1;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                // 归档目录（含旧套图）不参与：它们只是备份/对照，画风已经不同了
                if (path.IndexOf("/_UnusedArt/", System.StringComparison.Ordinal) >= 0) continue;
                // 当前默认 D 版冷调在 Terrain_D/
                int rank = path.IndexOf("/Terrain_D/", System.StringComparison.Ordinal) >= 0 ? 5 : 1;
                if (rank > bestRank) { bestRank = rank; best = path; }
            }
            if (string.IsNullOrEmpty(best)) return false;

            string dir = System.IO.Path.GetDirectoryName(best).Replace('\\', '/');
            var snow = EnsureReadable(UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Ground_Snow.png"));
            var forest = EnsureReadable(UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Ground_Forest.png"));
            var cabin = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Cabin.png");
            var rock = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Rock.png");
            var pineA = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Pine_A.png");
            var pineB = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Pine_B.png");
            var pineC = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Pine_C.png");
            var cluster = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_PineCluster.png");
            var pineD = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Pine_D.png");
            var pineE = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Pine_E.png");
            var rockB = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Rock_B.png");
            var mountainA = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Mountain_A.png");
            var mountainB = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Mountain_B.png");
            var mountainC = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Mountain_C.png");
            var lake = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Lake.png");
            var slope = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_Slope.png");
            var tinyA = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_TinySlope_A.png");
            var tinyB = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_TinySlope_B.png");
            var tinyC = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_TinySlope_C.png");
            if (snow == null || forest == null) return false;

            _snowTexture = snow;
            _forestTexture = forest;
            // 纸纹要合成进地形（见 BuildTerrain），否则会出现"地形/边框两张纸"的接缝
            _paperTexture = EnsureReadable(UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Textures/Exploration/ParchmentBase_Cool.png"));
            _cabinSprite = cabin;
            _rockSprites = new[] { rock, rockB };
            _treeSprites = new[] { pineA, pineB, pineC, cluster, pineD, pineE };
            var clumpA = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_ForestClump_A.png");
            var clumpB = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_ForestClump_B.png");
            var clumpC = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Prop_ForestClump_C.png");
            _forestClumps = new[] { clumpA, clumpB, clumpC };
            _mountainSprites = new[] { mountainA, mountainB, mountainC };
            _lakeSprite = lake;
            _slopeSprite = slope;
            _tinySlopes = new[] { tinyA, tinyB, tinyC };

            var poiNames = new[] { "Prop_POI_Camp", "Prop_POI_Tower", "Prop_POI_Ruins",
                                   "Prop_POI_Chapel", "Prop_POI_Depot", "Prop_POI_Beacon" };
            var poi = new Texture2D[poiNames.Length];
            for (int i = 0; i < poiNames.Length; i++)
                poi[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + poiNames[i] + ".png");
            _poiSprites = poi;

            var labelNames = new[] { "Label_Camp", "Label_Tower", "Label_Ruins",
                                     "Label_Chapel", "Label_Depot", "Label_Beacon" };
            var labs = new Texture2D[labelNames.Length];
            for (int i = 0; i < labelNames.Length; i++)
                labs[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + labelNames[i] + ".png");
            _poiLabels = labs;
            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log("[PCG] 已按路径绑定地形资产：" + dir);
            return true;
        }

        /// <summary>地面贴图要在 CPU 侧采样，没开 Read/Write 就在编辑器里顺手开一下。</summary>
        private static Texture2D EnsureReadable(Texture2D tex)
        {
            if (tex == null || tex.isReadable) return tex;
            string path = UnityEditor.AssetDatabase.GetAssetPath(tex);
            var importer = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter;
            if (importer == null) return tex;
            importer.isReadable = true;
            importer.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
#endif

        private void Start()
        {
            GenerateAll();
            if (_focusCameraOnStart && Application.isPlaying) StartCoroutine(FocusCameraNextFrame());
        }

        private void OnDestroy()
        {
            if (_bakedTerrain != null) Destroy(_bakedTerrain);
            if (_shadowTexture != null) Destroy(_shadowTexture);
            for (int i = 0; i < _runtimeMaterials.Count; i++)
                if (_runtimeMaterials[i] != null) Destroy(_runtimeMaterials[i]);
            _runtimeMaterials.Clear();
            _materialCache.Clear();
            if (_propMesh != null) Destroy(_propMesh);
            if (_centeredQuad != null) Destroy(_centeredQuad);
        }

        // ==================================================================
        //  主流程
        // ==================================================================
        public void GenerateAll()
        {
            if (_rules == null) _rules = ExpeditionTerrainRules.Default();
            _rules.Sanitize();
            SyncMapFrameFromPlate();

            int seed = ResolveSeed();

            // 规划器负责：节点 → 地形 → 道具 → 校验（硬约束不过就换种子重试，R10）
            // ★ 有下车上下文时，地形/水陆/聚落一律来自沙盘事实；拿不到上下文才退回随机预览。
            var bundle = ExpeditionContextSlot.Bundle;
            var context = bundle != null ? bundle.context : ExpeditionContextSlot.Current;
            if (bundle != null)
            {
                try
                {
                    bundle.Validate();
                }
                catch (System.Exception ex)
                {
                    Debug.LogError("[PCG] 下车组合包校验失败，停止生成：" + ex.Message);
                    return;
                }
                if (context == null || !context.MapEntrySuitable)
                {
                    Debug.LogError("[PCG] 下车点不适合生成地图：" +
                                   (context != null && context.Area != null ? context.Area.Rejection : "缺少 context"));
                    return;
                }
            }
            if(context==null && _previewContext!=null)
                context=Snowrail.Map.PCG.PcgExplorationContext.FromJson(_previewContext.text);
            var station = ExpeditionContextSlot.Station;
            ExpeditionWalkGrid roadsideGrid=null;
            EventSystem eventSystem = EventSystem.Instance;
            if (Application.isPlaying && eventSystem == null)
            {
                Debug.LogError("[PCG] 探险地图必须由已初始化的 EventSystem 为每个节点分配真实剧情。");
                return;
            }
            if (station != null)
            {
                _worldArt = true;
                _plan = station.Build(_rules, out _report);
            }
            else if (context != null && ExpeditionRoadsideProfile.Load().walkEveryCell)
            {
                _worldArt=true;
                var config=ExpeditionRoadsideProfile.Load();
                _plan=ExpeditionRoadsideLayout.Build(context,_rules,config,
                    eventSystem!=null ? eventSystem.AssignExpeditionNodeEvents : (Func<ExpeditionMapPlan,bool>)null,
                    eventSystem!=null ? eventSystem.ValidateExpeditionNodeEvents : (Func<ExpeditionMapPlan,bool>)null,
                    eventSystem!=null ? eventSystem.AdvanceExpeditionNodeEventAssignment : (Func<ExpeditionMapPlan,bool>)null,
                    out roadsideGrid,out _report);
            }
            else if (eventSystem != null)
            {
                Func<ExpeditionMapPlan, bool> assignEvents = eventSystem.AssignExpeditionNodeEvents;
                Func<ExpeditionMapPlan, bool> validateEvents = eventSystem.ValidateExpeditionNodeEvents;
                Func<ExpeditionMapPlan, bool> advanceEvents = eventSystem.AdvanceExpeditionNodeEventAssignment;
                if (context != null)
                    _plan = ExpeditionMapPlanner.Build(context, _rules, assignEvents, validateEvents, advanceEvents, out _report);
                else
                    _plan = ExpeditionMapPlanner.Build(seed, _rules, assignEvents, validateEvents, advanceEvents, out _report);
            }
            else if (context != null)
                _plan = ExpeditionMapPlanner.Build(context, _rules, out _report);
            else
                _plan = ExpeditionMapPlanner.Build(seed, _rules, out _report);
            if (_plan == null)
            {
                Debug.LogError("[PCG] 规划失败：" + (_report != null ? _report.Summary() : "没有可用结果"));
                return;
            }

            if (_report == null || !_report.Passed)
            {
                Debug.LogError("[PCG] 地图硬约束校验失败，停止生成。" +
                    (_report != null ? " " + _report.Summary() : string.Empty));
                return;
            }
            if (!_plan.EventAssignmentValid)
            {
                Debug.LogError("[PCG] 至少一个节点没有可匹配的地理事件，停止生成。" +
                    (_report != null ? " " + _report.Summary() : string.Empty));
                return;
            }
            _specs.Clear();
            if (station?.Profile.worldArt != null || roadsideGrid != null)
            {
                _mapWidth = _plan.MapWidth;
                _mapLength = _plan.MapLength;
            }
            _specs.AddRange(_plan.Nodes);
            _nodeBiomes = _plan.NodeBiomes;

            if (_verboseLog)
            {
                Debug.Log("[PCG] " + (_report != null ? _report.Summary() : "无报告"));
                if (_report != null && !_report.Passed)
                {
                    for (int i = 0; i < _report.Violations.Count && i < 8; i++)
                        Debug.LogWarning("[PCG] 违规 " + _report.Violations[i]);
                }
                Debug.Log("[PCG] seed=" + seed + (Application.isPlaying ? "（进场时间盐，每次不同）" : "（固定，调试用）"));
                Debug.Log("[PCG] Node_ID：" + string.Join(", ", NodeIds));
                int si = _plan.IndexOfStart(), gi = _plan.IndexOfGoal();
                Debug.Log("[PCG] 规则/尺寸：map=" + _rules.Node.MapWidth + "×" + _rules.Node.MapLength
                    + " marginX=" + _rules.Node.EdgeMarginX + " marginZ=" + _rules.Node.EdgeMarginZ
                    + "｜plan=" + _plan.MapWidth + "×" + _plan.MapLength
                    + "｜start=" + (si >= 0 ? _specs[si].X.ToString("F3") + "," + _specs[si].Z.ToString("F3") : "-")
                    + "｜goal=" + (gi >= 0 ? _specs[gi].X.ToString("F3") + "," + _specs[gi].Z.ToString("F3") : "-"));
            }

            SyncGraph();
            BuildAnchors();

            if (_worldArt)
            {
                BuildWorldArt(context);
                LiftGraphNodesToGround();
                HidePaperPlate();
                BuildLinks();
                BuildNodeMarkers();
                LiftOverlaysToGround();
                if (station != null) station.BuildModels(_generatedRoot, GroundY, _mapCenterZ);
                else if (!_plan.FreeWalking) { BuildWorldNodeProps(); BuildStartStation(); }
            }
            else
            {
                BuildLinks();
                BuildNodeMarkers();
                BuildTerrain();
                ScatterProps();
                PlaceFeatures();
                PlaceDrifts();
            }

            if (station?.Streets != null && station.Profile.walkEveryCell)
            {
                var walk = GetComponent<ExpeditionBoardWalk>() ?? gameObject.AddComponent<ExpeditionBoardWalk>();
                walk.Build(station, _plan, GroundY, _mapCenterZ, _generatedRoot);
            }
            else if (roadsideGrid != null)
            {
                var walk=GetComponent<ExpeditionBoardWalk>() ?? gameObject.AddComponent<ExpeditionBoardWalk>();
                try { walk.BuildRoadside(ExpeditionRoadsideProfile.Load(),roadsideGrid,GroundY,_mapCenterZ,_generatedRoot); }
                catch(System.Exception error)
                {
                    _report.Passed=false;
                    _report.Violations.Add(new ExpeditionRuleViolation("RoadsideClearance",error.Message));
                    Debug.LogError("[PCG] 沿途行走净空检查失败："+error.Message);
                    return;
                }
            }
            if (!_plan.FreeWalking) BuildFogOfWar();
            else
            {
                var fog=GetComponent<ExpeditionFogOfWar>();
                if(fog) { fog.enabled=false; Destroy(fog); }
            }
            if (!_worldArt) BuildLandingBuildings();
            GetComponent<ExplorationSystem>()?.NotifyExpeditionMapGenerated(_plan);
        }

        // ==================================================================
        //  沙盘美术（P0）：地形/雪/水/树/石走 Snowrail.Map.PCG 的层系统
        // ==================================================================
        private void BuildWorldArt(Snowrail.Map.PCG.PcgExplorationContext context)
        {
            var art = ExpeditionContextSlot.ActiveProfile?.worldArt;
            if (art == null) art = _worldArtAsset != null ? _worldArtAsset
                : Resources.Load<ExpeditionWorldArt>("Expedition/ExpeditionWorld");
            if (art == null)
            {
                Debug.LogError("[PCG] 沙盘美术配方缺失：Resources/Expedition/ExpeditionWorld");
                return;
            }
            if (context == null)
            {
                // 直接打开场景 Play（没经过下车流程）时没有上下文：
                // 用规划图的地形/森林权重兜底生成一版，避免一律黑屏。
                Debug.LogWarning("[PCG] 没有下车上下文，沙盘美术按规划图兜底生成（无真实水陆/群落地貌）。");
            }

            _worldRoot = ExpeditionWorldBuilder.Build(context, _plan, art, _generatedRoot,
                out _worldData, out _, out _);
            _worldRoot.transform.localPosition = new Vector3(0f, 0f, _mapCenterZ);

            // 地图外侧不能露天空：铺一层和沙盘桌面同色的底板，接住地形裙边。
            var table = GameObject.CreatePrimitive(PrimitiveType.Plane);
            table.name = "WorldTable";
            table.transform.SetParent(_worldRoot.transform, false);
            table.transform.localPosition = new Vector3(0f, -2.35f, 0f);
            table.transform.localScale = new Vector3(_mapWidth * 0.2f, 1f, _mapLength * 0.2f);
            KillCollider(table);
            var tmr = table.GetComponent<MeshRenderer>();
            tmr.sharedMaterial = SolidMaterial(art.boardStyle ? art.boardStyle.frame : new Color(0.80f, 0.81f, 0.79f, 1f), PropQueueBase);
            tmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tmr.receiveShadows = false;
        }

        /// <summary>图里的节点默认 y=0；沙盘化后要把 y 抬到地形，棋子/相机才不会陷进山坡。</summary>
        private void LiftGraphNodesToGround()
        {
            if (_worldData == null) return;
            var streets = ExpeditionContextSlot.Station?.Streets;
            streets?.Ground(GroundY, _mapCenterZ);
            var graph = GetComponent<ExplorationGraph>();
            if (graph == null || graph.Nodes == null) return;

            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                var def = graph.Nodes[i];
                if (def == null) continue;
                var p = def.Position;
                p.y = streets != null ? streets.Height(new Vector2(p.x, p.z - _mapCenterZ)) : GroundY(p.x, p.z - _mapCenterZ);
                def.Position = p;
            }
        }

        private void HidePaperPlate()
        {
            var plate = GameObject.Find("MapPlate_Parchment");
            if (plate == null) return;
            foreach (var mr in plate.GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
        }

        /// <summary>地图本地坐标（不含 _mapCenterZ）→ 脚下地形高度。</summary>
        private float GroundY(float x, float z)
        {
            if (_worldData == null) return 0f;
            return ExpeditionWorldBuilder.HeightAt(_worldData, x, z);
        }

        private static void KillCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        /// <summary>把节点锚点/标记/地标/名牌抬到地形上，虚线按地形逐点贴地。</summary>
        private void LiftOverlaysToGround()
        {
            if (_worldData == null) return;

            foreach (var t in _generatedRoot.GetComponentsInChildren<Transform>())
            {
                string n = t.name;
                bool isAnchor = n.StartsWith("BP_N_");
                bool isMarker = n.StartsWith("Marker_");
                bool isPoi = n.StartsWith("Poi_") || n.StartsWith("Poi3D_") || n.StartsWith("PoiLabel_");
                if (!isAnchor && !isMarker && !isPoi) continue;

                var local = t.localPosition;
                float gy = GroundY(local.x, local.z - _mapCenterZ);
                var streets = ExpeditionContextSlot.Station?.Streets;
                if (streets != null && (isAnchor || isMarker))
                    gy = streets.Height(new Vector2(local.x, local.z - _mapCenterZ));
                local.y = streets != null && isAnchor ? gy : gy + (isMarker ? ExpeditionLandmarks.MarkerY : 0.02f) + 0.004f;
                t.localPosition = local;
            }

            var links = _generatedRoot.Find("Links");
            if (links == null) return;
            foreach (var mf in links.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mesh = Instantiate(mf.sharedMesh);
                mesh.name = mf.sharedMesh.name + "_Draped";
                var vs = mesh.vertices;
                for (int i = 0; i < vs.Length; i++)
                    vs[i].y = GroundY(vs[i].x, vs[i].z - _mapCenterZ) + 0.02f;
                mesh.vertices = vs;
                mesh.RecalculateBounds();
                mf.sharedMesh = mesh;
            }
        }

        /// <summary>节点 = 沙盘式台地 + 实体路标（木桩 + 牌面）。</summary>
        private void BuildWorldNodeProps()
        {
            if (_worldData == null) return;

            var root = Child("WorldNodes");
            var padMat = SolidMaterial(new Color(0.90f, 0.91f, 0.88f, 1f), MarkerQueue);
            var woodMat = SolidMaterial(new Color(0.33f, 0.25f, 0.17f, 1f), MarkerQueue + 1);
            var boardMat = SolidMaterial(new Color(0.22f, 0.19f, 0.15f, 1f), MarkerQueue + 2);

            for (int i = 0; i < _specs.Count; i++)
            {
                var s = _specs[i];
                bool endpoint = s.IsStart || s.IsGoal;
                float r = endpoint ? ExpeditionLandmarks.MarkerRadiusEndpoint : ExpeditionLandmarks.MarkerRadiusNormal;
                float gy = GroundY(s.X, s.Z);
                float z = s.Z + _mapCenterZ;

                var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pad.name = "NodePad_" + s.Id;
                pad.transform.SetParent(root, false);
                pad.transform.localPosition = new Vector3(s.X, gy + 0.012f, z);
                pad.transform.localScale = new Vector3(r * 2f, 0.024f, r * 2f);
                KillCollider(pad);
                var padMr = pad.GetComponent<MeshRenderer>();
                padMr.sharedMaterial = padMat;
                padMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                padMr.receiveShadows = false;

                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "NodePost_" + s.Id;
                post.transform.SetParent(root, false);
                post.transform.localPosition = new Vector3(s.X + r * 0.62f, gy + 0.45f, z - r * 0.25f);
                post.transform.localScale = new Vector3(0.06f, 0.9f, 0.06f);
                KillCollider(post);
                post.GetComponent<MeshRenderer>().sharedMaterial = woodMat;

                var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                board.name = "NodeBoard_" + s.Id;
                board.transform.SetParent(root, false);
                board.transform.localPosition = new Vector3(s.X + r * 0.62f, gy + 0.82f, z - r * 0.25f);
                board.transform.localScale = new Vector3(0.42f, 0.2f, 0.03f);
                KillCollider(board);
                board.GetComponent<MeshRenderer>().sharedMaterial = boardMat;

                string eventName = _plan.NodeEventNames != null && i < _plan.NodeEventNames.Length
                    ? _plan.NodeEventNames[i] : string.Empty;
                if (!string.IsNullOrEmpty(eventName))
                {
                    Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (font != null)
                    {
                        var title = new GameObject("NodeEventName_" + s.Id);
                        title.transform.SetParent(board.transform, false);
                        title.transform.localPosition = new Vector3(0f, 0f, 0.58f);
                        title.transform.localRotation = Quaternion.identity;
                        var text = title.AddComponent<TextMesh>();
                        text.font = font;
                        text.text = eventName;
                        text.anchor = TextAnchor.MiddleCenter;
                        text.alignment = TextAlignment.Center;
                        text.fontSize = 32;
                        text.characterSize = 0.14f;
                        text.color = new Color(0.88f, 0.87f, 0.81f, 1f);
                        title.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                    }
                }
            }
        }

        /// <summary>起点 = 下车处：一小段沙盘式站台 + 双轨 + 枕木 + 缓冲挡。</summary>
        private void BuildStartStation()
        {
            if (_worldData == null || _plan == null) return;
            int si = _plan.IndexOfStart();
            if (si < 0 || si >= _specs.Count) return;

            var start = _specs[si];
            float gy = GroundY(start.X, start.Z);
            Vector3 basePos = new Vector3(start.X, gy, start.Z + _mapCenterZ);

            Vector3 dir = Vector3.forward;
            float best = float.MaxValue;
            for (int i = 0; i < _specs.Count; i++)
            {
                if (i == si) continue;
                var d = new Vector3(_specs[i].X - start.X, 0f, _specs[i].Z - start.Z);
                if (d.sqrMagnitude < best && d.sqrMagnitude > 0.001f) { best = d.sqrMagnitude; dir = d.normalized; }
            }
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

            var root = Child("StartStation");
            root.SetPositionAndRotation(basePos, rot);

            var deckMat = SolidMaterial(new Color(0.62f, 0.60f, 0.55f, 1f), MarkerQueue + 3);
            var railMat = SolidMaterial(new Color(0.36f, 0.38f, 0.41f, 1f), MarkerQueue + 4);
            var sleeperMat = SolidMaterial(new Color(0.42f, 0.33f, 0.24f, 1f), MarkerQueue + 5);

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "Deck";
            deck.transform.SetParent(root, false);
            deck.transform.localPosition = new Vector3(-0.9f, 0.12f, 1.4f);
            deck.transform.localScale = new Vector3(0.65f, 0.12f, 1.9f);
            KillCollider(deck);
            deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

            for (int side = -1; side <= 1; side += 2)
            {
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = "Rail" + side;
                rail.transform.SetParent(root, false);
                rail.transform.localPosition = new Vector3(side * 0.32f, 0.08f, 1.35f);
                rail.transform.localScale = new Vector3(0.07f, 0.07f, 2.6f);
                KillCollider(rail);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
            }

            for (int k = 0; k < 7; k++)
            {
                var sleeper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sleeper.name = "Sleeper" + k;
                sleeper.transform.SetParent(root, false);
                sleeper.transform.localPosition = new Vector3(0f, 0.03f, 0.30f + k * 0.35f);
                sleeper.transform.localScale = new Vector3(0.85f, 0.06f, 0.16f);
                KillCollider(sleeper);
                sleeper.GetComponent<MeshRenderer>().sharedMaterial = sleeperMat;
            }

            var buffer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            buffer.name = "BufferStop";
            buffer.transform.SetParent(root, false);
            buffer.transform.localPosition = new Vector3(0f, 0.32f, 0.12f);
            buffer.transform.localScale = new Vector3(0.9f, 0.45f, 0.2f);
            KillCollider(buffer);
            buffer.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
        }

        /// <summary>
        /// 下车点建筑：复用沙盘里现成的建筑模块 prefab，摆在起点节点附近。
        /// 荒野下车（快照里没有任何地点）不硬造房子；素材清单放 Resources/Expedition/LandingArt。
        /// </summary>
        private void BuildLandingBuildings()
        {
            if (_plan == null) return;
            var context = ExpeditionContextSlot.Current;
            if (context == null || context.Area == null) return;

            var art = _landingArt != null ? _landingArt
                : Resources.Load<ExpeditionLandingArt>("Expedition/LandingArt");
            if (art == null || art.buildings == null || art.buildings.Length == 0)
            {
                if (_verboseLog) Debug.Log("[PCG] 下车点建筑：没有素材清单，跳过。", this);
                return;
            }

            // 附近没有聚落/工业地点 = 荒野：不摆建筑。
            int scaleRank = 0;
            var places = context.Area.Places;
            if (places == null || places.Count == 0) return;
            for (int i = 0; i < places.Count; i++)
            {
                var place = places[i];
                if (place == null) continue;
                switch (place.Scale)
                {
                    case "City": scaleRank = Mathf.Max(scaleRank, 4); break;
                    case "Town": scaleRank = Mathf.Max(scaleRank, 3); break;
                    case "Village": scaleRank = Mathf.Max(scaleRank, 2); break;
                    case "Hamlet": scaleRank = Mathf.Max(scaleRank, 1); break;
                    default: scaleRank = Mathf.Max(scaleRank, 1); break;
                }
            }
            if (scaleRank <= 0) return;

            int si = _plan.IndexOfStart();
            if (si < 0) return;
            float sx = _specs[si].X, sz = _specs[si].Z;

            int count = Mathf.Clamp(scaleRank, 1, Mathf.Max(1, art.maxBuildings));
            var root = new GameObject("Landing_Buildings");
            root.transform.SetParent(transform, false);
            var rng = new System.Random(_plan.Seed);
            for (int i = 0; i < count; i++)
            {
                var prefab = art.buildings[rng.Next(art.buildings.Length)];
                if (prefab == null) continue;
                float angle = (float)((i + 0.5f) / count * Mathf.PI * 2f + rng.NextDouble() * 0.5);
                float radius = Mathf.Lerp(art.minRadius, art.maxRadius, (float)rng.NextDouble());
                var go = Instantiate(prefab, root.transform);
                go.name = "Landing_" + prefab.name;
                go.transform.localPosition = new Vector3(
                    sx + Mathf.Cos(angle) * radius, 0.02f, sz + _mapCenterZ + Mathf.Sin(angle) * radius);
                // 同样保留 prefab 自带的轴向转换，只叠加 yaw。
                var prefabRotation = go.transform.localRotation;
                go.transform.localRotation = Quaternion.Euler(0f, art.randomYaw ? (float)rng.NextDouble() * 360f : 180f, 0f) * prefabRotation;
                go.transform.localScale = Vector3.one * art.scale;
            }
            if (_verboseLog)
                Debug.Log("[PCG] 下车点建筑：" + count + " 栋（附近聚落规模档 " + scaleRank + "）。", this);
        }

        /// <summary>战争迷雾：沙盘化地图使用深度遮罩；覆盖度仍由节点和已走路线规则控制。</summary>
        private void BuildFogOfWar()
        {
            var graph = GetComponent<ExplorationGraph>();
            var system = GetComponent<ExplorationSystem>();
            if (graph == null)
            {
                Debug.LogWarning("[PCG] 迷雾跳过：找不到 ExplorationGraph。", this);
                return;
            }

            var fog = GetComponent<ExpeditionFogOfWar>();
            if (fog == null) fog = gameObject.AddComponent<ExpeditionFogOfWar>();
            fog.Initialize(_plan.MapWidth, _plan.MapLength, _mapCenterZ, graph, system,
                _worldData, _worldRoot != null ? _worldRoot.transform : null);
            if (_verboseLog)
                Debug.Log("[PCG] 迷雾：初始视野=起点+相邻1格；已访问节点/走过的边常亮。", this);
        }

        /// <summary>
        /// 地图框架从纸面板子读：尺寸和中心都以场景里的 MapPlate_Parchment 为准（R01）。
        /// 这样即使板子被挪动，生成器也不会和美术各说各话（旧版就错位过 1.6 个单位）。
        /// </summary>
        private void SyncMapFrameFromPlate()
        {
            var plate = FindPlateRenderer();
            if (plate == null) return;
            var t = plate.transform;
            Vector3 s = t.lossyScale;
            if (s.x > 0.1f) _mapWidth = s.x;
            float length = Mathf.Max(s.y, s.z);
            if (length > 0.1f) _mapLength = length;
            _mapCenterZ = t.position.z;
        }

        /// <summary>
        /// 纸面材质一旦没有 _BaseMap，URP 会拿默认白贴图渲染 —— 整张地图就是白的。
        /// 旧版生成器曾把运行时烘焙贴图写进共享材质，退出 Play 后贴图被 Destroy，材质引用变空。
        /// 新版生成器不再碰共享材质；这里只做体检。
        /// </summary>
        private void CheckPlateMaterial()
        {
            var plate = FindPlateRenderer();
            if (plate == null) return;
            var mat = plate.sharedMaterial;
            bool hasBase = mat != null && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null;
            if (!hasBase && _verboseLog)
            {
                Debug.LogError("[PCG] 纸面材质的 _BaseMap 为空 → 地图会整片变白（URP 用默认白贴图）。"
                    + "请跑 Tools/Snowrail/探险/修复纸面材质。");
            }
        }

        private Renderer FindPlateRenderer()
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                string n = renderers[i].gameObject.name;
                if (n.IndexOf("Plate", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Parchment", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return renderers[i];
            }
            return null;
        }

        /// <summary>
        /// R09：上下文（区域/天数/格子）给底种子；2026-10-26 用户改口径——
        /// **每次进场景都要一张新图**，所以 Play 模式再混入「进场时间盐」。
        /// 非 Play（batchmode 离线渲染/校验）不加盐，输出仍可复现。
        /// </summary>
        private int ResolveSeed()
        {
            int seed = _seed;
            if (_useContextSeed)
            {
                var manager = GameManager.Instance;
                var world = manager != null && manager.State != null ? manager.State.World : null;
                if (world != null)
                {
                    unchecked
                    {
                        int h = _rules.Generation.SeedSalt;
                        h = h * 397 ^ _seed;
                        h = h * 397 ^ (int)world.CurrentRegion;
                        h = h * 397 ^ world.DayCount;
                        h = h * 397 ^ world.CurrentHex.Q;
                        h = h * 397 ^ world.CurrentHex.R;
                        seed = h == 0 ? _seed : h;
                    }
                }
            }

            if (Application.isPlaying)
            {
                unchecked { seed = seed * 397 ^ (int)(System.DateTime.UtcNow.Ticks & 0x7FFFFFFF); }
            }
            return seed == 0 ? _seed : seed;
        }

        // ==================================================================
        //  ① 图数据
        // ==================================================================
        private void SyncGraph()
        {
            var graph = GetComponent<ExplorationGraph>();
            if (graph == null) graph = gameObject.AddComponent<ExplorationGraph>();

            var defs = new List<ExplorationNodeDefinition>(_specs.Count);
            for (int i = 0; i < _specs.Count; i++)
            {
                var s = _specs[i];
                var neighbours = new string[s.Links.Length];
                for (int k = 0; k < s.Links.Length; k++) neighbours[k] = _specs[s.Links[k]].Id;

                defs.Add(new ExplorationNodeDefinition(
                    s.Id,
                    NodeDisplayName(i, s),
                    new Vector3(s.X, 0f, s.Z + _mapCenterZ),
                    s.IsStart,
                    s.IsGoal,
                    neighbours));
            }
            graph.SetNodes(defs);
            if (ExpeditionContextSlot.Station != null)
                graph.ConfigureStation(ExpeditionContextSlot.Station.Profile.boardingNodeId,
                    ExpeditionContextSlot.Station.Profile.eventAtSpawn);
        }

        private string NodeDisplayName(int index, ExpeditionNodeSpec spec)
        {
            if (_plan != null && _plan.NodeEventNames != null && index < _plan.NodeEventNames.Length &&
                !string.IsNullOrEmpty(_plan.NodeEventNames[index]))
                return _plan.NodeEventNames[index];
            return spec.IsStart ? "起点事件" : (spec.IsGoal ? "终点事件" : "节点事件");
        }

        // ==================================================================
        //  ② 锚点（installer 靠 BP_N_<id>_Top 找位置）
        // ==================================================================
        private void BuildAnchors()
        {
            DestroyGeneratedRoot();
            _generatedRoot = new GameObject("[PCG Generated]").transform;
            _generatedRoot.SetParent(transform, false);

            var nodeRoot = new GameObject("Nodes").transform;
            nodeRoot.SetParent(_generatedRoot, false);

            for (int i = 0; i < _specs.Count; i++)
            {
                var s = _specs[i];
                var go = new GameObject("BP_N_" + s.Id + "_Top");
                go.transform.SetParent(nodeRoot, false);
                go.transform.localPosition = new Vector3(s.X, 0.02f, s.Z + _mapCenterZ);
            }
        }

        // ==================================================================
        //  ③ 墨线虚线（R07）
        // ==================================================================
        private void BuildLinks()
        {
            if (_plan.FreeWalking) return;
            var station = ExpeditionContextSlot.Station;
            if (station?.Streets != null)
            {
                Child("HexStreets").gameObject.AddComponent<ExpeditionStreetView>().Build(station, GroundY, _mapCenterZ);
                return;
            }
            var root = Child("Links");
            var link = _rules.Link;
            int dashSegments = 0;

            var verts = new List<Vector3>(256);
            var uvs = new List<Vector2>(256);
            var tris = new List<int>(384);
            var seen = new HashSet<long>();

            for (int a = 0; a < _specs.Count; a++)
            {
                var links = _specs[a].Links;
                if (links == null) continue;
                for (int k = 0; k < links.Length; k++)
                {
                    int b = links[k];
                    if (b <= a || b < 0 || b >= _specs.Count) continue;
                    long key = ((long)a << 32) | (uint)b;
                    if (!seen.Add(key)) continue;

                    if (_plan != null && _plan.LinkRoutes != null &&
                        _plan.LinkRoutes.TryGetValue(key, out var route) && route != null && route.Length >= 4)
                    {
                        dashSegments += DashAlongRoute(verts, uvs, tris, route,
                            link.DashLength, link.GapLength, link.EndTrim, link.HalfWidth);
                        continue;
                    }

                    float ax = _specs[a].X, az = _specs[a].Z + _mapCenterZ;
                    float bx = _specs[b].X, bz = _specs[b].Z + _mapCenterZ;
                    float dx = bx - ax, dz = bz - az;
                    float len = Mathf.Sqrt(dx * dx + dz * dz);
                    if (len < 0.001f) continue;

                    float ux = dx / len, uz = dz / len;
                    float trim = Mathf.Min(link.EndTrim, len * 0.4f);
                    float start = trim, end = len - trim;
                    float step = link.DashLength + link.GapLength;

                    for (float t = start; t < end; t += step)
                    {
                        float t1 = Mathf.Min(t + link.DashLength, end);
                        if (t1 - t < 0.01f) break;
                        AddDash(verts, uvs, tris,
                                ax + ux * t, az + uz * t,
                                ax + ux * t1, az + uz * t1,
                                link.HalfWidth);
                        dashSegments++;
                    }
                }
            }

            if (dashSegments == 0) return;

            var mesh = new Mesh { name = "PCG_Links" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject("LinkMesh");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = SolidMaterial(new Color(0.16f, 0.14f, 0.12f, 0.85f), LinkQueue);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>沿绕行折线铺虚线（纸面坐标 x,z 交替）；返回画了几段。</summary>
        private int DashAlongRoute(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
                                   float[] route, float dash, float gap, float endTrim, float halfWidth)
        {
            int count = route.Length / 2;
            if (count < 2) return 0;
            var pts = new List<Vector2>(count);
            var cum = new List<float>(count);
            float total = 0f;
            for (int i = 0; i < count; i++)
            {
                var p = new Vector2(route[i * 2], route[i * 2 + 1] + _mapCenterZ);
                if (i > 0) total += Vector2.Distance(pts[pts.Count - 1], p);
                pts.Add(p);
                cum.Add(total);
            }
            if (total < 0.02f) return 0;

            float trim = Mathf.Min(endTrim, total * 0.2f);
            float start = trim, end = total - trim;
            float step = dash + gap;
            int segments = 0;
            for (float t = start; t < end; t += step)
            {
                float t1 = Mathf.Min(t + dash, end);
                if (t1 - t < 0.01f) break;
                Vector2 a = PointAt(pts, cum, t);
                Vector2 b = PointAt(pts, cum, t1);
                if ((b - a).sqrMagnitude < 0.0001f) continue;
                AddDash(verts, uvs, tris, a.x, a.y, b.x, b.y, halfWidth);
                segments++;
            }
            return segments;
        }

        static Vector2 PointAt(List<Vector2> pts, List<float> cum, float dist)
        {
            for (int i = 1; i < pts.Count; i++)
            {
                if (dist > cum[i]) continue;
                float span = cum[i] - cum[i - 1];
                float t = span > 0.0001f ? (dist - cum[i - 1]) / span : 0f;
                return Vector2.Lerp(pts[i - 1], pts[i], Mathf.Clamp01(t));
            }
            return pts[pts.Count - 1];
        }

        private static void AddDash(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
                                    float ax, float az, float bx, float bz, float halfWidth)
        {
            float dx = bx - ax, dz = bz - az;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            if (len < 0.0001f) return;
            float px = -dz / len * halfWidth, pz = dx / len * halfWidth;
            const float y = 0.018f;

            int i0 = verts.Count;
            verts.Add(new Vector3(ax - px, y, az - pz));
            verts.Add(new Vector3(ax + px, y, az + pz));
            verts.Add(new Vector3(bx + px, y, bz + pz));
            verts.Add(new Vector3(bx - px, y, bz - pz));
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
            uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }

        // ==================================================================
        //  ④ 节点标记（纸底 + 墨环，自带对比度，R08）
        // ==================================================================
        private void BuildNodeMarkers()
        {
            var root = Child("NodeMarkers");
            var markerTex = MakeMarkerTexture(128, false);
            var endTex = MakeMarkerTexture(128, true);
            var matNormal = SpriteMaterial(markerTex, MarkerQueue);
            var matEnd = SpriteMaterial(endTex, MarkerQueue);
            var quad = CenteredQuad();

            for (int i = 0; i < _specs.Count; i++)
            {
                var s = _specs[i];
                bool endpoint = s.IsStart || s.IsGoal;
                var go = new GameObject("Marker_" + s.Id);
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(s.X, ExpeditionLandmarks.MarkerY, s.Z + _mapCenterZ);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                // 尺寸和禁放区（ExpeditionLandmarks）用同一组常量，令牌/建筑/名牌不会错位
                float radius = endpoint ? ExpeditionLandmarks.MarkerRadiusEndpoint : ExpeditionLandmarks.MarkerRadiusNormal;
                go.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);

                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = endpoint ? matEnd : matNormal;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            BuildNodePoi(root);
        }

        /// <summary>
        /// POI 地标：节点上方立一座建筑插画 + 下方一块名牌（概念图的信息主体）。
        /// 全部是平贴 decal，和树同一套 Pivot（底边在节点上，向北展开）。
        /// </summary>
        private void BuildNodePoi(Transform root)
        {
            if (!_showPoi) return;
            if (ExpeditionContextSlot.Station != null)
            {
                for (int i = 0; i < _specs.Count; i++) BuildPoiTextLabel(root, _specs[i], _plan.NodeEventNames[i]);
                return;
            }

            // 3D 地标优先；素材缺失时回退到旧的 2D 插画路径，不阻塞出图。
            var poiArt = _poiArt != null ? _poiArt
                : Resources.Load<ExpeditionPoiArt>("Expedition/EventLandmarks");
            bool use3D = _use3DPoi && poiArt != null && poiArt.prefabs != null
                && poiArt.prefabs.Length >= ExpeditionPoiKinds.LegacyCount;
            bool use2D = _poiSprites != null && _poiSprites.Length >= ExpeditionPoiKinds.LegacyCount;
            if (!use3D && !use2D) return;

            var quad = use2D ? PropQuad() : null;
            var labelQuad = CenteredQuad();
            int spawned3D = 0, spawned2D = 0;

            for (int i = 0; i < _specs.Count; i++)
            {
                var s = _specs[i];
                // ★ 2026-10-26：POI 主题由规则层按 biome 分好（雪原=营地/补给站，林地=教堂/废墟），
                //   生成器只负责摆，不再自己按序号轮换。
                if (_plan.FreeWalking && s.IsStart)
                { BuildPoiTextLabel(root,s,"列车停靠处"); continue; }
                int kind = _plan != null && _plan.NodePoi != null && i < _plan.NodePoi.Length
                    ? _plan.NodePoi[i] : ExpeditionPoiKinds.Camp;
                bool endpoint = s.IsStart || s.IsGoal;

                // 3D 地标：模型只负责表现，事件类型仍来自 plan.NodePoi。
                GameObject prefab = use3D && kind >= 0 && kind < poiArt.prefabs.Length
                    ? poiArt.prefabs[kind] : null;
                if (prefab != null)
                {
                    SpawnPoi3D(root, s, prefab, endpoint, poiArt, kind);
                    BuildPoiLabel(root, s, kind, labelQuad);
                    spawned3D++;
                    continue;
                }

                if (!use2D) continue;
                if (kind < 0 || kind >= _poiSprites.Length) continue;
                var tex = _poiSprites[kind];
                if (tex == null) continue;

                float h = endpoint ? ExpeditionLandmarks.PoiHeightEndpoint : ExpeditionLandmarks.PoiHeightNormal;
                var art = ExpeditionArtMetrics.Poi(kind);
                float w = h * art.CanvasAspect;

                // 墨迹接地：camp/depot 的画布底下留了 19% 空白，按画布底对齐会浮起来
                float px = s.X + art.CenterShift(h);
                float pz = s.Z + ExpeditionLandmarks.PoiBaseOffsetZ + art.GroundShift(h);

                var go = new GameObject("Poi_" + s.Id);
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(px, ExpeditionLandmarks.PoiY, pz + _mapCenterZ);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                go.transform.localScale = new Vector3(w, h, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>();
                // ★ POI 是地图里的实体，不是 UI：和树同一条 z 排序队列，
                //   这样「树在房子前面」就真的画在前面（以前固定压在树上面，树会从屋顶里长出来）。
                mr.sharedMaterial = SpriteMaterial(tex, PropQueueBase + Bucket(pz) + 1);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                BuildPoiLabel(root, s, kind, labelQuad);
                spawned2D++;
            }

            if (_verboseLog) Debug.Log("[PCG] POI 地标：3D " + spawned3D + " 个 / 2D " + spawned2D + " 个。");
        }

        /// <summary>地名牌：永远平贴在最上层，3D/2D 共用。</summary>
        private void BuildPoiLabel(Transform root, ExpeditionNodeSpec s, int kind, Mesh labelQuad)
        {
            int nodeIndex = _specs.FindIndex(node => node.Id == s.Id);
            if (_plan != null && _plan.NodeEventNames != null && nodeIndex >= 0 &&
                nodeIndex < _plan.NodeEventNames.Length && !string.IsNullOrEmpty(_plan.NodeEventNames[nodeIndex]))
            {
                BuildPoiTextLabel(root, s, _plan.NodeEventNames[nodeIndex]);
                return;
            }
            if (_poiLabels == null || kind < 0 || kind >= _poiLabels.Length || _poiLabels[kind] == null)
            {
                if (kind == ExpeditionPoiKinds.HotSpringCamp) BuildPoiTextLabel(root, s, "SPRING CAMP");
                return;
            }
            var lab = _poiLabels[kind];
            var lgo = new GameObject("PoiLabel_" + s.Id);
            lgo.transform.SetParent(root, false);
            lgo.transform.localPosition = new Vector3(s.X, ExpeditionLandmarks.LabelY,
                                                      s.Z + ExpeditionLandmarks.LabelOffsetZ + _mapCenterZ);
            lgo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lgo.transform.localScale = new Vector3(
                ExpeditionLandmarks.LabelWidth, ExpeditionLandmarks.LabelHeight, 1f);
            lgo.AddComponent<MeshFilter>().sharedMesh = labelQuad;
            var lmr = lgo.AddComponent<MeshRenderer>();
            // 名牌是「图上标注」，永远在最上层（被树挡住就没法读）
            lmr.sharedMaterial = SpriteMaterial(lab, MarkerQueue + 20);
            lmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lmr.receiveShadows = false;
        }

        private void BuildPoiTextLabel(Transform root, ExpeditionNodeSpec s, string text)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) return;
            var label = new GameObject("PoiLabel_" + s.Id);
            label.transform.SetParent(root, false);
            label.transform.localPosition = new Vector3(s.X, ExpeditionLandmarks.LabelY,
                s.Z + ExpeditionLandmarks.LabelOffsetZ + _mapCenterZ);
            label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var mesh = label.AddComponent<TextMesh>();
            mesh.font = font;
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontSize = 48;
            mesh.characterSize = 0.035f;
            mesh.color = new Color(0.19f, 0.23f, 0.24f, 1f);
            var renderer = label.GetComponent<MeshRenderer>();
            Texture2D fontTexture = font.material.mainTexture as Texture2D;
            if (fontTexture != null)
                renderer.sharedMaterial = SpriteMaterial(fontTexture, MarkerQueue + 20);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (ExpeditionContextSlot.Station != null)
            {
                // Fixed stations use map annotations, not text painted beneath a roof.
                // ExpeditionFogOfWar gates the entire label by the existing known-node set.
                mesh.characterSize = 0.045f;
                renderer.sharedMaterial = StationLabelMaterial(fontTexture, Color.white, 4011);
                var plate = new GameObject("Nameplate");
                plate.transform.SetParent(label.transform, false);
                plate.transform.localScale = new Vector3(1.5f, .36f, 1f);
                plate.AddComponent<MeshFilter>().sharedMesh = CenteredQuad();
                var plateRenderer = plate.AddComponent<MeshRenderer>();
                plateRenderer.sharedMaterial = StationLabelMaterial(Texture2D.whiteTexture,
                    new Color(.94f, .92f, .83f, .95f), 4010);
                plateRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                plateRenderer.receiveShadows = false;
                renderer.enabled = plateRenderer.enabled = false;
            }
        }

        private Material StationLabelMaterial(Texture texture, Color color, int queue)
        {
            var shader = Resources.Load<Shader>("Expedition/StationLabel");
            if (!shader) throw new System.InvalidOperationException("缺少探险地点标注着色器。");
            var material = new Material(shader) { name = "StationAnnotation", renderQueue = queue };
            material.SetTexture("_MainTex", texture);
            material.SetColor("_Color", color);
            _runtimeMaterials.Add(material);
            return material;
        }

        /// <summary>
        /// 摆一座 3D 地标：x = 节点 x，z = POI 基线 + 模型深度/2；根节点落在地表高度 0。
        /// 端点统一按 1.85/1.40 放大，不按事件类型另写比例。
        /// </summary>
        private void SpawnPoi3D(Transform root, ExpeditionNodeSpec s, GameObject prefab, bool endpoint,
                                ExpeditionPoiArt art, int kind)
        {
            var go = Instantiate(prefab, root);
            go.name = "Poi3D_" + s.Id;
            // ★ prefab 自带 FBX 的轴向转换（Z-up → Y-up），**不能重置成 identity**，
            //   否则模型会躺平在纸面上。这里只叠加绕世界的 yaw。
            var prefabRotation = go.transform.localRotation;
            float yaw = art.yaw180 ? 180f : 0f;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefabRotation;
            float depth = MeasurePrefabDepth(go);
            float pz = s.Z + ExpeditionLandmarks.PoiBaseOffsetZ;
            go.transform.localPosition = new Vector3(s.X, 0f, pz + depth * 0.5f + _mapCenterZ);
            float scale = endpoint
                ? ExpeditionLandmarks.PoiHeightEndpoint / ExpeditionLandmarks.PoiHeightNormal
                : 1f;
            scale *= art.ScaleFor(kind);
            go.transform.localScale = new Vector3(scale, scale, scale);
        }

        /// <summary>用实例的渲染包围盒量深度（调用方先量后缩放，保证比例正确）。</summary>
        private static float MeasurePrefabDepth(GameObject instance)
        {
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds bounds = new Bounds();
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return has ? bounds.size.z : 0.8f;
        }

        /// <summary>道具/POI 的 z 分桶（南边后画，保证“近的盖住远的”）。</summary>
        private int Bucket(float z)
        {
            return Mathf.Clamp((int)((_mapLength * 0.5f - z) / Mathf.Max(0.001f, _mapLength) * 320f), 0, 319);
        }

        /// <summary>纸色圆底 + 墨色外环；endpoint=true 时加一个实心墨点。</summary>
        private static Texture2D MakeMarkerTexture(int size, bool endpoint)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = endpoint ? "PCG_MarkerEnd" : "PCG_Marker",
            };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            var paper = new Color32(243, 238, 224, 235);
            var ink = new Color32(43, 38, 34, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    Color32 col = new Color32(0, 0, 0, 0);

                    // 纸底：0..0.86
                    float paperA = Mathf.Clamp01((0.88f - d) / 0.035f);
                    if (paperA > 0f) col = new Color32(paper.r, paper.g, paper.b, (byte)(paperA * paper.a));

                    // 墨环：0.74..0.86
                    float ring = Mathf.Clamp01((0.87f - d) / 0.02f) * Mathf.Clamp01((d - 0.72f) / 0.02f);
                    if (ring > 0f)
                        col = new Color32(ink.r, ink.g, ink.b, (byte)Mathf.Max(col.a, ring * ink.a));

                    // 端点实心点
                    if (endpoint)
                    {
                        float dot = Mathf.Clamp01((0.26f - d) / 0.03f);
                        if (dot > 0f) col = new Color32(ink.r, ink.g, ink.b, (byte)(dot * ink.a));
                    }

                    px[y * size + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        // ==================================================================
        //  ⑤ 地形叠加层（R03/R04）
        // ==================================================================
        private void BuildContextTerrain()
        {
            var art=_surfaceArt!=null?_surfaceArt:Resources.Load<ExpeditionSurfaceArt>("Expedition/SurfaceArt");
            if(art==null)throw new System.InvalidOperationException("缺少沙盘多地形素材表 SurfaceArt");
            PreparePaperPixels();
            var texture=ExpeditionSurfaceBaker.Bake(_plan,art,_rules.Bake.BakeWidth,_rules.Bake.BakeHeight,SamplePaper);
            if(_bakedTerrain!=null){if(Application.isPlaying)Destroy(_bakedTerrain);else DestroyImmediate(_bakedTerrain);}
            _bakedTerrain=texture;
            var mr=EnsureTerrainLayer();var material=SpriteMaterial(texture,TerrainQueue);
            if(material.HasProperty("_ZTest"))material.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);
            mr.sharedMaterial=material;
            if(_verboseLog)Debug.Log("[PCG] 沙盘事实地表已烘焙：13 类素材，未知区域留白，山水不重掷。");
        }

        private void BuildTerrain()
        {
            if (_plan.ContextDriven)
            {
                BuildContextTerrain();return;
            }
            var swBake = System.Diagnostics.Stopwatch.StartNew();
            if (_snowTexture == null || _forestTexture == null)
            {
                Debug.LogWarning("[PCG] 缺少 Ground_Snow / Ground_Forest，跳过地形烘焙。");
                return;
            }
            if (!_snowTexture.isReadable || !_forestTexture.isReadable)
            {
                Debug.LogError("[PCG] 地形贴图没有开 Read/Write，无法烘焙。请用 Tools/Snowrail/探险/修复地形资产导入设置。");
                return;
            }

            var bake = _rules.Bake;
            int gw0 = _plan.GridW, gh0 = _plan.GridH;
            if (_plan.Grid == null || _plan.Grid.Length < gw0 * gh0)
            {
                Debug.LogWarning("[PCG] 地形网格为空，跳过地形烘焙。");
                return;
            }

            int bw = Mathf.Max(64, bake.BakeWidth);
            int bh = Mathf.Max(64, bake.BakeHeight);
            int gw = _plan.GridW, gh = _plan.GridH;

            // ① biome 掩膜（先放大到烘焙分辨率，再做模糊）
            var mask = new float[bw * bh];
            for (int y = 0; y < bh; y++)
            {
                int gy = Mathf.Clamp((int)((y + 0.5f) / bh * gh), 0, gh - 1);
                for (int x = 0; x < bw; x++)
                {
                    int gx = Mathf.Clamp((int)((x + 0.5f) / bw * gw), 0, gw - 1);
                    mask[y * bw + x] = _plan.Grid[gy * gw + gx] == (byte)ExpeditionBiome.Forest ? 1f : 0f;
                }
            }

            // 单次盒式模糊（半径按“过渡带宽度”换算）≈ 高斯过渡；比多次模糊更窄更利落
            int blurRadius = Mathf.Max(1, Mathf.RoundToInt(bake.TransitionWidth * bw / _mapWidth * 0.5f));
            BlurMask(mask, bw, bh, blurRadius);

            // 山 / 湖掩膜 + 高度场（等高线的来源）
            var mountainMask = new float[bw * bh];
            var waterMask = new float[bw * bh];
            var heights = new float[bw * bh];
            var shade = new float[bw * bh];
            bool hasFeatures = _plan.Feature != null && _plan.Feature.Length >= gw * gh;
            if (hasFeatures)
            {
                float stepX = (float)gw / bw;
                float stepY = (float)gh / bh;
                var lightDir = new Vector3(-0.55f, 0.75f, 0.35f).normalized;

                for (int y = 0; y < bh; y++)
                {
                    float gy = (y + 0.5f) / bh * gh;
                    for (int x = 0; x < bw; x++)
                    {
                        float gx = (x + 0.5f) / bw * gw;
                        int cx = Mathf.Clamp((int)gx, 0, gw - 1);
                        int cy = Mathf.Clamp((int)gy, 0, gh - 1);
                        int idx = y * bw + x;
                        byte f = _plan.Feature[cy * gw + cx];
                        mountainMask[idx] = f == 1 ? 1f : 0f;
                        waterMask[idx] = f == 2 ? 1f : 0f;
                        float hC = SampleHeightBilinear(_plan, gx - 0.5f, gy - 0.5f);
                        heights[idx] = hC;

                        // 山体阴影（hillshade）：光从左上/西北来，东南侧压暗
                        float hL = SampleHeightBilinear(_plan, gx - 0.5f - stepX, gy - 0.5f);
                        float hR = SampleHeightBilinear(_plan, gx - 0.5f + stepX, gy - 0.5f);
                        float hD = SampleHeightBilinear(_plan, gx - 0.5f, gy - 0.5f - stepY);
                        float hU = SampleHeightBilinear(_plan, gx - 0.5f, gy - 0.5f + stepY);
                        float dx = (hR - hL) / Mathf.Max(0.001f, stepX * 2f);
                        float dz = (hU - hD) / Mathf.Max(0.001f, stepY * 2f);
                        var n = new Vector3(-dx * 7f, 1f, -dz * 7f).normalized;
                        shade[idx] = Mathf.Clamp01(0.5f + 0.5f * Vector3.Dot(n, lightDir));
                    }
                }
                int featureBlur = Mathf.Max(1, Mathf.RoundToInt(0.10f * bw / _mapWidth));
                BlurMask(mountainMask, bw, bh, featureBlur);
                BlurMask(waterMask, bw, bh, featureBlur);
            }

            var snowPx = _snowTexture.GetPixels32();
            var forestPx = _forestTexture.GetPixels32();
            int snowW = _snowTexture.width, snowH = _snowTexture.height;
            int forestW = _forestTexture.width, forestH = _forestTexture.height;

            var tint = new Color(bake.ForestTint.R, bake.ForestTint.G, bake.ForestTint.B, 1f);
            var inkCol = new Color(0.16f, 0.14f, 0.12f);
            var pxOut = new Color32[bw * bh];

            float insetU = bake.Inset / _mapWidth;
            float insetV = bake.Inset / _mapLength;

            PreparePaperPixels();   // 主线程预取纸像素，并行循环里只读数组
            System.Threading.Tasks.Parallel.For(0, bh, y =>
            {
                float v = (y + 0.5f) / bh;
                for (int x = 0; x < bw; x++)
                {
                    float u = (x + 0.5f) / bw;
                    int idx = y * bw + x;

                    float m = mask[idx];
                    float forestMix = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((m - 0.38f) / 0.24f));

                    var cs = SampleTiled(snowPx, snowW, snowH, u, v, bake.Tiling);
                    // 雪地纹理反差抬一点，雪痕/排线更明显
                    cs = new Color(
                        Mathf.Clamp01(0.5f + (cs.r - 0.5f) * 1.20f),
                        Mathf.Clamp01(0.5f + (cs.g - 0.5f) * 1.20f),
                        Mathf.Clamp01(0.5f + (cs.b - 0.5f) * 1.20f));
                    var cf = SampleTiled(forestPx, forestW, forestH, u, v, bake.Tiling);
                    cf = Color.Lerp(cf, tint, bake.ForestTintMix);

                    var col = Color.Lerp(cs, cf, forestMix);

                    float mm = hasFeatures ? Mathf.SmoothStep(0.35f, 0.75f, mountainMask[idx]) : 0f;
                    float wm = hasFeatures ? Mathf.SmoothStep(0.35f, 0.75f, waterMask[idx]) : 0f;

                    // 2026-10-26 用户要求：山/湖「图片」周围不要出现水渍——
                    //   以前这里把整块特征掩膜（比贴图大一圈）压成冷灰蓝/冰蓝，
                    //   在贴图外形成一圈椭圆色斑。现在不再做特征色叠加，
                    //   山/湖只靠贴图本身 + 湖岸线/等高线（默认关）表现。

                    // 受光/背光：让雪堆、山脚、雪原有起伏（不画等高线也能看出立体）
                    float relief = Mathf.Lerp(0.82f, 1.16f, shade[idx]);
                    float reliefStrength = Mathf.Lerp(1.0f, 0.5f, m);   // 雪地强、林地弱
                    relief = 1f + (relief - 1f) * reliefStrength;
                    col = new Color(col.r * relief, col.g * relief, col.b * relief);

                    // 林地边界淡墨线：以掩膜 0.5 为中心的窄带
                    float band = Mathf.Clamp01(1f - Mathf.Abs(m - 0.5f) / Mathf.Max(0.01f, bake.EdgeInkBand));
                    col = Color.Lerp(col, inkCol, band * bake.EdgeInkAlpha * (1f - mm) * (1f - wm));

                    // 等高线：默认关闭（用户 2026-10-24 要求不画）；把规则里的 Alpha 调回 >0 即可恢复
                    if (bake.ContourAlpha > 0.001f || bake.ContourMountainAlpha > 0.001f)
                    {
                        float hgt = heights[idx];
                        float interval = Mathf.Max(0.01f, bake.ContourInterval);
                        float level = hgt / interval;
                        float nearestLevel = Mathf.Round(level);
                        float frac = Mathf.Abs(level - nearestLevel);
                        float line = Mathf.Clamp01(1f - frac / 0.12f);
                        if (bake.IndexContourEvery > 0 && Mathf.RoundToInt(level) % bake.IndexContourEvery == 0)
                            line *= 1.7f;
                        line *= (1f - wm);
                        float contourInk = Mathf.Clamp01(line)
                            * Mathf.Lerp(bake.ContourAlpha, bake.ContourMountainAlpha, mm);
                        col = Color.Lerp(col, inkCol, contourInk);
                    }

                    // 2026-10-26 用户截图指出：湖泊贴图外有一圈「线」——那是按 waterMask
                    //   边界（特征椭圆，比贴图大一圈）画的湖岸线，不是贴图自身。
                    //   已去掉：湖泊只保留贴图 + 贴图自己的墨线轮廓。

                    // 纸边内缩 + 软边（按世界单位算，横向/纵向的 fade 宽度才一致）
                    float edgeWorld = Mathf.Min(
                        Mathf.Min(u - insetU, 1f - insetU - u) * _mapWidth,
                        Mathf.Min(v - insetV, 1f - insetV - v) * _mapLength);
                    // ★ Mathf.SmoothStep(from,to,t) 的 t 会被 clamp 到 0..1，
                    //   直接把世界单位 edgeWorld 传进去会恒等于 to（之前 alpha 只有 27/255 的根因）。
                    float edgeT = Mathf.Clamp01(edgeWorld / 0.12f);
                    float coverage = edgeT * edgeT * (3f - 2f * edgeT);
                    float alpha = Mathf.Lerp(bake.SnowAlpha, bake.ForestAlpha, forestMix);
                    alpha *= coverage;

                    // ★ 纸直接合成进这张图，输出不透明：
                    //   透明混合在 Unity 里会被洗白（雪变暗、林变亮，对比度被压），
                    //   烘死之后"所见即所画"，纸纹/暖色也完全可控。
                    var paperC = SamplePaper(u, v);
                    var mixed = Color.Lerp(paperC, col, Mathf.Clamp01(alpha));
                    pxOut[idx] = new Color32(
                        (byte)Mathf.Clamp(mixed.r * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(mixed.g * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(mixed.b * 255f, 0f, 255f),
                        255);
                }
            });

            if (_bakedTerrain != null) Destroy(_bakedTerrain);
            if (_shadowTexture != null) Destroy(_shadowTexture);
            _bakedTerrain = new Texture2D(bw, bh, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "PCG_TerrainLayer",
            };
            _bakedTerrain.SetPixels32(pxOut);
            _bakedTerrain.Apply(false, false);

            var layerMr = EnsureTerrainLayer();
            // 地形层用 Unlit：木刻/平涂画在纸上，不该再吃一遍方向光；
            // 之前用 Lit 时雪地被暖光+环境光推到纯白，林地也被提亮，整张图发白、层次消失。
            var layerMat = SpriteMaterial(_bakedTerrain, TerrainQueue);
            // 平贴在地图上的整层图，永远画在纸面之上（避免深度/排序导致的“看不见”）
            if (layerMat.HasProperty("_ZTest"))
                layerMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            layerMr.sharedMaterial = layerMat;

            int minA = 255, maxA = 0;
            long opaque = 0;
            for (int i = 0; i < pxOut.Length; i++)
            {
                int a = pxOut[i].a;
                if (a < minA) minA = a;
                if (a > maxA) maxA = a;
                if (a > 8) opaque++;
            }

            swBake.Stop();
            if (_verboseLog)
            {
                int mountCells = 0, waterCells = 0;
                if (_plan.Feature != null)
                    for (int fi = 0; fi < _plan.Feature.Length; fi++)
                    {
                        if (_plan.Feature[fi] == 1) mountCells++;
                        else if (_plan.Feature[fi] == 2) waterCells++;
                    }
                int totalCells = Mathf.Max(1, _plan.Feature != null ? _plan.Feature.Length : 1);
                Debug.Log("[PCG] 地形层 " + bw + "×" + bh + "（烘焙 " + swBake.ElapsedMilliseconds + " ms）"
                    + "，林地 " + (_plan.ForestShare() * 100f).ToString("F1") + "%"
                    + "，山 " + (mountCells * 100f / totalCells).ToString("F1") + "%"
                    + "，湖 " + (waterCells * 100f / totalCells).ToString("F1") + "%"
                    + "，雪α " + bake.SnowAlpha.ToString("F2")
                    + "，林α " + bake.ForestAlpha.ToString("F2")
                    + "，mapFields=" + _mapWidth + "×" + _mapLength
                    + "，inset=" + bake.Inset
                    + "，alpha实际 " + minA + "~" + maxA
                    + "，覆盖 " + (opaque * 100 / Mathf.Max(1, pxOut.Length)) + "%"
                    + "｜对象 active=" + layerMr.gameObject.activeInHierarchy
                    + " enabled=" + layerMr.enabled
                    + " pos=" + layerMr.transform.position
                    + " scale=" + layerMr.transform.lossyScale
                    + " shader=" + (layerMat.shader != null ? layerMat.shader.name : "null")
                    + " queue=" + layerMat.renderQueue
                    + " tex=" + (layerMat.GetTexture("_BaseMap") != null));
            }

#if UNITY_EDITOR
            try
            {
                string dir = System.IO.Path.Combine(Application.dataPath, "..", "Logs");
                System.IO.Directory.CreateDirectory(dir);
                string path = System.IO.Path.Combine(dir, "pcg_terrain_dump.png");
                System.IO.File.WriteAllBytes(path, _bakedTerrain.EncodeToPNG());
                Debug.Log("[PCG] 地形贴图导出：" + path);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[PCG] 地形贴图导出失败：" + e.Message);
            }
#endif
        }

        private Renderer EnsureTerrainLayer()
        {
            var t = _generatedRoot.Find("TerrainLayer_PCG");
            GameObject go;
            if (t == null)
            {
                // 用 Primitive Quad：和纸面板子同一套 mesh/UV 约定，避免自建 mesh 的坑
                go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "TerrainLayer_PCG";
                var col = go.GetComponent<Collider>();
                if (col != null)
                {
                    col.enabled = false;   // 先禁用，避免第一帧挡住节点点击
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                go.transform.SetParent(_generatedRoot, false);
            }
            else go = t.gameObject;

            // 每次都强制对齐（旧对象可能来自不同尺寸的一代）
            go.transform.localPosition = new Vector3(0f, 0.008f, _mapCenterZ);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(_mapWidth, _mapLength, 1f);
            go.SetActive(true);

            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            if (mf.sharedMesh == null) mf.sharedMesh = CenteredQuad();

            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();
            mr.enabled = true;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        /// <summary>双线性采样高度场（gx/gy 是格子坐标）。</summary>
        private static float SampleHeightBilinear(ExpeditionMapPlan plan, float gx, float gy)
        {
            if (plan.Height == null || plan.Height.Length < plan.GridW * plan.GridH) return 0f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(gx), 0, plan.GridW - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(gy), 0, plan.GridH - 1);
            int x1 = Mathf.Min(x0 + 1, plan.GridW - 1);
            int y1 = Mathf.Min(y0 + 1, plan.GridH - 1);
            float fx = Mathf.Clamp01(gx - x0);
            float fy = Mathf.Clamp01(gy - y0);
            float a = Mathf.Lerp(plan.Height[y0 * plan.GridW + x0], plan.Height[y0 * plan.GridW + x1], fx);
            float b = Mathf.Lerp(plan.Height[y1 * plan.GridW + x0], plan.Height[y1 * plan.GridW + x1], fx);
            return Mathf.Lerp(a, b, fy);
        }

        /// <summary>可分离盒式模糊（就地）。</summary>
        private static void BlurMask(float[] m, int w, int h, int r)
        {
            var tmp = new float[m.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f; int n = 0;
                    for (int k = -r; k <= r; k++)
                    {
                        int xx = Mathf.Clamp(x + k, 0, w - 1);
                        sum += m[y * w + xx]; n++;
                    }
                    tmp[y * w + x] = sum / n;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f; int n = 0;
                    for (int k = -r; k <= r; k++)
                    {
                        int yy = Mathf.Clamp(y + k, 0, h - 1);
                        sum += tmp[yy * w + x]; n++;
                    }
                    m[y * w + x] = sum / n;
                }
        }

        /// <summary>按 tiling 采样（CPU 侧等价于 UV 平铺，双线性）。</summary>
        private Color SamplePaper(float u, float v)
        {
            if (!_paperReady || _paperPx == null) return new Color(0.90f, 0.86f, 0.76f);
            int x = Mathf.Clamp((int)(u * _paperW), 0, _paperW - 1);
            int y = Mathf.Clamp((int)(v * _paperH), 0, _paperH - 1);
            var c = _paperPx[y * _paperW + x];
            return new Color(c.r / 255f, c.g / 255f, c.b / 255f, 1f);
        }

        /// <summary>主线程预取纸像素（并行烘焙里不能再碰 Texture2D API）。</summary>
        private void PreparePaperPixels()
        {
            _paperReady = _paperTexture != null && _paperTexture.isReadable;
            if (!_paperReady)
            {
                Debug.LogWarning("[PCG] 纸底不可读（未开 Read/Write），地形层只能用纯色纸底。跑一次「修复地形资产导入设置」或让 EditorAutoBindArt 兜底。");
                return;
            }
            if (_paperPx == null)
            {
                _paperPx = _paperTexture.GetPixels32();
                _paperW = _paperTexture.width;
                _paperH = _paperTexture.height;
            }
        }

        private static Color SampleTiled(Color32[] px, int w, int h, float u, float v, float tiling)
        {
            float x = Mathf.Repeat(u * tiling, 1f) * (w - 1);
            float y = Mathf.Repeat(v * tiling, 1f) * (h - 1);
            int x0 = (int)x, y0 = (int)y;
            int x1 = (x0 + 1) % w, y1 = (y0 + 1) % h;
            float fx = x - x0, fy = y - y0;

            Color c00 = px[y0 * w + x0], c10 = px[y0 * w + x1];
            Color c01 = px[y1 * w + x0], c11 = px[y1 * w + x1];
            return Color.Lerp(Color.Lerp(c00, c10, fx), Color.Lerp(c01, c11, fx), fy);
        }

        // ==================================================================
        //  ⑥ 道具（R05/R06）
        // ==================================================================
        private void ScatterProps()
        {
            var root = Child("Props");
            EnvironmentPropCount = 0;
            if (_plan.ContextDriven && _useBiomeEnvironment)
            {
                ScatterEnvironment(root);
                return;
            }
            var props = _plan.Props;
            int spawned = 0;

            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                var tex = TextureFor(p.Kind);
                if (tex == null) continue;

                // ★ 2026-10-26：宽度用**画布**宽高比（贴图本身），摆放锚点用**墨迹**
                var art = ExpeditionArtMetrics.Prop(p.Kind);
                float height = Mathf.Max(0.05f, p.Height);
                float width = height * art.CanvasAspect;
                // 墨迹接地：Pine_D/E 画布底下有 9% 空白、Rock 有 9%、Cabin 有 9%，
                // 以前按画布底对齐，这些物件都是浮在地面上方的。
                float px = p.X + art.CenterShift(height);
                float pz = p.Z + art.GroundShift(height);
                int bucket = Bucket(pz);

                // 原图自带落地投影的（Pine_C/D、树丛、Rock_B）不再叠一张程序阴影，
                // 否则会出现「一深一浅两团影子」。
                if (!art.BakedShadow)
                {
                    float inkW = height * art.InkWidthPerHeight;
                    float shadowW = Mathf.Max(0.16f, inkW * 0.90f);
                    float shadowD = Mathf.Clamp(height * 0.28f, 0.12f, 0.55f);
                    SpawnShadow(root, px + inkW * 0.30f, pz - shadowD * 0.45f,
                                shadowW, shadowD, PropQueueBase + bucket - 1);
                }

                var go = new GameObject("Prop_" + p.Kind + "_" + i);
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(px, 0.026f, pz + _mapCenterZ);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                go.transform.localScale = new Vector3(p.Flip ? -width : width, height, 1f);

                go.AddComponent<MeshFilter>().sharedMesh = PropQuad();
                var mr = go.AddComponent<MeshRenderer>();
                // 按 z 分桶排队，保证“南边的树盖住北边的树”（透明物体不能靠深度排序）
                // 相机在南边（-Z）往北看：z 越小越靠近镜头，必须后画。
                mr.sharedMaterial = SpriteMaterial(tex, PropQueueBase + bucket);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                spawned++;
            }

            if (_verboseLog) Debug.Log("[PCG] 道具 " + spawned + " 个（树/石/屋）。");
        }

        // ==================================================================
        //  R11 —— 山 / 湖的视觉锚点（平贴 decal，压在连线下面）
        // ==================================================================
        private void PlaceFeatures()
        {
            if (_plan == null || _plan.Features == null || _plan.Features.Count == 0) return;
            var root = Child("Features");
            int placed = 0;

            for (int i = 0; i < _plan.Features.Count; i++)
            {
                var f = _plan.Features[i];
                Texture2D tex = f.Kind == ExpeditionFeatureKind.Mountain
                    ? MountainAt(f.SpriteIndex)
                    : _lakeSprite;
                if (tex == null || f.QuadHeight <= 0.01f) continue;

                // 尺寸/基线已经由规则层按**墨迹**算好（墨迹宽 = 2×RadiusX×fit，墨迹底贴椭圆南缘）。
                // 生成器只做「不出纸面」的兜底夹取，不再自己推比例。
                float height = f.QuadHeight;
                float width = height * (tex.height > 0 ? (float)tex.width / tex.height : 1f);
                float halfW = _mapWidth * 0.5f, halfL = _mapLength * 0.5f;
                float x = Mathf.Clamp(f.BaseX, -halfW + width * 0.5f + 0.05f, halfW - width * 0.5f - 0.05f);
                float z = Mathf.Clamp(f.BaseZ, -halfL + 0.05f, halfL - height - 0.05f);

                SpawnFeatureSprite(root, tex, x, z, height, FeatureQueue + (i % 4), false);
                placed++;
            }

            if (_verboseLog) Debug.Log("[PCG] 山/湖贴图 " + placed + " 个。");
        }

        private void PlaceDrifts()
        {
            if (_plan == null || _plan.Drifts == null || _plan.Drifts.Count == 0) return;
            if (_tinySlopes == null || _tinySlopes.Length == 0) return;

            var root = Child("Drifts");
            float halfW = _mapWidth * 0.5f, halfL = _mapLength * 0.5f;
            for (int i = 0; i < _plan.Drifts.Count; i++)
            {
                var d = _plan.Drifts[i];
                int index = d.SpriteIndex % _tinySlopes.Length;
                if (!ExpeditionArtMetrics.IsDriftUsable(index)) index = 0;
                var tex = _tinySlopes[index];
                if (tex == null) continue;

                // 雪堆是「贴在地上的薄片」：尺寸与基线由规则层算好（墨迹中心对准高度场抬升的椭圆）
                float height = d.QuadHeight > 0.01f ? d.QuadHeight : 0.7f;
                float inkW = height * ExpeditionArtMetrics.Drift(index).InkWidthPerHeight;
                float inset = _rules.Prop.BorderInset;
                float x = Mathf.Clamp(d.BaseX, -halfW + inkW * 0.5f + inset, halfW - inkW * 0.5f - inset);
                float z = Mathf.Clamp(d.BaseZ, -halfL + inset, halfL - height - inset);

                SpawnShadow(root, x + inkW * 0.28f, z - height * 0.10f,
                            inkW * 0.80f, Mathf.Max(0.10f, height * 0.16f), DriftQueue - 3);
                SpawnFeatureSprite(root, tex, x, z, height, DriftQueue, i % 2 == 1,
                                   Mathf.Sin(d.Rotation * 2.2f) * 10f);
            }
        }

        private Texture2D MountainAt(int index)
        {
            if (_mountainSprites == null || _mountainSprites.Length == 0) return null;
            return _mountainSprites[Mathf.Abs(index) % _mountainSprites.Length];
        }

        private void SpawnShadow(Transform parent, float x, float z, float width, float depth, int queue)
        {
            if (_shadowTexture == null) _shadowTexture = MakeShadowTexture(128, 64);
            var go = new GameObject("Shadow");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, 0.020f, z + _mapCenterZ);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(width, depth, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = CenteredQuad();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = SpriteMaterial(_shadowTexture, queue);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Texture2D MakeShadowTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "PCG_Shadow",
            };
            var px = new Color32[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - cx) / cx;
                    float dy = (y - cy) / cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * 0.55f;
                    px[y * w + x] = new Color32(18, 15, 12, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private void ScatterEnvironment(Transform root)
        {
            var art = _environmentArt != null ? _environmentArt : Resources.Load<ExpeditionEnvironmentArt>("Expedition/EnvironmentArt");
            if (art == null)
            {
                Debug.LogError("[探险地物] 缺少 EnvironmentArt 素材配置，请运行导入环境地物菜单。");
                return;
            }
            var props = ExpeditionEnvironmentField.Generate(_plan, art.Rules(), art.attempts, art.maximum, art.gap);
            foreach (var p in props)
            {
                var entry = art.entries[p.Entry];
                SpawnFeatureSprite(root, entry.texture, p.X, p.Z, p.Height,
                    PropQueueBase + Bucket(p.Z), p.Flip);
            }
            EnvironmentPropCount = props.Count;
            if (_verboseLog) Debug.Log("[探险地物] 按地区放置 " + props.Count + " 件；沙漠备用未散布。");
        }

        private void SpawnFeatureSprite(Transform parent, Texture2D tex, float x, float z,
                                        float height, int queue, bool flip, float yaw = 0f)
        {
            float aspect = tex.height > 0 ? (float)tex.width / tex.height : 1f;
            var go = new GameObject("Feature_" + tex.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, 0.016f, z + _mapCenterZ);
            go.transform.localRotation = Quaternion.Euler(90f, yaw, 0f);
            go.transform.localScale = new Vector3(flip ? -height * aspect : height * aspect, height, 1f);

            go.AddComponent<MeshFilter>().sharedMesh = PropQuad();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = SpriteMaterial(tex, queue);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private Texture2D TextureFor(ExpeditionPropKind kind)
        {
            switch (kind)
            {
                case ExpeditionPropKind.PineA:
                    return SpriteAt(0);
                case ExpeditionPropKind.PineB:
                    return SpriteAt(1);
                case ExpeditionPropKind.PineC:
                    return SpriteAt(2);
                case ExpeditionPropKind.PineCluster:
                    // 三张整片树丛轮换，避免同一张图重复出现
                    if (_forestClumps != null && _forestClumps.Length > 0)
                    {
                        _clumpCursor = (_clumpCursor + 1) % _forestClumps.Length;
                        if (_forestClumps[_clumpCursor] != null) return _forestClumps[_clumpCursor];
                    }
                    return SpriteAt(3);
                case ExpeditionPropKind.PineD:
                    return SpriteAt(4) ?? SpriteAt(0);
                case ExpeditionPropKind.PineE:
                    return SpriteAt(5) ?? SpriteAt(0);
                // 2026-10-26：树丛按三种剪影分开（A/C 稀疏、B 密林墙），
                // 这样「林心用密林、林缘用稀树」在画面上真的是两张不同的图。
                case ExpeditionPropKind.ClumpA:
                    return ClumpAt(0) ?? SpriteAt(3);
                case ExpeditionPropKind.ClumpB:
                    return ClumpAt(1) ?? SpriteAt(3);
                case ExpeditionPropKind.ClumpC:
                    return ClumpAt(2) ?? SpriteAt(3);
                case ExpeditionPropKind.Rock:
                    return _rockSprites != null && _rockSprites.Length > 0 ? _rockSprites[0] : null;
                case ExpeditionPropKind.RockB:
                    return _rockSprites != null && _rockSprites.Length > 1 && _rockSprites[1] != null
                        ? _rockSprites[1]
                        : (_rockSprites != null && _rockSprites.Length > 0 ? _rockSprites[0] : null);
                case ExpeditionPropKind.Cabin:
                    return _cabinSprite;
                default:
                    return null;
            }
        }

        private Texture2D SpriteAt(int i) =>
            _treeSprites != null && i >= 0 && i < _treeSprites.Length ? _treeSprites[i] : null;

        private Texture2D ClumpAt(int i)
        {
            if (_forestClumps == null || i < 0 || i >= _forestClumps.Length) return null;
            return _forestClumps[i];
        }

        // ==================================================================
        //  材质 / 网格
        // ==================================================================
        private Material SpriteMaterial(Texture2D tex, int queue)
        {
            string key = (tex != null ? tex.GetInstanceID().ToString() : "none") + "_" + queue;
            Material cached;
            if (_materialCache.TryGetValue(key, out cached) && cached != null) return cached;

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");
            var mat = new Material(shader) { name = "PCG_Unlit_" + (tex != null ? tex.name : "none") };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = queue;

            _materialCache[key] = mat;
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Material SolidMaterial(Color color, int queue)
        {
            string key = "solid_" + color + "_" + queue;
            Material cached;
            if (_materialCache.TryGetValue(key, out cached) && cached != null) return cached;

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");
            var mat = new Material(shader) { name = "PCG_Ink" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = queue;

            _materialCache[key] = mat;
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Mesh PropQuad()
        {
            if (_propMesh != null) return _propMesh;
            _propMesh = new Mesh { name = "PCG_PropQuad" };
            _propMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f),
                new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f),
            };
            _propMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            _propMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            _propMesh.RecalculateNormals();
            _propMesh.RecalculateBounds();
            return _propMesh;
        }

        private Mesh CenteredQuad()
        {
            if (_centeredQuad != null) return _centeredQuad;
            _centeredQuad = new Mesh { name = "PCG_CenteredQuad" };
            _centeredQuad.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
            };
            _centeredQuad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            _centeredQuad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            _centeredQuad.RecalculateNormals();
            // ★ 必须重算包围盒：否则 mesh.bounds 还是默认零体积，
            //   当四边形中心不在相机视锥里时整个地形层会被视锥剔除（表现为“地形看不见”）。
            _centeredQuad.RecalculateBounds();
            return _centeredQuad;
        }

        // ==================================================================
        //  工具
        // ==================================================================
        private Transform Child(string name)
        {
            var t = _generatedRoot.Find(name);
            if (t != null) return t;
            var go = new GameObject(name);
            go.transform.SetParent(_generatedRoot, false);
            return go.transform;
        }

        private void DestroyGeneratedRoot()
        {
            if (_generatedRoot == null) return;
            if (Application.isPlaying) Destroy(_generatedRoot.gameObject);
            else DestroyImmediate(_generatedRoot.gameObject);
            _generatedRoot = null;
            _materialCache.Clear();
        }

        private System.Collections.IEnumerator FocusCameraNextFrame()
        {
            yield return null;
            var rig = FindObjectOfType<ExpeditionMapCameraRig>();
            var walk = GetComponent<ExpeditionBoardWalk>();
            if (walk != null) { walk.AttachCamera(); yield break; }
            var stationEntry = GetComponent<ExpeditionStationEntry>();
            if (stationEntry != null && stationEntry.FrameOpening(rig)) yield break;
            for (int i = 0; i < _specs.Count; i++)
            {
                if (!_specs[i].IsStart) continue;
                if (rig != null)
                    rig.FocusOn(new Vector2(_specs[i].X, _specs[i].Z + _mapCenterZ));
                break;
            }
        }

        private void OnValidate()
        {
            if (_rules != null) _rules.Sanitize();
            if (_mapWidth < 1f) _mapWidth = 1f;
            if (_mapLength < 1f) _mapLength = 1f;
        }
    }
}
