using UnityEngine;

namespace Snowrail.Map.Presentation
{
    // Saved candidate provenance; does not enable trains or publish a new authoritative route.
    public sealed class PcgBranchExteriorLayer : MonoBehaviour
    {
        public PcgBranchPresentation configuration;
        public TextAsset generatedDelta;
        public string curveSha256,deltaSha256;
        public Vector2[] bridgeSpans;
        public string status="Proposed exterior; runtime routing and full world publication pending.";
    }
}
