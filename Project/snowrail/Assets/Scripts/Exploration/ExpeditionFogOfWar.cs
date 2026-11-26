// =============================================================================
//  ExpeditionFogOfWar.cs —— 外出探险的沙盘同源深度雾
//
//  规则不变：当前 + 相邻 1 格可见；访问过的节点和走过的边永久可见；
//  未知区域复用沙盘可见度着色器遮挡。迷雾不写 GameState。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Map.PCG;

namespace Snowrail.Exploration
{
    [DisallowMultipleComponent]
    public sealed class ExpeditionFogOfWar : MonoBehaviour
    {
        [Header("漂浮式 3D 雾层")]
        [Tooltip("留空则读取 Resources/Expedition/WarClouds。")]
        [SerializeField] private ExpeditionCloudArt _cloudArt;
        [Range(0f, 1f)] [SerializeField] private float _fogOpacity = 1f;
        [SerializeField] private Color _fogColor = new Color(0.97f, 0.98f, 1f, 1f);
        [Tooltip("云底和背光面的冷灰阴影。")]
        [SerializeField] private Color _fogShadow = new Color(0.68f, 0.75f, 0.84f, 1f);
        [Tooltip("保留地形时用相机深度雾（沙盘同源着色器）代替漂浮云团；关掉才回到 3D 云层。")]
        [SerializeField] private bool _depthFog = true;

        [SerializeField] private int _renderQueue = 4000;
        private ExpeditionCloudLayer _cloudLayer;
        private ExpeditionMapCameraRig _cameraRig;
        public ExpeditionCloudLayer CloudVisual => _cloudLayer;

        [Header("揭开")]
        [Tooltip("当前/相邻/已访问节点周围揭开的半径（世界单位）。")]
        [SerializeField] private float _revealRadius = 2.4f;
        [Tooltip("揭开边缘的柔化宽度（世界单位）。")]
        [SerializeField] private float _revealSoftness = 1.2f;
        [Tooltip("走过的边被揭开的半宽（世界单位）。")]
        [SerializeField] private float _edgeRevealWidth = 0.55f;
        [Tooltip("覆盖度每秒变化量；越小雾散得越慢。")]
        [SerializeField] private float _revealSpeed = 0.8f;

        [Header("渲染与遮罩")]
        [SerializeField] private int _textureWidth = 512;
        [SerializeField] private int _textureHeight = 328;
        [Tooltip("探险雾上缘高度、厚度、纹理尺度、地表参考高度；沿用沙盘的雾颜色与流动。")]
        [SerializeField] private Vector4 _fogAir = new Vector4(8, 1.8f, 3.5f, 1.3f);

        private float _mapWidth = 25.46f;
        private float _mapLength = 16.26f;
        private float _mapCenterZ = -1.6f;

        private ExplorationGraph _graph;
        private ExplorationSystem _system;
        private ExpeditionVisibilityOverlay _visibility;
        private ExpeditionBoardView _board;
        private MapData _worldData;
        private Transform _worldRoot;
        private Camera _fogCamera;
        private Texture2D _fogTex;
        private byte[] _maskPixels;
        private float[] _cloud;
        private float[] _coverage;
        private byte[] _targetCoverage;
        private bool _dirty;

        /// <summary>上一帧实际扫描的像素数（性能探针/日志用）。</summary>
        public int LastFramePixelCount { get; private set; }
        /// <summary>上一帧真正发生变化的像素数。</summary>
        public int LastFrameChangedPixels { get; private set; }
        /// <summary>迷雾遮罩纹理上传次数（性能探针/日志用）。</summary>
        public int TextureUpdateCount { get; private set; }
        /// <summary>本帧脏 tile 覆盖的像素上限（探针用；实际扫描 ≤ 这个值）。</summary>
        public int DirtyScanPixels { get; private set; }
        public int CoverageWidth => _textureWidth;
        public int CoverageHeight => _textureHeight;
        public bool UsesWorldFog => _visibility != null || (_cloudLayer != null && _cloudLayer.HasVisual);
        public bool UsesSandboxVisibility => _visibility != null;
        private const float UploadInterval = 1f / 30f;
        private const int DirtyTile = 16;
        private float _uploadTimer;
        private bool[] _dirtyTiles;
        private int _dirtyCols, _dirtyRows;

