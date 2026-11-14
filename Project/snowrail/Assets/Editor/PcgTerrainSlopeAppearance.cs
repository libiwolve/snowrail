using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    // Presentation only: neither terrain heights nor forest/climate data are changed.
    public static class PcgTerrainSlopeAppearance
    {
        public static Color Tint(Color snow,Vector3 position,Vector3 surfaceNormal,PcgTerrainSlopePalette palette)
        {
            float angle=Mathf.Acos(Mathf.Clamp01(surfaceNormal.normalized.y))*Mathf.Rad2Deg;
            float patch=(Mathf.PerlinNoise(position.x/palette.patchSize+31.7f,position.z/palette.patchSize+17.3f)*2-1)*palette.patchDegrees;
            float exposed=Mathf.SmoothStep(0,1,Mathf.InverseLerp(palette.rockStartDegrees+patch,palette.rockFullDegrees+patch,angle));
            return Color.Lerp(snow,palette.rock,exposed*palette.maximumRock);
        }
    }
}
