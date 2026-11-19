using UnityEngine;

namespace Snowrail.Map.Presentation
{
    /// <summary>Persistent optional art layer. Regenerate explicitly after editing its recipe.</summary>
    public sealed class PcgLandmarkLayer : MonoBehaviour
    {
        public PcgLandmarkProfile profile;
        public string terrainRevision,curveHash;
    }
}
