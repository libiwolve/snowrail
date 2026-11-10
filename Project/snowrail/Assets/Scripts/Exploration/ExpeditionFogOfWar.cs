// =============================================================================
//  ExpeditionFogOfWar.cs —— 外出探险的「雪白战争迷雾」（表现层）
//
//  规则（用户 2026-11-09）：
//    · 棋子看得到「自己 + 相邻 1 格节点」周围的地图；
//    · 已经走过的地图（visited 节点 + 走过的边）永久可见；
//    · 其余区域盖一层雪白色迷雾。
//
//  视觉：
//    · 迷雾不是在物件上逐个隐藏，而是在所有纸面 decal 之上平铺一张 RGBA quad
//      （y=0.12，高于 decal≈0.03、低于棋子≈0.28），一次盖住树/POI/名牌/连线；
//    · 迷雾颜色 = 雪白 × 云纹明暗；云纹由多八度 Perlin 域扭曲生成（也可从
//      Resources/Exploration/FogMist.bytes 读取美术云图，读不到则程序化）；
//    · 揭开区不是硬圆：目标覆盖图按「距离 + 云纹扰动」画软圆/胶囊，边缘呈雾气状；
//    · 移动时 Coverage 每帧向目标缓动（0.8/s），云薄处散得快、云厚处慢，
//      于是旧区域像雾一样慢慢合拢、新区域慢慢散开。
//
//  ★ 迷雾不写 GameState：每次 ExpeditionEntered 从起点重新开始。
//  ★ 迷雾内节点同时禁用 Collider/ExplorationNodeView，避免「看不见却能点」。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Exploration
{
    [DisallowMultipleComponent]
    public sealed class ExpeditionFogOfWar : MonoBehaviour
    {
        [Header("迷雾外观")]
        [Range(0f, 1f)] [SerializeField] private float _fogOpacity = 1f;
        [SerializeField] private Color _fogColor = new Color(0.97f, 0.98f, 1f, 1f);
        [Tooltip("云薄处的冷灰阴影，避免整片死白。")]
        [SerializeField] private Color _fogShadow = new Color(0.68f, 0.75f, 0.84f, 1f);
        [Tooltip("云薄处的最低不透明度（1=完全不透，0.95=留 5% 地图）。")]
        [Range(0.5f, 1f)] [SerializeField] private float _fogDensityMin = 0.98f;

        [Header("揭开")]
        [Tooltip("当前/相邻/已访问节点周围揭开的半径（世界单位）。")]
        [SerializeField] private float _revealRadius = 1.6f;
        [Tooltip("揭开边缘的柔化宽度（世界单位）。")]
        [SerializeField] private float _revealSoftness = 0.45f;
        [Tooltip("走过的边被揭开的半宽（世界单位）。")]
        [SerializeField] private float _edgeRevealWidth = 0.55f;
        [Tooltip("覆盖度每秒变化量；越小雾散得越慢。")]
        [SerializeField] private float _revealSpeed = 0.8f;

        [Header("渲染")]
        [Tooltip("迷雾 quad 的 y：高于所有纸面 decal（≈0.03），低于棋子（≈0.28）。")]
        [SerializeField] private float _fogY = 0.12f;
        [SerializeField] private int _renderQueue = 4000;
        [SerializeField] private int _textureWidth = 512;
        [SerializeField] private int _textureHeight = 328;

        private float _mapWidth = 25.46f;
        private float _mapLength = 16.26f;
        private float _mapCenterZ = -1.6f;

        private ExplorationGraph _graph;
        private ExplorationSystem _system;
        private GameObject _fogGo;
        private Texture2D _fogTex;
        private Material _fogMat;
        private Color32[] _pixels;
        private float[] _cloud;
        private float[] _coverage;
        private byte[] _targetCoverage;
        private bool _dirty;

        private string _current;
        private readonly HashSet<string> _visited = new HashSet<string>();
        private readonly HashSet<string> _walkedEdges = new HashSet<string>();
        private readonly HashSet<string> _visible = new HashSet<string>();
        private readonly HashSet<string> _clickable = new HashSet<string>();
        private readonly Dictionary<string, Transform> _anchors = new Dictionary<string, Transform>();

        private bool _debugRevealAll;
        private bool _initialized;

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

            if (!_initialized) BuildVisual();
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
            if (_fogTex != null) Destroy(_fogTex);
            if (_fogMat != null) Destroy(_fogMat);
        }

        private void Update()
        {
            if (!_dirty || _coverage == null || _targetCoverage == null) return;

            float step = _revealSpeed * Time.unscaledDeltaTime;
            bool changed = false;
            for (int i = 0; i < _coverage.Length; i++)
            {
                float target = _targetCoverage[i] / 255f;
                float diff = target - _coverage[i];
                if (Mathf.Abs(diff) < 0.002f)
                {
                    _coverage[i] = target;
                    continue;
                }
                // 云薄处散得快，云厚处慢 —— 看起来像雾气一层层退开
                float speed = step * (0.55f + 0.9f * _cloud[i]);
                _coverage[i] = Mathf.MoveTowards(_coverage[i], target, speed);
                changed = true;
            }

            if (changed)
            {
                ApplyTexture();
            }
            else
            {
                _dirty = false;
                ApplyTexture();   // 最后再落一次精确值
            }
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
            RefreshNow(false);   // 移动时让雾缓慢散开/合拢
        }

        private void ResetForExpedition(string nodeId)
        {
            _visited.Clear();
            _walkedEdges.Clear();
            _current = nodeId;
            if (!string.IsNullOrEmpty(nodeId)) _visited.Add(nodeId);

            CacheAnchorsIfNeeded();
            RefreshNow(true);    // 进场/重置直接显示当前视野，不要从全黑雾开场
        }

        // =====================================================================
        //  可见集合 + 刷新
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
            }
            else
            {
                _dirty = true;
            }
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
                if (!string.IsNullOrEmpty(id)) _anchors[id] = t;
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

                var col = anchor.GetComponent<Collider>();
                if (col != null) col.enabled = clickable;

                var view = anchor.GetComponent<ExplorationNodeView>();
                if (view != null) view.enabled = visible;
            }
        }

        // =====================================================================
        //  目标覆盖 / 贴图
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

        private void BuildVisual()
        {
            if (_mapWidth <= 0.1f || _mapLength <= 0.1f) return;

            if (_fogGo == null)
            {
                _fogGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _fogGo.name = "FogOfWar_Overlay";
                _fogGo.transform.SetParent(transform, false);
                var col = _fogGo.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }

                _fogTex = new Texture2D(_textureWidth, _textureHeight, TextureFormat.RGBA32, false);
                _fogTex.name = "ExpeditionFogMask";
                _fogTex.filterMode = FilterMode.Bilinear;
                _fogTex.wrapMode = TextureWrapMode.Clamp;

                _pixels = new Color32[_textureWidth * _textureHeight];
                _coverage = new float[_pixels.Length];
                _targetCoverage = new byte[_pixels.Length];
                BuildCloud();

                _fogMat = CreateFogMaterial();
                var mr = _fogGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _fogMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            _fogGo.transform.localPosition = new Vector3(0f, _fogY, _mapCenterZ);
            _fogGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _fogGo.transform.localScale = new Vector3(_mapWidth, _mapLength, 1f);
        }

        private Material CreateFogMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");
            var mat = new Material(shader) { name = "PCG_FogOfWar" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _fogTex);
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
            mat.renderQueue = _renderQueue;
            return mat;
        }

        /// <summary>
        /// 云纹：优先读 Resources/Exploration/FogMist.bytes（美术云图），否则程序化 fbm。
        /// </summary>
        private void BuildCloud()
        {
            _cloud = new float[_pixels.Length];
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
                    Destroy(tex);
                    return;
                }
                Destroy(tex);
            }

            for (int y = 0; y < _textureHeight; y++)
            {
                float v = (y + 0.5f) / _textureHeight;
                for (int x = 0; x < _textureWidth; x++)
                {
                    float u = (x + 0.5f) / _textureWidth;
                    // 域扭曲的多八度 Perlin：大团云 + 中频絮状 + 高频细丝
                    float wx = u * 4.6f + Mathf.PerlinNoise(u * 2.1f + 11.3f, v * 2.1f + 7.7f) * 0.85f;
                    float wy = v * 3.6f + Mathf.PerlinNoise(u * 2.1f + 3.1f, v * 2.1f + 9.2f) * 0.75f;
                    float big = Mathf.PerlinNoise(wx, wy);
                    float mid = Mathf.PerlinNoise(u * 8.5f + 4.0f, v * 8.5f + 8.0f);
                    float fine = Mathf.PerlinNoise(u * 21.0f + 2.0f, v * 21.0f + 6.0f);
                    float n = big * 0.55f + mid * 0.30f + fine * 0.15f;
                    n = Mathf.Clamp01((n - 0.38f) / 0.32f);
                    _cloud[y * _textureWidth + x] = n;
                }
            }
        }

        private void ApplyTexture()
        {
            if (_fogTex == null || _cloud == null || _pixels == null) return;
            int w = _textureWidth;
            for (int i = 0; i < _pixels.Length; i++)
            {
                float c = _cloud[i];
                float cov = _coverage[i];
                Color col = Color.Lerp(_fogShadow, _fogColor, c);
                float density = Mathf.Lerp(_fogDensityMin, 1f, c);
                float a = _fogOpacity * density * (1f - cov);
                // 极轻的颗粒，避免大块纯色
                float grain = (Hash01(i % w, i / w) - 0.5f) * 4f;
                byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(col.r * 255f + grain), 0, 255);
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(col.g * 255f + grain), 0, 255);
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(col.b * 255f + grain), 0, 255);
                byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                _pixels[i] = new Color32(r, g, b, alpha);
            }
            _fogTex.SetPixels32(_pixels);
            _fogTex.Apply(false, false);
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
                    // 云纹扰动边缘：不是完美圆，而是絮状雾气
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
            if (v > _targetCoverage[idx]) _targetCoverage[idx] = (byte)v;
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

        // =====================================================================
        //  调试
        // =====================================================================
        /// <summary>给批处理出图用：true = 雾全部揭开（看整张地图）；false = 恢复迷雾。</summary>
        public void SetDebugRevealAll(bool revealAll)
        {
            _debugRevealAll = revealAll;
            RefreshNow(true);
        }
    }
}