        private string _current;
        private readonly HashSet<string> _visited = new HashSet<string>();
        private readonly Dictionary<string, Collider> _nodeColliders = new Dictionary<string, Collider>();
        private readonly Dictionary<string, ExplorationNodeView> _nodeViews = new Dictionary<string, ExplorationNodeView>();
        private readonly HashSet<string> _walkedEdges = new HashSet<string>();
        private readonly HashSet<string> _visible = new HashSet<string>();
        private readonly HashSet<string> _clickable = new HashSet<string>();
        private readonly Dictionary<string, Transform> _anchors = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Renderer[]> _stationLabels = new Dictionary<string, Renderer[]>();
        private readonly Dictionary<string, Renderer[]> _stationBuildings = new Dictionary<string, Renderer[]>();
        private readonly Dictionary<Renderer, bool> _buildingRenderState = new Dictionary<Renderer, bool>();

        private bool _debugRevealAll;
        private bool _initialized;


        /// <summary>由 ExpeditionPCGGenerator 在生成完节点/锚点后调用。</summary>
        public void Initialize(float mapWidth, float mapLength, float mapCenterZ,
                               ExplorationGraph graph, ExplorationSystem system)
        {
            Initialize(mapWidth, mapLength, mapCenterZ, graph, system, null, null);
        }

        /// <summary>地表与棋盘使用同一份探索覆盖度；雾在相机深度上绘制。</summary>
        public void Initialize(float mapWidth, float mapLength, float mapCenterZ,
                               ExplorationGraph graph, ExplorationSystem system,
                               MapData worldData, Transform worldRoot)
        {
            _mapWidth = Mathf.Max(1f, mapWidth);
            _mapLength = Mathf.Max(1f, mapLength);
            _mapCenterZ = mapCenterZ;
            _graph = graph;
            _system = system;
            _worldData = worldData;
            _worldRoot = worldRoot;

            BuildVisual();
            Hook();
            CacheAnchors();

            string current = system != null && !string.IsNullOrEmpty(system.CurrentNodeId) &&
                             graph != null && graph.TryGetNode(system.CurrentNodeId, out _)
                ? system.CurrentNodeId
                : (graph != null ? graph.StartNodeId : null);
            ResetForExpedition(current);
            _initialized = true;
        }

        private void Start()
        {
            if (_graph == null) _graph = GetComponent<ExplorationGraph>();
            if (_system == null) _system = GetComponent<ExplorationSystem>();
            if (_system == null) _system = Services.Exploration as ExplorationSystem;

            if (!_initialized || !HasVisual) BuildVisual();
            ResolveCamera();
            Hook();
            CacheAnchors();

            if (string.IsNullOrEmpty(_current) && _system != null) _current = _system.CurrentNodeId;
            if (string.IsNullOrEmpty(_current) && _graph != null) _current = _graph.StartNodeId;
            if (!string.IsNullOrEmpty(_current) && _visited.Count == 0) _visited.Add(_current);
            RefreshNow(true);
        }

        private void OnDestroy()
        {
            Unhook();
            RestoreBuildingRenderState();
            _cloudLayer?.Clear();
            _visibility?.Dispose(); _visibility = null;
            DestroyResource(_fogTex);
            _fogTex = null;
        }

        private void Update()
        {
            StepCoverage(Time.unscaledDeltaTime, true);
            if (_cloudLayer != null && _fogCamera != null) _cloudLayer.SetViewPitch(CurrentViewPitch());
        }

        private void OnDisable() { if (_visibility != null) _visibility.Enabled = false; }
        private void OnEnable() { if (_visibility != null) _visibility.Enabled = true; }

