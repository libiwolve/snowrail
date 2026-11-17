using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    /// <summary>Scene bindings for proposed exteriors; this does not publish new logical settlements.</summary>
    public sealed class PcgSettlementExteriorLayer : MonoBehaviour
    {
        public string revision;
        public SettlementGenerationRequest[] requests;
        public PcgSiteAppearance[] appearances;
        [Tooltip("当前仅为沙盘外观选址，尚未写入权威聚居数据。")]
        public bool proposed = true;
    }
}
