using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 把「有节点锚点的探险场景」接成可玩棋盘（当前由 ExpeditionDioramaBuilder 生成时挂上；
    /// 旧版 ExpeditionMap3D 已于 2026-11-17 移除）。节点位置读锚点 BP_N_&lt;id&gt;_Top，
    /// 图只负责拓扑（id/名字/邻居）；锚点加球碰撞体当点击目标，棋子是 ExplorerToken。
    /// </summary>
    [DefaultExecutionOrder(-8400)]
    [DisallowMultipleComponent]
    public sealed class ExpeditionMapPlayableInstaller : MonoBehaviour
    {
        [SerializeField] private ExplorationSystem _system;
        [SerializeField] private ExplorationGraph _graph;
        [Tooltip("Spawned only when the scene contains no pawn already.")]
        [SerializeField] private GameObject _pawnPrefab;
        [Tooltip("Pawn stands at the front rim of the node disc, clear of landmark geometry.")]
        [SerializeField] private Vector3 _pawnGroundOffset = new Vector3(0f, 0.28f, -1.0f);
        [SerializeField] private float _clickRadius = 1.3f;
        [SerializeField] private bool _enterExpeditionOnStart = true;

        private void Awake()
        {
            if (_system == null) _system = GetComponent<ExplorationSystem>();
            if (_graph == null) _graph = GetComponent<ExplorationGraph>();
            if (_graph == null) _graph = gameObject.AddComponent<ExplorationGraph>();
            if (_system == null) _system = gameObject.AddComponent<ExplorationSystem>();
            if (_system != null) _system.SetGraph(_graph);
        }

        private void Start()
        {
            var generator = GetComponent<ExpeditionPCGGenerator>();
            if (generator != null &&
                (generator.Plan == null || generator.Report == null || !generator.Report.Passed))
            {
                Debug.LogError("[ExpeditionMap] PCG 地图尚未通过生成校验，停止用旧默认图启动棋盘。", this);
                return;
            }
            if (_graph.Nodes.Count == 0)
            {
                if (generator != null)
                {
                    Debug.LogError("[ExpeditionMap] PCG 没有写入节点，停止启动棋盘。", this);
                    return;
                }
                _graph.BuildDefaultGraph();
            }
            InstallNodeInteraction();
            EnsurePawn();
            EnsureMainCamera();
            if (_enterExpeditionOnStart && _system != null)
                _system.EnterExpedition(Snowrail.Core.HexCoord.Zero);
        }

        /// <summary>
        /// For every graph node, find its landmark anchor in the model, adopt the
        /// anchor's world position as the node position, and make the anchor
        /// clickable. The art keeps its own colours (tint disabled); the pawn
        /// position communicates the current node instead.
        /// </summary>
        private void InstallNodeInteraction()
        {
            foreach (var node in _graph.Nodes)
            {
                if (node == null) continue;
                var anchor = FindAnchor(node.Id);
                if (anchor == null)
                {
                    Debug.LogWarning($"[ExpeditionMap] No landmark anchor found for node '{node.Id}'.", this);
                    continue;
                }
                _graph.TrySetNodePosition(node.Id, anchor.position);

                if (anchor.GetComponent<Collider>() == null)
                {
                    var sphere = anchor.gameObject.AddComponent<SphereCollider>();
                    // ★★ 关键坑（2026-10-16 定位）：SphereCollider.radius 是**局部**单位，会被
                    //    transform 的缩放再乘一遍。这个 FBX 的地标锚点 lossyScale = 100
                    //    （Blender → FBX 的单位换算），直接写 _clickRadius(1.3) 造出来的是
                    //    **世界半径 130** 的巨球 —— 大到把相机整个吞进去；而 PhysX 的射线
                    //    **从碰撞体内部出发时不报告命中**，于是 7 个节点的点击会全部静默失效
                    //    （没有报错、没有警告、没有日志，点上去毫无反应）。
                    //    所以这里把"想要的世界半径"换算回局部单位再写进去。
                    //
                    // ★ 2026-10-24（PCG）：节点是程序化生成的，最近的两颗可能只有 1.8；
                    //    点击球如果还是 1.3 就会大幅重叠，点在两颗之间时可能选中"更靠镜头"的那颗。
                    //    所以把半径再夹到「最近邻距离的 45%」，保证球不互相盖住。
                    float clickRadius = _clickRadius;
                    for (int i = 0; i < _graph.Nodes.Count; i++)
                    {
                        var other = _graph.Nodes[i];
                        if (other == null || other.Id == node.Id) continue;
                        float d = Vector3.Distance(node.Position, other.Position);
                        if (d > 0.01f) clickRadius = Mathf.Min(clickRadius, d * 0.45f);
                    }
                    clickRadius = Mathf.Max(0.35f, clickRadius);

                    float scale = MaxAbsComponent(anchor.lossyScale);
                    sphere.radius = clickRadius / Mathf.Max(scale, 0.0001f);
                    sphere.center = Vector3.zero;
                    Debug.Log($"[ExpeditionMap] 节点 '{node.Id}'：锚点 '{anchor.name}' 缩放 {scale:F2} → " +
                              $"点击球局部半径 {sphere.radius:F5}（世界半径 {sphere.radius * scale:F2}）。", this);
                }
                var view = anchor.GetComponent<ExplorationNodeView>();
                if (view == null) view = anchor.gameObject.AddComponent<ExplorationNodeView>();
                view.SetTintEnabled(false);
                view.Configure(node.Id, node.IsStart, node.IsGoal);
                var marker = transform.Find("[PCG Generated]/NodeMarkers/Marker_" + node.Id);
                if (marker != null) view.BindHoverMarker(marker);
            }
        }

        /// <summary>取三分量的最大绝对值 —— 用来把"世界半径"折算成局部半径。</summary>
        private static float MaxAbsComponent(Vector3 v)
            => Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));

        /// <summary>Landmark anchors are exported from Blender as BP_N_&lt;id&gt;_Top.</summary>
        private Transform FindAnchor(string nodeId)
        {
            string exact = "BP_N_" + nodeId + "_Top";
            string prefix = "BP_N_" + nodeId + "_";
            Transform fallback = null;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == exact) return t;
                if (fallback == null && t.name.StartsWith(prefix)) fallback = t;
            }
            return fallback;
        }

        private void EnsurePawn()
        {
            var existing = FindObjectOfType<ExplorationPawnView>();
            if (existing != null)
            {
                existing.GroundOffset = _pawnGroundOffset;
                return;
            }
            bool boardPawn = ExpeditionContextSlot.ActiveProfile?.walkEveryCell == true;
            var traveler = ExpeditionContextSlot.ActiveProfile?.travelerPrefab;
            GameObject pawn = boardPawn ? (traveler ? Instantiate(traveler) : ExpeditionTravelerPawn.Create()) :
                (_pawnPrefab != null ? Instantiate(_pawnPrefab) : CreateFallbackPawn());
            pawn.name = boardPawn ? "Explorer_Pawn" : "ExplorerCard_Pawn";
            var view = pawn.GetComponent<ExplorationPawnView>();
            if (view == null) view = pawn.AddComponent<ExplorationPawnView>();
            view.GroundOffset = boardPawn ? Vector3.up * .03f : _pawnGroundOffset;
        }

        /// <summary>Primitive stand-in used when the 3D card model is missing.</summary>
        private GameObject CreateFallbackPawn()
        {
            var pawn = new GameObject("FallbackCardRoot");
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "FallbackCardVisual";
            visual.transform.SetParent(pawn.transform, false);
            visual.transform.localScale = new Vector3(0.75f, 1.0f, 0.08f);
            visual.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            // Real card prefabs use a foot pivot. Give the fallback the same contract.
            var renderer = visual.GetComponent<Renderer>();
            visual.transform.localPosition = Vector3.up * (pawn.transform.position.y - renderer.bounds.min.y);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            renderer.sharedMaterial = new Material(shader) { color = new Color(0.85f, 0.3f, 0.25f) };
            return pawn;
        }

        /// <summary>OnMouse* events are only raised for the MainCamera-tagged camera.</summary>
        private void EnsureMainCamera()
        {
            if (Camera.main != null) return;
            foreach (var cam in FindObjectsOfType<Camera>())
            {
                cam.gameObject.tag = "MainCamera";
                return;
            }
        }
    }
}