        /// <summary>
        /// 推进一帧覆盖度缓动；返回本帧真正扫过的像素数。
        /// 探针可传显式 dt（编辑器非 Play 时 Time 不前进），正常游戏走 Update。
        /// </summary>
        public int StepCoverage(float deltaSeconds, bool allowUpload)
        {
            if (!_dirty || _coverage == null || _targetCoverage == null || _dirtyTiles == null) return 0;

            // 只扫"目标值变过"的 16×16 tile：揭雾一次只动几十个 tile，不必每帧遍历整张 512×328。
            int dirtyTiles = 0;
            for (int i = 0; i < _dirtyTiles.Length; i++) if (_dirtyTiles[i]) dirtyTiles++;
            DirtyScanPixels = dirtyTiles * DirtyTile * DirtyTile;
            if (dirtyTiles == 0)
            {
                _dirty = false;
                LastFramePixelCount = 0;
                LastFrameChangedPixels = 0;
                return 0;
            }

            float step = _revealSpeed * Mathf.Max(0f, deltaSeconds);
            bool changed = false;
            int scanned = 0, processed = 0;
            for (int ty = 0; ty < _dirtyRows; ty++)
            {
                for (int tx = 0; tx < _dirtyCols; tx++)
                {
                    int ti = ty * _dirtyCols + tx;
                    if (!_dirtyTiles[ti]) continue;

                    bool tileChanged = false;
                    int x0 = tx * DirtyTile, x1 = Mathf.Min(x0 + DirtyTile, _textureWidth);
                    int y0 = ty * DirtyTile, y1 = Mathf.Min(y0 + DirtyTile, _textureHeight);
                    for (int y = y0; y < y1; y++)
                    {
                        int row = y * _textureWidth;
                        for (int x = x0; x < x1; x++)
                        {
                            int i = row + x;
                            scanned++;
                            float target = _targetCoverage[i] / 255f;
                            float diff = target - _coverage[i];
                            if (Mathf.Abs(diff) < 0.002f)
                            {
                                _coverage[i] = target;
                                continue;
                            }
                            float speed = step * (0.55f + 0.9f * _cloud[i]);
                            _coverage[i] = Mathf.MoveTowards(_coverage[i], target, speed);
                            changed = true;
                            tileChanged = true;
                            processed++;
                        }
                    }
                    if (!tileChanged) _dirtyTiles[ti] = false;
                }
            }
            LastFramePixelCount = scanned;
            LastFrameChangedPixels = processed;

            if (changed)
            {
                // 覆盖度更新节流到 ~30Hz；屏幕遮罩只在六边格状态改变时上传。
                if (allowUpload)
                {
                    _uploadTimer += deltaSeconds;
                    if (_uploadTimer >= UploadInterval)
                    {
                        ApplyTexture();
                        _uploadTimer = 0f;
                    }
                }
            }
            else
            {
                _dirty = false;
                if (allowUpload) ApplyTexture();
                _uploadTimer = 0f;
            }
            return processed;
        }

        private bool HasVisual => _board != null || _visibility != null || (_cloudLayer != null && _cloudLayer.HasVisual);

        /// <summary>地形或视角变化时更新实体云层的高度。</summary>
        public void RefreshCloudHeight()
        {
            if (_cloudLayer != null && _cloudLayer.RequiresHigherBase(transform)) BuildVisual();
            ResolveCamera();
            if (_cloudLayer != null && _fogCamera != null)
                _cloudLayer.SetViewPitch(CurrentViewPitch());
        }

        private void ResolveCamera()
        {
            if (_fogCamera == null) _fogCamera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();
            if (_fogCamera != null && _cameraRig == null)
                _cameraRig = _fogCamera.GetComponent<ExpeditionMapCameraRig>();
        }

        private float CurrentViewPitch()
        {
            if (_cameraRig != null) return _cameraRig.CurrentPitch;
            if (_fogCamera == null) return 60f;
            float pitch = _fogCamera.transform.eulerAngles.x;
            return pitch > 180f ? 360f - pitch : pitch;
        }

        // =====================================================================
        //  事件
        // =====================================================================
        private void Hook()
        {
            if (_system == null) return;
            _system.ExpeditionEntered -= OnExpeditionEntered;
            _system.ExpeditionEntered += OnExpeditionEntered;
            _system.NodeArrived -= OnNodeArrived;
            _system.NodeArrived += OnNodeArrived;
            _system.CellStepSettled -= OnCellSettled;
            _system.CellStepSettled += OnCellSettled;
        }

        private void Unhook()
        {
            if (_system == null) return;
            _system.ExpeditionEntered -= OnExpeditionEntered;
            _system.NodeArrived -= OnNodeArrived;
            _system.CellStepSettled -= OnCellSettled;
        }

        private void OnCellSettled(Vector3 position, int minutes) => RefreshNow(false);

