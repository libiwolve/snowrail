using UnityEngine;

namespace Snowrail.Map.Presentation
{
    /// <summary>Low-key scenery only; no automatic event, loot, stop or settlement is registered.</summary>
    public sealed class PcgHumanTraceLayer:MonoBehaviour
    {
        public PcgLandmarkProfile profile;
        public string terrainRevision,curveHash;
    }
}
