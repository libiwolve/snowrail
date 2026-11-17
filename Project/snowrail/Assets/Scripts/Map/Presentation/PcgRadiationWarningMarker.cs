using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Presentation
{
    /// <summary>Old physical warning; does not reveal the map, block movement or trigger an event.</summary>
    public sealed class PcgRadiationWarningMarker : MonoBehaviour
    {
        public PcgLocalRadiationProfile source;
    }
}