        private void OnExpeditionEntered(string nodeId)
        {
            ResetForExpedition(nodeId);
        }

        private void OnNodeArrived(string from, string to)
        {
            if (!string.IsNullOrEmpty(from)) _visited.Add(from);
            if (!string.IsNullOrEmpty(to))
            {
                _visited.Add(to);
                _current = to;
            }
            if (!string.IsNullOrEmpty(from) && !string.IsNullOrEmpty(to))
                _walkedEdges.Add(EdgeKey(from, to));

            CacheAnchorsIfNeeded();
            RefreshNow(false);
        }

        private void ResetForExpedition(string nodeId)
        {
            _visited.Clear();
            _walkedEdges.Clear();
            _current = nodeId;
            if (!string.IsNullOrEmpty(nodeId)) _visited.Add(nodeId);

            CacheAnchorsIfNeeded();
            RefreshNow(true);
        }

        // =====================================================================
        //  可见集合 + 刷新（规则保持原实现）
        // =====================================================================
        private void RefreshNow(bool snap)
        {
            if (_graph == null) return;
            if (string.IsNullOrEmpty(_current)) _current = _graph.StartNodeId;
            if (string.IsNullOrEmpty(_current)) return;

            _visible.Clear();
            _clickable.Clear();

            foreach (var id in _visited) _visible.Add(id);

            if (_system != null && _system.BoardWalk != null)
            {
                foreach (var node in _graph.Nodes)
                    if (_system.BoardWalk.HasSeenNode(node.Id)) _visible.Add(node.Id);
                CacheAnchorsIfNeeded(); UpdateNodeInteraction();
                return;
            }
            _visible.Add(_current);
            _clickable.Add(_current);
            ExplorationNodeDefinition currentDef;
            if (_graph.TryGetNode(_current, out currentDef) && currentDef.Neighbours != null)
            {
                for (int i = 0; i < currentDef.Neighbours.Length; i++)
                {
                    string n = currentDef.Neighbours[i];
                    if (string.IsNullOrEmpty(n)) continue;
                    _visible.Add(n);
                    _clickable.Add(n);
                }
            }

            CacheAnchorsIfNeeded();
            BuildTarget();
            UpdateNodeInteraction();

            if (snap && _coverage != null && _targetCoverage != null)
            {
                for (int i = 0; i < _coverage.Length; i++)
                    _coverage[i] = _targetCoverage[i] / 255f;
                ApplyTexture();
                _dirty = false;
                _uploadTimer = 0f;
                ResetDirtyTiles();
            }
            else MarkChangingTiles();
        }

        private void CacheAnchorsIfNeeded()
        {
            if (_anchors.Count > 0) return;
            CacheAnchors();
        }

        private void CacheAnchors()
        {
            RestoreBuildingRenderState();
            _anchors.Clear();
            _stationLabels.Clear();
            _stationBuildings.Clear();
            var station = ExpeditionContextSlot.Station;
            var all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;
                string name = t.name;
                if (ExpeditionContextSlot.Station != null && name.StartsWith("PoiLabel_"))
                    _stationLabels[name.Substring("PoiLabel_".Length)] = t.GetComponentsInChildren<Renderer>(true);
                if (station != null && name.EndsWith(" · 同源展开"))
                    foreach (var node in station.Profile.nodes)
                        if (name == node.anchorId + " · 同源展开")
                        {
                            var renderers = t.GetComponentsInChildren<Renderer>(true);
                            _stationBuildings[node.id] = renderers;
                            foreach (var renderer in renderers) _buildingRenderState[renderer] = renderer.forceRenderingOff;
                            break;
                        }
                if (!name.StartsWith("BP_N_") || !name.EndsWith("_Top")) continue;
                string id = name.Substring(5, name.Length - 5 - 4);
                if (string.IsNullOrEmpty(id)) continue;
                _anchors[id] = t;
                // 交互组件只取一次：以前每次刷新都要对每颗节点 GetComponent。
                var collider = t.GetComponent<Collider>();
                if (collider != null) _nodeColliders[id] = collider;
                var view = t.GetComponent<ExplorationNodeView>();
                if (view != null) _nodeViews[id] = view;
            }
        }

