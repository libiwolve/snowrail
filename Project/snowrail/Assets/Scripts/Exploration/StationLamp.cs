using UnityEngine;
namespace Snowrail.Exploration
{
    // Marks an authored station prop. Placement belongs to ExpeditionStationProfile;
    // illumination (including dawn and the bulb) belongs to ExpeditionLighting.
    [DisallowMultipleComponent]
    public sealed class StationLamp : MonoBehaviour
    {
        public string LocationId;
        bool lit;
        float litAt = float.NegativeInfinity;
        public bool Lit
        {
            get => lit;
            set { if (value && !lit) litAt = Time.unscaledTime; lit = value; }
        }
        public float RevealPulse => lit && Guide && Guide.RevealSeconds > 0
            ? Mathf.Max(0, 1 - (Time.unscaledTime - litAt) / Guide.RevealSeconds) : 0;
        public bool OptionalUnvisited { get; set; }
        public StreetLampGuideSettings Guide { get; set; }
    }
}
