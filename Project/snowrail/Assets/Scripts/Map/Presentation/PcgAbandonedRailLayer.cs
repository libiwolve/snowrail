using UnityEngine;

namespace Snowrail.Map.Presentation
{
    /// <summary>Saved exterior binding. Does not register a train route or change train movement.</summary>
    public sealed class PcgAbandonedRailLayer : MonoBehaviour
    {
        public PcgAbandonedRailProfile profile;
        public string routeSha256;
    }
}
