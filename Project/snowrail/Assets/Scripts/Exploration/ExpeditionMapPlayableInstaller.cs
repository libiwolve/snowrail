using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>
    /// Turns the ExpeditionMap3D art scene into a playable board at runtime.
    /// Node positions are read from the Blender landmark anchors (BP_N_&lt;id&gt;_Top)
    /// so the FBX model is the single source of truth for layout; the graph only
    /// owns topology (ids, names, neighbours). Click targets are sphere colliders
    /// added to the landmark anchors, and the pawn is the 3D explorer card.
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
            if (_graph.Nodes.Count == 0) _graph.BuildDefaultGraph();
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
                    sphere.radius = _clickRadius;
                    sphere.center = Vector3.zero;
                }
                var view = anchor.GetComponent<ExplorationNodeView>();
                if (view == null) view = anchor.gameObject.AddComponent<ExplorationNodeView>();
                view.SetTintEnabled(false);
                view.Configure(node.Id, node.IsStart, node.IsGoal);
            }
        }

        /// <summary>Landmark anchors are exported from Blender as BP_N_&lt;id&gt;_Top.</summary>
        private Transform FindAnchor(string nodeId)
        {
            string exact = "BP_N_" + nodeId + "_Top";
            string prefix = "BP_N_" + nodeId + "_";
            Transform fallback = null;
            foreach (var t in FindObjectsOfType<Transform>())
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
            GameObject pawn = _pawnPrefab != null ? Instantiate(_pawnPrefab) : CreateFallbackPawn();
            pawn.name = "ExplorerCard_Pawn";
            var view = pawn.GetComponent<ExplorationPawnView>();
            if (view == null) view = pawn.AddComponent<ExplorationPawnView>();
            view.GroundOffset = _pawnGroundOffset;
        }

        /// <summary>Primitive stand-in used when the 3D card model is missing.</summary>
        private GameObject CreateFallbackPawn()
        {
            var pawn = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pawn.transform.localScale = new Vector3(0.75f, 1.0f, 0.08f);
            pawn.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            pawn.GetComponent<Renderer>().sharedMaterial = new Material(shader) { color = new Color(0.85f, 0.3f, 0.25f) };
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
