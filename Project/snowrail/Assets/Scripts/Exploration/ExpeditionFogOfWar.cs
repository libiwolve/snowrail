// =============================================================================
//  ExpeditionFogOfWar.cs —— 外出探险的 3D 云朵战争迷雾
//
//  规则不变：当前 + 相邻 1 格可见；访问过的节点和走过的边永久可见；
//  其余区域由高于地图模型的实体云团覆盖。迷雾不写 GameState。
//  本类负责覆盖度与节点交互；ExpeditionCloudLayer 负责 Blender 云团表现。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Exploration
{
    [DisallowMultipleComponent]
    public sealed class ExpeditionFogOfWar : MonoBehaviour
    {
        [Header("3D 云层外观")]
        [Tooltip("留空则读取 Resources/Expedition/WarClouds。")]
        [SerializeField] private ExpeditionCloudArt _cloudArt;
        [Range(0f, 1f)] [SerializeField] private float _fogOpacity = 1f;
        [SerializeField] private Color _fogColor = new Color(0.97f, 0.98f, 1f, 1f);
        [Tooltip("云底和背光面的冷灰阴影。")]
        [SerializeField] private Color _fogShadow = new Color(0.68f, 0.75f, 0.84f, 1f);

        [Header("揭开")]
        [Tooltip("当前/相邻/已访问节点周围揭开的半径（世界单位）。")]
        [SerializeField] private float _revealRadius = 1.6f;
        [Tooltip("揭开边缘的柔化宽度（世界单位）。")]
        [SerializeField] private float _revealSoftness = 0.45f;
        [Tooltip("走过的边被揭开的半宽（世界单位）。")]
        [SerializeField] private float _edgeRevealWidth = 0.55f;
        [Tooltip("覆盖度每秒变化量；越小雾散得越慢。")]
        [SerializeField] private float _revealSpeed = 0.8f;

        [Header("渲染与遮罩")]
        [SerializeField] private int _renderQueue = 4000;
        [SerializeField] private int _textureWidth = 512;
        [SerializeField] private int _textureHeight = 328;

        private float _mapWidth = 25.46f;
        private float _mapLength = 16.26f;
        private float _mapCenterZ = -1.6f;

        private ExplorationGraph _graph;
        private ExplorationSystem _system;
        private ExpeditionCloudLayer _cloudLayer;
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
        /// <summary>覆盖度纹理上传次数（性能探针/日志用）。</summary>
        public int TextureUpdateCount { get; private set; }
        /// <summary>本帧脏 tile 覆盖的像素上限（探针用；实际扫描 ≤ 这个值）。</summary>
        public int DirtyScanPixels { get; private set; }
        public int CoverageWidth => _textureWidth;
        public int CoverageHeight => _textureHeight;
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

        private bool _debugRevealAll;
        private bool _initialized;

        /// <summary>只读视觉信息，供验收探针记录，不改变迷雾状态。</summary>
        public ExpeditionCloudLayer CloudVisual => _cloudLayer;

        /// <summary>由 ExpeditionPCGGenerator 在生成完节点/锚点后调用。</summary>
        public void Initialize(float mapWidth, float mapLength, float mapCenterZ,
                               ExplorationGraph graph, ExplorationSystem system)
        {
            _mapWidth = Mathf.Max(1f, mapWidth);
            _mapLength = Mathf.Max(1f, mapLength);
            _mapCenterZ = mapCenterZ;
            _graph = graph;
            _system = system;

            BuildVisual();
            Hook();
            CacheAnchors();

            string current = system != null && !string.IsNullOrEmpty(system.CurrentNodeId)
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

            if (!_initialized || _cloudLayer == null || !_cloudLayer.HasVisual) BuildVisual();
            else RefreshCloudHeight(); // 下车建筑在 BuildFogOfWar 后摆放，Start 再量一次实际最高点。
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
            if (_cloudLayer != null) _cloudLayer.Clear();
            DestroyResource(_fogTex);
            _fogTex = null;
        }

        private void Update() => StepCoverage(Time.unscaledDeltaTime, true);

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
                // 纹理上传节流到 ~30Hz：缓动本身是视觉过渡，没必要每帧上传 168KB。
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

        /// <summary>地图新增更高模型后调用；只在必要时重建视觉，不改覆盖度。</summary>
        public void RefreshCloudHeight()
        {
            if (_cloudLayer != null && _cloudLayer.RequiresHigherBase(transform)) BuildVisual();
        }

        // =====================================================================
        //  事件
        // =====================================================================
        private void Hook()
        {
            if (_system == null) return;
            _system.ExpeditionEntered -= OnExpeditionEntered;
            _system.ExpeditionEntered += OnExpeditionEntered;
            _system.NodeMoved -= OnNodeMoved;
            _system.NodeMoved += OnNodeMoved;
        }

        private void Unhook()
        {
            if (_system == null) return;
            _system.ExpeditionEntered -= OnExpeditionEntered;
            _system.NodeMoved -= OnNodeMoved;
        }

        private void OnExpeditionEntered(string nodeId)
        {
            ResetForExpedition(nodeId);
        }

        private void OnNodeMoved(string from, string to)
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
            else _dirty = true;
        }

        private void CacheAnchorsIfNeeded()
        {
            if (_anchors.Count > 0) return;
            CacheAnchors();
        }

        private void CacheAnchors()
        {
            _anchors.Clear();
            var all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;
                string name = t.name;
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
            for (int i = 0; i < _graph.Nodes.Count; i++)
            {
                var def = _graph.Nodes[i];
                if (def == null || string.IsNullOrEmpty(def.Id)) continue;
                Transform anchor;
                if (!_anchors.TryGetValue(def.Id, out anchor) || anchor == null) continue;

                bool clickable = _clickable.Contains(def.Id);
                bool visible = _visible.Contains(def.Id);

                if (_nodeColliders.TryGetValue(def.Id, out var col) && col != null) col.enabled = clickable;
                if (_nodeViews.TryGetValue(def.Id, out var view) && view != null) view.enabled = visible;
            }
        }

        // =====================================================================
        //  3D 云层与共享覆盖度纹理
        // =====================================================================
        private void BuildVisual()
        {
            if (_mapWidth <= 0.1f || _mapLength <= 0.1f) return;

            if (_fogTex == null || _fogTex.width != _textureWidth || _fogTex.height != _textureHeight)
            {
                DestroyResource(_fogTex);
                _fogTex = new Texture2D(_textureWidth, _textureHeight, TextureFormat.R8, false)
                {
                    name = "ExpeditionFogCoverage",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                _maskPixels = new byte[_textureWidth * _textureHeight];
                _coverage = new float[_maskPixels.Length];
                _targetCoverage = new byte[_maskPixels.Length];
                _dirtyCols = Mathf.CeilToInt(_textureWidth / (float)DirtyTile);
                _dirtyRows = Mathf.CeilToInt(_textureHeight / (float)DirtyTile);
                _dirtyTiles = new bool[_dirtyCols * _dirtyRows];
                BuildCloud();
            }

            if (_cloudLayer == null) _cloudLayer = new ExpeditionCloudLayer();
            _cloudLayer.Build(transform, _mapWidth, _mapLength, _mapCenterZ, _fogTex,
                _renderQueue, _fogColor, _fogShadow, _fogOpacity, _cloudArt);
            ApplyTexture();
            ResetDirtyTiles();
        }

        /// <summary>云纹只扰动揭雾边缘；可见体积来自 Blender 网格。</summary>
        private void BuildCloud()
        {
            _cloud = new float[_maskPixels.Length];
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
        //  目标覆盖（半径、胶囊、扰动及持久可见规则均保持原实现）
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
                RevealCircle(def.Position.x, def.Position.z);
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

        private void RevealCircle(float worldX, float worldZ)
        {
            Vector2 c = WorldToPixel(worldX, worldZ);
            float r = _revealRadius / _mapWidth * _textureWidth;
            float soft = _revealSoftness / _mapWidth * _textureWidth;
            int x0 = Mathf.FloorToInt(c.x - r - soft);
            int x1 = Mathf.CeilToInt(c.x + r + soft);
            int y0 = Mathf.FloorToInt(c.y - r - soft);
            int y1 = Mathf.CeilToInt(c.y + r + soft);

            for (int y = y0; y <= y1; y++)
            {
                if (y < 0 || y >= _textureHeight) continue;
                for (int x = x0; x <= x1; x++)
                {
                    if (x < 0 || x >= _textureWidth) continue;
                    int idx = y * _textureWidth + x;
                    float dx = x - c.x, dy = y - c.y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    d += ((_cloud[idx] - 0.5f) + (Hash01(x, y) - 0.5f) * 0.18f) * soft * 2.0f;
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

            Vector2 pa = WorldToPixel(a.Position.x, a.Position.z);
            Vector2 pb = WorldToPixel(b.Position.x, b.Position.z);
            float half = _edgeRevealWidth * 0.5f / _mapWidth * _textureWidth;
            float soft = _revealSoftness / _mapWidth * _textureWidth;

            Vector2 dir = pb - pa;
            float len = dir.magnitude;
            if (len < 0.001f) { RevealCircle(a.Position.x, a.Position.z); return; }
            Vector2 n = dir / len;

            int x0 = Mathf.FloorToInt(Mathf.Min(pa.x, pb.x) - half - soft);
            int x1 = Mathf.CeilToInt(Mathf.Max(pa.x, pb.x) + half + soft);
            int y0 = Mathf.FloorToInt(Mathf.Min(pa.y, pb.y) - half - soft);
            int y1 = Mathf.CeilToInt(Mathf.Max(pa.y, pb.y) + half + soft);

            for (int y = y0; y <= y1; y++)
            {
                if (y < 0 || y >= _textureHeight) continue;
                for (int x = x0; x <= x1; x++)
                {
                    if (x < 0 || x >= _textureWidth) continue;
                    int idx = y * _textureWidth + x;
                    Vector2 p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - pa, n) / len);
                    Vector2 q = pa + n * (t * len);
                    float d = (p - q).magnitude + ((_cloud[idx] - 0.5f) + (Hash01(x, y) - 0.5f) * 0.18f) * soft * 2.0f;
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
            if (_dirtyTiles == null) return;
            int x = idx % _textureWidth;
            int y = idx / _textureWidth;
            _dirtyTiles[(y / DirtyTile) * _dirtyCols + (x / DirtyTile)] = true;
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

        private static float Hash01(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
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
