using UnityEngine;
namespace Snowrail.Exploration
{
    // Marks an authored station prop. Placement belongs to ExpeditionStationProfile;
    // illumination (including dawn and the bulb) belongs to ExpeditionLighting.
    [DisallowMultipleComponent]
    public sealed class StationLamp : MonoBehaviour
    {
        public string LocationId;
        public bool Lit { get; set; }
        public bool OptionalUnvisited { get; set; }
        public StreetLampGuideSettings Guide { get; set; }
    }
}