        private void UpdateNodeInteraction()
        {
            if (_graph == null) return;
            // The walking board hides distant information with framing, not disappearing houses.
            // Labels still describe discovered locations; authored renderer exclusions survive.
            bool walkingBoard = _system != null && _system.BoardWalk != null;
            foreach (var building in _stationBuildings)
                foreach (var renderer in building.Value)
                    if (renderer != null)
                        renderer.forceRenderingOff = _buildingRenderState[renderer] ||
                            (!walkingBoard && !_debugRevealAll && !_visible.Contains(building.Key));
            for (int i = 0; i < _graph.Nodes.Count; i++)
            {
                var def = _graph.Nodes[i];
                if (def == null || string.IsNullOrEmpty(def.Id)) continue;
                Transform anchor;
                if (!_anchors.TryGetValue(def.Id, out anchor) || anchor == null) continue;

                bool clickable = _system != null && _system.BoardWalk != null ? false : _clickable.Contains(def.Id);
                bool visible = _visible.Contains(def.Id);

                if (_nodeColliders.TryGetValue(def.Id, out var col) && col != null) col.enabled = clickable;
                if (_nodeViews.TryGetValue(def.Id, out var view) && view != null) view.enabled = visible;
                if (_stationLabels.TryGetValue(def.Id, out var labels))
                    foreach (var label in labels) if (label != null) label.enabled = visible;
            }
        }

        private void RestoreBuildingRenderState()
        {
            foreach (var state in _buildingRenderState)
                if (state.Key != null) state.Key.forceRenderingOff = state.Value;
            _buildingRenderState.Clear();
        }

        // =====================================================================
        //  地面覆盖度与沙盘同源深度雾
        // =====================================================================
        private void BuildVisual()
        {
            if (_mapWidth <= 0.1f || _mapLength <= 0.1f) return;
            _visibility?.Dispose(); _visibility = null;

            EnsureCoverageBuffers();
            EnsureCoverageTexture();
            if (_cloud == null || _cloud.Length != _coverage.Length) BuildCloud();
            _board = _worldRoot != null ? _worldRoot.GetComponent<ExpeditionBoardView>() : null;
            if (_board != null)
            {
                _revealRadius = _board.Style.revealRadius; _revealSoftness = _board.Style.revealSoftness;
                    _board.BindKnowledge(transform.Find("[PCG Generated]") ?? transform, _fogTex,
                    new Vector4(-_mapWidth * .5f, _mapCenterZ - _mapLength * .5f, _mapWidth, _mapLength));
                ApplyTexture(); ResetDirtyTiles(); return;
            }
            // The close follow view provides the exploration horizon. Keep knowledge
            // gating for labels/landmarks without a thick blanket over the board.
            if (_system != null && _system.BoardWalk != null) return;
            ResolveCamera();
            if (_depthFog && _fogCamera != null && TryBuildDepthFog())
            {
                ApplyTexture();
                ResetDirtyTiles();
                return;
            }
            if (_cloudLayer == null) _cloudLayer = new ExpeditionCloudLayer();
            _cloudLayer.Build(transform, _mapWidth, _mapLength, _mapCenterZ, _fogTex,
                _renderQueue, _fogColor, _fogShadow, _fogOpacity, _cloudArt,
                _worldData, _worldRoot, CurrentViewPitch());
            ApplyTexture();
            ResetDirtyTiles();
        }

        /// <summary>
        /// 保留地形时用沙盘同源的相机深度雾：覆盖度纹理直接投到真实地形上，
        /// 不会像 3D 云团那样在揭雾时产生"浮在地图上方"的视差。
        /// </summary>
        private bool TryBuildDepthFog()
        {
            try
            {
                float floor = _worldData != null ? _worldData.MinHeight - 0.6f : -0.6f;
                float top = _worldData != null ? _worldData.MaxHeight + 3.2f : 6f;
                float ground = _worldData != null ? _worldData.MinHeight + 0.8f : 1.2f;
                var rect = new Vector4(-_mapWidth * 0.5f, _mapCenterZ - _mapLength * 0.5f, _mapWidth, _mapLength);
                var air = new Vector4(top, Mathf.Max(0.2f, _fogAir.y), _fogAir.z, ground);
                _visibility = new ExpeditionVisibilityOverlay(_fogCamera, _fogTex, rect, floor, air);
                return true;
            }
            catch (System.Exception error)
            {
                _visibility?.Dispose();
                _visibility = null;
                Debug.LogWarning("[探险] 深度雾初始化失败，回退 3D 云层：" + error.Message, this);
                return false;
            }
        }

