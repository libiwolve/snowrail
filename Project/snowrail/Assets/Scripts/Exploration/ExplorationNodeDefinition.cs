using System;
using UnityEngine;

namespace Snowrail.Exploration
{
    [Serializable]
    public sealed class ExplorationNodeDefinition
    {
        public string Id;
        public string DisplayName;
        public Vector3 Position;
        public bool IsStart;
        public bool IsGoal;
        public string[] Neighbours;

        public ExplorationNodeDefinition(string id, string displayName, Vector3 position, bool isStart, bool isGoal, params string[] neighbours)
        {
            Id = id;
            DisplayName = displayName;
            Position = position;
            IsStart = isStart;
            IsGoal = isGoal;
            Neighbours = neighbours ?? Array.Empty<string>();
        }
    }
}
