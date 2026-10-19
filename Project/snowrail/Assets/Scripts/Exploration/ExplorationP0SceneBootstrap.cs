using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>Builds the no-art P0 board from Unity primitives when the scene starts.</summary>
    [DefaultExecutionOrder(-8400)]
    [DisallowMultipleComponent]
    public sealed class ExplorationP0SceneBootstrap : MonoBehaviour
    {
        [SerializeField] private ExplorationSystem _system;
        [SerializeField] private ExplorationGraph _graph;
        [SerializeField] private bool _buildOnStart = true;
        [SerializeField] private bool _enterExpeditionOnStart = true;
        [SerializeField] private Material _boardMaterial;
        [SerializeField] private Material _routeMaterial;
        [SerializeField] private Material _pawnMaterial;
        [SerializeField] private Material _nodeMaterial;
        [SerializeField] private Material _ringMaterial;
        [Header("Optional P0 presentation prefabs")]
        [Tooltip("When assigned, this prefab is instantiated for every exploration node. The primitive sphere is used as a fallback.")]
        [SerializeField] private GameObject _nodePrefab;
        [Tooltip("When assigned, this prefab is instantiated for the player pawn. The primitive cube is used as a fallback.")]
        [SerializeField] private GameObject _pawnPrefab;
        private readonly Dictionary<string, Transform> _nodeViews = new Dictionary<string, Transform>();

        private void Awake()
        {
            if (_system == null) _system = GetComponent<ExplorationSystem>();
            if (_graph == null) _graph = GetComponent<ExplorationGraph>();
            if (_graph == null) _graph = gameObject.AddComponent<ExplorationGraph>();
            if (_system != null) _system.SetGraph(_graph);
        }

        private void Start()
        {
            if (_buildOnStart) BuildBoard();
            if (_enterExpeditionOnStart && _system != null) _system.EnterExpedition(Snowrail.Core.HexCoord.Zero);
        }

        [ContextMenu("Build P0 Board")]
        public void BuildBoard()
        {
            if (_graph.Nodes.Count == 0) _graph.BuildDefaultGraph();
            CreateMaterials();
            CreateBoard();
            CreateNodesAndRoutes();
            CreatePawn();
            EnsureCameraAndLight();
        }

        private void CreateMaterials()
        {
            if (_boardMaterial == null) _boardMaterial = MakeMaterial(new Color(0.08f, 0.13f, 0.2f));
            if (_routeMaterial == null) _routeMaterial = MakeMaterial(new Color(0.35f, 0.55f, 0.7f), 1.6f);
            if (_pawnMaterial == null) _pawnMaterial = MakeMaterial(new Color(0.85f, 0.3f, 0.25f), 0.35f);
            // Node color is driven per-instance by ExplorationNodeView; white base
            // keeps that tint faithful, and a low emission makes the discs read as
            // glowing markers like the reference schematic.
            if (_nodeMaterial == null) _nodeMaterial = MakeMaterial(Color.white, 0.35f);
            if (_ringMaterial == null) _ringMaterial = MakeMaterial(Color.white, 1.2f);
        }

        private Material MakeMaterial(Color color, float emissionIntensity = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { color = color };
            if (emissionIntensity > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emissionIntensity);
            }
            return material;
        }

        private void CreateBoard()
        {
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "P0_SandboxBoard";
            board.transform.SetParent(transform, false);
            // Sized for the vertical scroll layout (nodes span x -3.4..3.5,
            // z -7.7..4.5 including disc radius), like a Slay-the-Spire map page.
            board.transform.localPosition = new Vector3(0f, -0.4f, -1.6f);
            board.transform.localScale = new Vector3(11f, 0.5f, 15f);
            board.GetComponent<Renderer>().sharedMaterial = _boardMaterial;
        }

        private void CreateNodesAndRoutes()
        {
            foreach (var node in _graph.Nodes)
            {
                if (node == null) continue;
                var nodeObject = CreateNodeObject();
                nodeObject.name = "Node_" + node.Id;
                nodeObject.transform.SetParent(transform, false);
                nodeObject.transform.localPosition = node.Position;
                // Primitive fallback renders as a flat glowing disc like the
                // reference schematic; prefabs keep their authored proportions.
                if (_nodePrefab == null)
                    nodeObject.transform.localScale = new Vector3(1.3f, 0.18f, 1.3f);
                var renderer = nodeObject.GetComponent<Renderer>();
                if (renderer != null) renderer.sharedMaterial = _nodeMaterial;
                if (nodeObject.GetComponent<Collider>() == null) nodeObject.AddComponent<SphereCollider>();
                var view = nodeObject.GetComponent<ExplorationNodeView>();
                if (view == null) view = nodeObject.AddComponent<ExplorationNodeView>();
                view.Configure(node.Id, node.IsStart, node.IsGoal);
                _nodeViews[node.Id] = nodeObject.transform;
                CreateRimRing(node);
                CreateLabel(node);
            }

            var created = new HashSet<string>();
            int routeIndex = 0;
            foreach (var node in _graph.Nodes)
            {
                if (node == null || node.Neighbours == null) continue;
                foreach (var neighbour in node.Neighbours)
                {
                    string key = string.CompareOrdinal(node.Id, neighbour) < 0 ? node.Id + ":" + neighbour : neighbour + ":" + node.Id;
                    if (!created.Add(key) || !_nodeViews.ContainsKey(neighbour)) continue;
                    CreateRoute(_nodeViews[node.Id].position, _nodeViews[neighbour].position, routeIndex++);
                }
            }
        }

        private void CreateRimRing(ExplorationNodeDefinition node)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Ring_" + node.Id;
            ring.transform.SetParent(transform, false);
            // Slightly wider than the node disc and poking just above its top face,
            // so the raised annulus reads as the white border from the schematic.
            ring.transform.localPosition = node.Position + Vector3.up * 0.09f;
            ring.transform.localScale = new Vector3(1.45f, 0.1f, 1.45f);
            ring.GetComponent<Renderer>().sharedMaterial = _ringMaterial;
            var collider = ring.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
        }

        private void CreateLabel(ExplorationNodeDefinition node)
        {
            var label = new GameObject("Label_" + node.Id);
            // Parent to the bootstrap root: node discs use non-uniform scale, which
            // would distort child text. Labels sit below the node like the schematic.
            label.transform.SetParent(transform, false);
            label.transform.localPosition = node.Position + new Vector3(0f, 0.12f, -1.2f);
            label.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            var text = label.AddComponent<TextMesh>();
            text.text = node.DisplayName;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 0.22f;
            text.fontSize = 48;
            text.color = Color.white;
        }

        // Route bend directions mirror the Blender map curves (alternating arcs).
        private static readonly float[] RouteBends = { 0.9f, -1.0f, 0.7f, -0.8f, 0.8f, -0.9f, 0.9f, -0.7f, 0.8f };

        /// <summary>
        /// Routes are curved arcs (quadratic bezier sampled into short cylinder
        /// segments), matching the hand-drawn curves of the Blender expedition map.
        /// </summary>
        private void CreateRoute(Vector3 a, Vector3 b, int routeIndex)
        {
            Vector3 delta = b - a;
            Vector3 dir = delta.normalized;
            const float trim = 1.55f; // stop at the disc rim instead of the center
            Vector3 p0 = a + dir * trim;
            Vector3 p1 = b - dir * trim;
            float bend = RouteBends[routeIndex % RouteBends.Length] * Mathf.Min(1f, delta.magnitude / 6f);
            Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
            Vector3 ctrl = (p0 + p1) * 0.5f + perp * bend;

            const int segments = 12;
            Vector3 prev = p0;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                float u = 1f - t;
                Vector3 pt = u * u * p0 + 2f * u * t * ctrl + t * t * p1;
                CreateRouteSegment(prev, pt);
                prev = pt;
            }
        }

        private void CreateRouteSegment(Vector3 a, Vector3 b)
        {
            var route = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            route.name = "Route";
            route.transform.SetParent(transform, false);
            Vector3 delta = b - a;
            route.transform.position = (a + b) * 0.5f + Vector3.down * 0.08f;
            route.transform.up = delta.normalized;
            route.transform.localScale = new Vector3(0.16f, delta.magnitude * 0.5f, 0.16f);
            route.GetComponent<Renderer>().sharedMaterial = _routeMaterial;
            var collider = route.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
        }

        private void CreatePawn()
        {
            var pawn = CreatePawnObject();
            pawn.name = "CharacterCard_P0";
            pawn.transform.SetParent(transform, false);
            // Primitive fallback is an upright character card like the schematic:
            // leaning back slightly so its face tips up toward the camera. Prefabs
            // keep their authored scale and rotation.
            if (_pawnPrefab == null)
            {
                pawn.transform.localScale = new Vector3(0.75f, 1.0f, 0.08f);
                pawn.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            }
            var renderer = pawn.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = _pawnMaterial;
            if (pawn.GetComponent<ExplorationPawnView>() == null)
                pawn.AddComponent<ExplorationPawnView>();
            var label = new GameObject("CharacterName");
            label.transform.SetParent(pawn.transform, false);
            // On the card face, facing the camera side.
            label.transform.localPosition = new Vector3(0f, 0.05f, -0.6f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var text = label.AddComponent<TextMesh>();
            text.text = "Explorer";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 0.18f;
            text.fontSize = 48;
            text.color = Color.white;
        }

        private GameObject CreateNodeObject()
        {
            if (_nodePrefab != null)
                return Instantiate(_nodePrefab, transform, false);
            // Flat disc instead of a sphere to match the schematic look.
            return GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        }

        private GameObject CreatePawnObject()
        {
            if (_pawnPrefab != null)
                return Instantiate(_pawnPrefab, transform, false);
            return GameObject.CreatePrimitive(PrimitiveType.Cube);
        }

        private void EnsureCameraAndLight()
        {
            if (Camera.main == null)
            {
                var cameraObject = new GameObject("ExplorationCamera", typeof(Camera));
                cameraObject.tag = "MainCamera";
                // Vertical board: steep top-down angle focused on the board center
                // (z ≈ -1.6) so the whole scroll reads bottom-to-top.
                cameraObject.transform.position = new Vector3(0f, 17f, -13.5f);
                cameraObject.transform.rotation = Quaternion.Euler(55f, 0f, 0f);
                cameraObject.GetComponent<Camera>().orthographic = true;
                cameraObject.GetComponent<Camera>().orthographicSize = 8f;
            }
            if (FindObjectOfType<Light>() == null)
            {
                var lightObject = new GameObject("ExplorationSun", typeof(Light));
                var light = lightObject.GetComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.2f;
                lightObject.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            }
        }
    }
}
