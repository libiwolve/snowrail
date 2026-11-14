using UnityEngine;

namespace Snowrail.Map.Presentation
{
    public sealed class PcgRailEngineeringLayer : MonoBehaviour
    {
        public PcgRailEngineeringProfile profile;
        public string terrainRevision,curveHash,engineeringFileHash;
        [TextArea] public string coverageStatus;
    }
}
