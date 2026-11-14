using System;
using UnityEngine;

namespace Snowrail.ArtTools
{
    [Serializable]
    public sealed class RailWidthMeshPair
    {
        public string part;
        public Mesh original;
        public Mesh target;
    }

    [CreateAssetMenu(menuName = "Snowrail/美术/现役铁路宽度")]
    public sealed class RailWidthProfile : ScriptableObject
    {
        [Range(.4f, 1f)] public float widthScale = .7f;
        [Tooltip("基准轨距 0.68、路基宽 0.92、枕木宽 0.88；仅横向缩放，中心线和高度不变。")]
        public RailWidthMeshPair[] meshes = new RailWidthMeshPair[0];
    }
}
