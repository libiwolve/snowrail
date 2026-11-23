using UnityEngine;
namespace Snowrail.Map.Presentation
{
    /// <summary>Saved data provenance; passive scenery, no event or stop trigger.</summary>
    public sealed class PcgFrozenCascadeLayer : MonoBehaviour
    {
        public PcgFrozenCascadeProfile profile;
        public string terrainRevision;
    }
}