        private void EnsureCoverageBuffers()
        {
            int length = _textureWidth * _textureHeight;
            if (_coverage != null && _coverage.Length == length && _targetCoverage != null && _targetCoverage.Length == length)
            {
                return;
            }

            _coverage = new float[length];
            _targetCoverage = new byte[length];
            _dirtyCols = Mathf.CeilToInt(_textureWidth / (float)DirtyTile);
            _dirtyRows = Mathf.CeilToInt(_textureHeight / (float)DirtyTile);
            _dirtyTiles = new bool[_dirtyCols * _dirtyRows];
            _cloud = null;
            BuildCloud();
        }

        private void EnsureCoverageTexture()
        {
            if (_fogTex != null && _fogTex.width == _textureWidth && _fogTex.height == _textureHeight) return;
            DestroyResource(_fogTex);
            _fogTex = new Texture2D(_textureWidth, _textureHeight, TextureFormat.R8, false)
            {
                name = "ExpeditionFogCoverage",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _maskPixels = new byte[_textureWidth * _textureHeight];
        }

        /// <summary>固定噪声只柔化揭雾边缘，不随时间移动探索边界。</summary>
        private void BuildCloud()
        {
            if (_coverage == null) return;
            _cloud = new float[_coverage.Length];
            var asset = Resources.Load<TextAsset>("Exploration/FogMist");
            if (asset != null)
            {
                var tex = new Texture2D(2, 2);
                if (tex.LoadImage(asset.bytes))
                {
                    for (int y = 0; y < _textureHeight; y++)
                    {
                        float v = (y + 0.5f) / _textureHeight;
                        for (int x = 0; x < _textureWidth; x++)
                        {
                            float u = (x + 0.5f) / _textureWidth;
                            Color col = tex.GetPixelBilinear(u, v);
                            _cloud[y * _textureWidth + x] = Mathf.Clamp01(col.grayscale);
                        }
                    }
                    DestroyResource(tex);
                    return;
                }
                DestroyResource(tex);
            }

            for (int y = 0; y < _textureHeight; y++)
            {
                float v = (y + 0.5f) / _textureHeight;
                for (int x = 0; x < _textureWidth; x++)
                {
                    float u = (x + 0.5f) / _textureWidth;
                    float wx = u * 4.6f + Mathf.PerlinNoise(u * 2.1f + 11.3f, v * 2.1f + 7.7f) * 0.85f;
                    float wy = v * 3.6f + Mathf.PerlinNoise(u * 2.1f + 3.1f, v * 2.1f + 9.2f) * 0.75f;
                    float big = Mathf.PerlinNoise(wx, wy);
                    float mid = Mathf.PerlinNoise(u * 8.5f + 4.0f, v * 8.5f + 8.0f);
                    float fine = Mathf.PerlinNoise(u * 21.0f + 2.0f, v * 21.0f + 6.0f);
                    float n = big * 0.55f + mid * 0.30f + fine * 0.15f;
                    _cloud[y * _textureWidth + x] = Mathf.Clamp01((n - 0.38f) / 0.32f);
                }
            }
        }

        private void ApplyTexture()
        {
            if (_fogTex == null || _maskPixels == null || _coverage == null) return;
            TextureUpdateCount++;
            for (int i = 0; i < _maskPixels.Length; i++)
                _maskPixels[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(_coverage[i] * 255f), 0, 255);
            _fogTex.SetPixelData(_maskPixels, 0);
            _fogTex.Apply(false, false);
        }

        // =====================================================================
        //  目标覆盖（半径、胶囊、扰动及持久可见规则）
        // =====================================================================
        private void BuildTarget()
        {
            if (_targetCoverage == null) return;
            for (int i = 0; i < _targetCoverage.Length; i++) _targetCoverage[i] = 0;

            if (_debugRevealAll)
            {
                for (int i = 0; i < _targetCoverage.Length; i++) _targetCoverage[i] = 255;
                return;
            }

            foreach (var id in _visible)
            {
                ExplorationNodeDefinition def;
                if (!_graph.TryGetNode(id, out def) || def == null) continue;
                var station = ExpeditionContextSlot.Station;
                float landscapeRadius = _revealRadius;
                if (station != null)
                    foreach (var node in station.Profile.nodes)
                        if (node.id == id && node.landscapeRevealRadius > 0)
                            landscapeRadius = node.landscapeRevealRadius;
                RevealCircle(def.Position.x, def.Position.z, landscapeRadius);
                if (station != null && station.TryGetStreetBuilding(id, out var building, out float radius))
                    RevealCircle(building.x, building.y + _mapCenterZ, radius + .6f);
            }

            ExplorationNodeDefinition cur;
            if (_graph.TryGetNode(_current, out cur) && cur != null && cur.Neighbours != null)
            {
                for (int i = 0; i < cur.Neighbours.Length; i++)
                    RevealEdge(_current, cur.Neighbours[i]);
            }
            foreach (var key in _walkedEdges)
            {
                int split = key.IndexOf('|');
                if (split <= 0) continue;
                RevealEdge(key.Substring(0, split), key.Substring(split + 1));
            }
        }

        /// <summary>连续揭开节点周围区域，云噪声只轻微侵蚀边缘，不将可见区吸附到格心。</summary>
        private void RevealCircle(float worldX, float worldZ, float radius = -1)
        {
            float r = radius > 0 ? radius : _revealRadius;
            float soft = Mathf.Max(0.02f, _revealSoftness);
            float halfW = _mapWidth * 0.5f, halfL = _mapLength * 0.5f;   // 像素↔世界换算要用

            Vector2 c = WorldToPixel(worldX, worldZ);
            float rPixX = (r + soft) / _mapWidth * (_textureWidth - 1);
            float rPixY = (r + soft) / _mapLength * (_textureHeight - 1);
            int x0 = Mathf.FloorToInt(c.x - rPixX), x1 = Mathf.CeilToInt(c.x + rPixX);
            int y0 = Mathf.FloorToInt(c.y - rPixY), y1 = Mathf.CeilToInt(c.y + rPixY);

            for (int y = y0; y <= y1; y++)
            {
                if (y < 0 || y >= _textureHeight) continue;
                float wz = (y / (float)(_textureHeight - 1)) * _mapLength + _mapCenterZ - halfL;
                for (int x = x0; x <= x1; x++)
                {
                    if (x < 0 || x >= _textureWidth) continue;
                    float wx = (x / (float)(_textureWidth - 1)) * _mapWidth - halfW;
                    int idx = y * _textureWidth + x;
                    float dx = wx - worldX, dz = wz - worldZ;
                    // Noise only erodes the configured soft edge. Negative offsets
                    // extended beyond this loop's support and were cut into squares.
                    float d = Mathf.Sqrt(dx * dx + dz * dz)
                        + Mathf.Max(0f, _cloud[idx] - 0.5f) * soft * 1.4f;
                    float cov = 1f - SmoothStep(r, r + soft, d);
                    if (cov <= 0f) continue;
                    RevealPixel(idx, cov);
                }
            }
        }

        private void RevealEdge(string aId, string bId)
        {
            if (string.IsNullOrEmpty(aId) || string.IsNullOrEmpty(bId)) return;
            ExplorationNodeDefinition a, b;
            if (!_graph.TryGetNode(aId, out a) || !_graph.TryGetNode(bId, out b)) return;

            var streets = ExpeditionContextSlot.Station?.Streets;
            var path = streets?.Path(aId, bId);
            if (path != null)
            {
                for (int i = 1; i < path.Length; i++)
                    RevealSegment(path[i - 1].x, path[i - 1].y + _mapCenterZ,
                        path[i].x, path[i].y + _mapCenterZ, streets.Radius * 3.5f);
                return;
            }
            RevealSegment(a.Position.x, a.Position.z, b.Position.x, b.Position.z, _edgeRevealWidth);
        }

        private void RevealSegment(float ax, float az, float bx, float bz, float width)
        {

            // ★ 距离统一在世界空间算：纹理不是方形（512×328），按像素算会让纵向宽度变窄。
            Vector2 pa = WorldToPixel(ax, az);
            Vector2 pb = WorldToPixel(bx, bz);
            float half = width * 0.5f;
            float soft = Mathf.Max(0.02f, _revealSoftness);
            float reach = half + soft;
            float padX = reach / _mapWidth * (_textureWidth - 1);
            float padY = reach / _mapLength * (_textureHeight - 1);

            float dxw = bx - ax, dzw = bz - az;
            float lenW = Mathf.Sqrt(dxw * dxw + dzw * dzw);
            if (lenW < 0.001f) { RevealCircle(ax, az); return; }

            int x0 = Mathf.FloorToInt(Mathf.Min(pa.x, pb.x) - padX);
            int x1 = Mathf.CeilToInt(Mathf.Max(pa.x, pb.x) + padX);
            int y0 = Mathf.FloorToInt(Mathf.Min(pa.y, pb.y) - padY);
            int y1 = Mathf.CeilToInt(Mathf.Max(pa.y, pb.y) + padY);

            float halfW = _mapWidth * 0.5f, halfL = _mapLength * 0.5f;
            float invLen2 = 1f / (lenW * lenW);

            for (int y = y0; y <= y1; y++)
            {
                if (y < 0 || y >= _textureHeight) continue;
                float wz = (y / (float)(_textureHeight - 1)) * _mapLength + _mapCenterZ - halfL;
                for (int x = x0; x <= x1; x++)
                {
                    if (x < 0 || x >= _textureWidth) continue;
                    float wx = (x / (float)(_textureWidth - 1)) * _mapWidth - halfW;
                    float t = Mathf.Clamp01(((wx - ax) * dxw + (wz - az) * dzw) * invLen2);
                    float qx = ax + dxw * t, qz = az + dzw * t;
                    float ddx = wx - qx, ddz = wz - qz;
                    int idx = y * _textureWidth + x;
                    // Keep the capsule inside half + soft, like the node circles.
                    float d = Mathf.Sqrt(ddx * ddx + ddz * ddz)
                        + Mathf.Max(0f, _cloud[idx] - 0.5f) * soft * 1.6f;
                    float cov = 1f - SmoothStep(half, half + soft, d);
                    if (cov <= 0f) continue;
                    RevealPixel(idx, cov);
                }
            }
        }

        private void RevealPixel(int idx, float coverage)
        {
            int v = Mathf.Clamp(Mathf.RoundToInt(coverage * 255f), 0, 255);
            if (v <= _targetCoverage[idx]) return;

            _targetCoverage[idx] = (byte)v;
        }

        private void MarkChangingTiles()
        {
            ResetDirtyTiles();
            _dirty = false;
            if (_coverage == null || _targetCoverage == null || _dirtyTiles == null) return;
            // Compare against the displayed mask, once per knowledge change.
            // RevealPixel only visits nonzero destinations; using it to mark
            // tiles missed areas becoming fully covered and left square holes.
            // This also preserves unfinished fades when another arrival occurs.
            for (int i = 0; i < _coverage.Length; i++)
            {
                if (Mathf.Abs(_coverage[i] - _targetCoverage[i] / 255f) < .002f) continue;
                int x = i % _textureWidth, y = i / _textureWidth;
                _dirtyTiles[(y / DirtyTile) * _dirtyCols + x / DirtyTile] = true;
                _dirty = true;
            }
        }

        private void ResetDirtyTiles()
        {
            if (_dirtyTiles != null) System.Array.Clear(_dirtyTiles, 0, _dirtyTiles.Length);
        }

        private Vector2 WorldToPixel(float worldX, float worldZ)
        {
            float u = (worldX + _mapWidth * 0.5f) / _mapWidth;
            float v = (worldZ - _mapCenterZ + _mapLength * 0.5f) / _mapLength;
            return new Vector2(u * (_textureWidth - 1), v * (_textureHeight - 1));
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            if (edge1 <= edge0) return x < edge0 ? 0f : 1f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static string EdgeKey(string a, string b)
        {
            return string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
        }

        private static void DestroyResource(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }

        // =====================================================================
        //  调试
        // =====================================================================
        /// <summary>给批处理出图用：true = 雾全部揭开；false = 恢复迷雾。</summary>
        public void SetDebugRevealAll(bool revealAll)
        {
            _debugRevealAll = revealAll;
            RefreshNow(true);
        }
    }
}
