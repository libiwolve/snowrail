using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>Small serializable node graph used by the P0 board. It intentionally owns no global state.</summary>
    public sealed class ExplorationGraph : MonoBehaviour
    {
        [SerializeField] private List<ExplorationNodeDefinition> _nodes = new List<ExplorationNodeDefinition>();
        private readonly Dictionary<string, ExplorationNodeDefinition> _lookup = new Dictionary<string, ExplorationNodeDefinition>();

        public IReadOnlyList<ExplorationNodeDefinition> Nodes => _nodes;
        public string StartNodeId { get; private set; }
        string boardingNodeId;
        public string BoardingNodeId => string.IsNullOrEmpty(boardingNodeId) ? StartNodeId : boardingNodeId;
        public bool EventAtSpawn { get; private set; }
        public void ConfigureStation(string boarding, bool eventAtSpawn)
        {
            if (!TryGetNode(boarding, out _)) throw new System.ArgumentException("登车点不在当前地图中。");
            boardingNodeId = boarding;
            EventAtSpawn = eventAtSpawn;
        }

        public void BuildDefaultGraph()
        {
            boardingNodeId = null; EventAtSpawn = false;
            _nodes.Clear();
            // Vertical scroll layout (Slay-the-Spire style) matching the Blender
            // expedition map art (Art/ExpeditionMap.blend): start at the bottom,
            // summit near the top; Blender (x, y) maps to Unity (x, 0, y).
            _nodes.Add(new ExplorationNodeDefinition("start", "Start", new Vector3(-0.3f, 0f, -7.0f), true, false, "snowfield", "lake"));
            _nodes.Add(new ExplorationNodeDefinition("snowfield", "Snowfield", new Vector3(-2.7f, 0f, -4.3f), false, false, "start", "forest", "lake"));
            _nodes.Add(new ExplorationNodeDefinition("forest", "Forest", new Vector3(-1.9f, 0f, -0.9f), false, false, "snowfield", "summit", "ruins"));
            _nodes.Add(new ExplorationNodeDefinition("summit", "Summit", new Vector3(-0.6f, 0f, 3.3f), false, true, "forest", "ruins"));
            _nodes.Add(new ExplorationNodeDefinition("lake", "Ice Lake", new Vector3(2.5f, 0f, -3.6f), false, false, "start", "snowfield", "ruins"));
            // Keep the graph undirected for the walk-only prototype. Outpost
            // must be reachable from Ruins in both directions, otherwise the
            // line is rendered but clicking it from Ruins is rejected.
            _nodes.Add(new ExplorationNodeDefinition("ruins", "Ruins", new Vector3(2.3f, 0f, -0.1f), false, false, "lake", "forest", "summit", "outpost"));
            _nodes.Add(new ExplorationNodeDefinition("outpost", "Outpost", new Vector3(2.8f, 0f, 3.8f), false, false, "ruins"));
            RebuildLookup();
        }

        /// <summary>
        /// 让 PCG 生成器把算好的节点注入进来（替换掉手写的 BuildDefaultGraph 布局）。
        /// 只换数据、不动查找表，调用后内部会自动 RebuildLookup。
        /// </summary>
        public void SetNodes(List<ExplorationNodeDefinition> nodes)
        {
            boardingNodeId = null; EventAtSpawn = false;
            _nodes.Clear();
            if (nodes != null)
                foreach (var n in nodes)
                    if (n != null) _nodes.Add(n);
            RebuildLookup();
        }

        public void RebuildLookup()
        {
            _lookup.Clear();
            StartNodeId = string.Empty;
            if (_nodes == null) return;
            foreach (var node in _nodes)
            {
                if (node == null || string.IsNullOrEmpty(node.Id)) continue;
                _lookup[node.Id] = node;
                if (node.IsStart) StartNodeId = node.Id;
            }
        }

        public bool TryGetNode(string id, out ExplorationNodeDefinition node)
        {
            // Assign the out parameter before the short-circuit expression so this
            // method also compiles with Unity's C# definite-assignment analysis.
            node = null;
            if (_lookup.Count != _nodes.Count) RebuildLookup();
            return !string.IsNullOrEmpty(id) && _lookup.TryGetValue(id, out node);
        }

        public bool IsAdjacent(string fromId, string toId)
        {
            if (!TryGetNode(fromId, out var from) || string.IsNullOrEmpty(toId)) return false;
            if (from.Neighbours == null) return false;
            for (int i = 0; i < from.Neighbours.Length; i++)
                if (from.Neighbours[i] == toId) return true;
            return false;
        }

        /// <summary>
        /// Lets scene installers adopt real landmark transforms as node positions,
        /// so the art model stays the single source of truth for layout.
        /// </summary>
        public bool TrySetNodePosition(string id, Vector3 position)
        {
            if (!TryGetNode(id, out var node) || node == null) return false;
            node.Position = position;
            return true;
        }
    }
}
