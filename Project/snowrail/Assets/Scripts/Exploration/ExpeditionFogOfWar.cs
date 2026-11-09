// =============================================================================
//  ExpeditionFogOfWar.cs —— 外出探险的战争迷雾（表现层）
//
//  规则（用户 2026-11-09）：
//    · 棋子看得到「自己 + 相邻 1 格节点」周围的地图；
//    · 已经走过的地图（visvited 节点 + 走过的边）永久可见；
//    · 其余区域盖一层迷雾。
//
//  做法：
//    · 在地图上方平铺一张 RGBA 迷雾贴图（所有地图元素都是纸面 decal，y≈0.03；
//      迷雾 quad 在 y=0.12，能盖住树/POI/名牌/连线，但盖不住 0.28 高的棋子）；
//    · 每次移动只重画 mask（512×328），把可见节点画成软圆、走过的边画成胶囊；
//    · 迷雾区域 alpha 高，揭开区域 alpha=0；边缘 smoothstep。
//
//  ★ 不碰 Graph / PCG：只读 ExplorationGraph 的节点位置和邻接；
//    被迷雾盖住的节点同时禁用点击球，避免「看不见却能点」。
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
        [Range(0f, 1f)] [SerializeField] private float _fogOpacity = 1.0f;
        [SerializeField] private Color _fogColor = new Color(0.12f, 0.14f, 0.17f, 1f);
        [Tooltip("当前/相邻/已访问节点周围揭开的半径（世界单位）。")]
        [SerializeField] private float _revealRadius = 1.6f;
        [Tooltip("揭开边缘的柔化宽度（世界单位）。")]
        [SerializeField] private float _revealSoftness = 0.45f;
        [Tooltip("走过的边被揭开的半宽（世界单位）。")]
        [SerializeField] private float _edgeRevealWidth = 0.55f;
        [Tooltip("迷雾 quad 的 y：要高于所有纸面 decal（≈0.03），低于棋子（≈0.28）。")]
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
        private bool _initialized;

        private string _current;
        private readonly HashSet<string> _visited = new HashSet<string>();
        private readonly HashSet<string> _walkedEdges = new HashSet<string>();
        private readonly HashSet<string> _visible = new HashSet<string>();
        private readonly HashSet<string> _clickable = new HashSet<string>();
        private readonly Dictionary<string, Transform> _anchors = new Dictionary<string, Transform>();

        private bool _debugRevealAll;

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
            RefreshNow();
        }

        private void OnDestroy()
        {
            Unhook();
            if (_fogTex != null) Destroy(_fogTex);
            if (_fogMat != null) Destroy(_fogMat);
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
            RefreshNow();
        }

        private void ResetForExpedition(string nodeId)
        {
            _visited.Clear();
            _walkedEdges.Clear();
            _current = nodeId;
            if (!string.IsNullOrEmpty(nodeId)) _visited.Add(nodeId);

            CacheAnchorsIfNeeded();
            RefreshNow();
        }

        // =====================================================================
        //  可见集合 + 刷新
        // =====================================================================
        private void RefreshNow()
        {
            if (_graph == null) return;
            if (string.IsNullOrEmpty(_current)) _current = _graph.StartNodeId;
            if (string.IsNullOrEmpty(_current)) return;

            _visible.Clear();
            _clickable.Clear();

            // 已经走过的节点永久可见
            foreach (var id in _visited) _visible.Add(id);

            // 当前节点 + 相邻 1 格可见；只有这两类可点击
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
            UpdateTexture();
            UpdateNodeInteraction();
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
                // BP_N_<NodeId>_Top
                string id = name.Substring(5, name.Length - 5 - 4);
                if (!string.IsNullOrEmpty(id)) _anchors[id] = t;
            }
        }

        /// <summary>迷雾里的节点不可点；可见但不在相邻格的节点也不可点（避免「看得见却走不到」的无效点击）。</summary>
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
        //  贴图
        // =====================================================================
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
                BuildBasePixels();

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

        private void BuildBasePixels()
        {
            int w = _textureWidth, h = _textureHeight;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float n = Hash01(x, y) * 2f - 1f;
                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(_fogColor.r * 255f + n * 6f), 0, 255);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(_fogColor.g * 255f + n * 6f), 0, 255);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(_fogColor.b * 255f + n * 6f), 0, 255);
                    _pixels[y * w + x] = new Color32(r, g, b, 255);
                }
            }
        }

        private void UpdateTexture()
        {
            if (_fogTex == null || _pixels == null) return;
            int w = _textureWidth, h = _textureHeight;
            int fogMax = Mathf.RoundToInt(Mathf.Clamp01(_fogOpacity) * 255f);

            for (int i = 0; i < _pixels.Length; i++)
                _pixels[i].a = (byte)(_debugRevealAll ? 0 : fogMax);

            if (!_debugRevealAll)
            {
                // 可见节点周围揭开
                foreach (var id in _visible)
                {
                    ExplorationNodeDefinition def;
                    if (!_graph.TryGetNode(id, out def) || def == null) continue;
                    RevealCircle(def.Position.x, def.Position.z);
                }

                // 当前节点的分叉边 + 已经走过的边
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
                    float dx = x - c.x, dy = y - c.y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float cov = 1f - SmoothStep(r, r + soft, d);
                    if (cov <= 0f) continue;
                    RevealPixel(x, y, cov);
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
                    Vector2 p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - pa, n) / len);
                    Vector2 q = pa + n * (t * len);
                    float d = (p - q).magnitude;
                    float cov = 1f - SmoothStep(half, half + soft, d);
                    if (cov <= 0f) continue;
                    RevealPixel(x, y, cov);
                }
            }
        }

        private void RevealPixel(int x, int y, float coverage)
        {
            int idx = y * _textureWidth + x;
            int fogMax = Mathf.RoundToInt(Mathf.Clamp01(_fogOpacity) * 255f);
            int a = Mathf.Clamp(Mathf.RoundToInt(fogMax * (1f - coverage)), 0, 255);
            if (a < _pixels[idx].a) _pixels[idx].a = (byte)a;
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
            RefreshNow();
        }
    }
}
