using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [Serializable]
    public struct ArtRidge
    {
        public Vector2 center;
        public Vector2 radius;
        public float height;
        public float angle;
    }

    /// <summary>Art study inputs only. Never an authoritative terrain, settlement or railway source.</summary>
    [CreateAssetMenu(menuName = "Snowrail/沙盘表现/长途尺度美术预览")]
    public sealed class JourneyArtProfile : ScriptableObject
    {
        public int seed = 17031;
        public bool hexSteps;
        [Min(.1f)] public float heightStep = 1.2f;
        public JourneyDressingProfile dressing;
        public Vector2 worldSize = new Vector2(3000, 1440);
        [Min(10)] public float chunkSize = 120;
        [Min(1)] public float terrainStep = 8;
        [Min(1)] public float treeSpacing = 8;
        [Min(.1f)] public float treeHeight = 4.6f;
        [Tooltip("Only a review speed in scene units/second; not the final train speed.")]
        [Min(.1f)] public float surveySpeed = 8;
        public Vector2[] surveyAnchors;
        public ArtRidge[] ridges;

        public float Height(float x, float z)
        {
            float height = 2 + 4 * Mathf.PerlinNoise(x * .003f + seed * .01f, z * .003f + 19);
            if (ridges != null)
                foreach (var ridge in ridges)
                {
                    float a = ridge.angle * Mathf.Deg2Rad;
                    float dx = x - ridge.center.x, dz = z - ridge.center.y;
                    float u = (dx * Mathf.Cos(a) + dz * Mathf.Sin(a)) / Mathf.Max(1, ridge.radius.x);
                    float v = (-dx * Mathf.Sin(a) + dz * Mathf.Cos(a)) / Mathf.Max(1, ridge.radius.y);
                    // A wandering spine with several peaks, rather than one oval mound.
                    v += .20f * Mathf.Sin(u * 6 + ridge.angle);
                    float shape = Mathf.Max(0, 1 - u * u) * Mathf.Max(0, 1 - Mathf.Abs(v));
                    float peaks = .65f + .35f * Mathf.Pow(Mathf.Sin(u * 7 + ridge.angle * .1f), 2);
                    height += ridge.height * Mathf.Pow(shape, 1.15f) * peaks;
                }
            // Keep the two visual scale references on modest pads; this is not settlement generation.
            if (surveyAnchors != null && surveyAnchors.Length > 1)
            {
                float first=Vector2.Distance(new Vector2(x,z),surveyAnchors[0]);
                float last=Vector2.Distance(new Vector2(x,z),surveyAnchors[surveyAnchors.Length-1]);
                height=Mathf.Lerp(4,height,Mathf.Clamp01((Mathf.Min(first,last)-22)/25));
            }
            if (dressing && dressing.landmarks != null)
                foreach (var landmark in dressing.landmarks)
                {
                    float d = Vector2.Distance(new Vector2(x,z), landmark.position);
                    // Tiny art pads, never station/track clearance for the authoritative world.
                    height = Mathf.Lerp(4, height, Mathf.Clamp01((d - 9) / 12));
                }
            return height;
        }

        // Sample the same triangles that the baked terrain actually renders.
        // Analytic height alone makes trees float or sink between coarse terrain vertices.
        public Vector2 HexCenter(float x,float z)
        {
            float radius=terrainStep/Mathf.Sqrt(3);
            float q=x/terrainStep-z/(3*radius),r=2*z/(3*radius),s=-q-r;
            int qi=Mathf.RoundToInt(q),ri=Mathf.RoundToInt(r),si=Mathf.RoundToInt(s);
            float dq=Mathf.Abs(qi-q),dr=Mathf.Abs(ri-r),ds=Mathf.Abs(si-s);
            if(dq>dr&&dq>ds)qi=-ri-si;else if(dr>ds)ri=-qi-si;
            return new Vector2(terrainStep*(qi+ri*.5f),radius*1.5f*ri);
        }
        public float HexHeight(float x,float z)=>Mathf.Round(Height(x,z)/heightStep)*heightStep;
        public float SurfaceHeight(float x, float z)
        {
            if(hexSteps){var center=HexCenter(x,z);return HexHeight(center.x,center.y);}
            float step = chunkSize / Mathf.CeilToInt(chunkSize / terrainStep);
            float x0 = Mathf.FloorToInt(x / step) * step;
            float z0 = Mathf.FloorToInt((z + worldSize.y * .5f) / step) * step - worldSize.y * .5f;
            float u = (x - x0) / step, v = (z - z0) / step;
            float a = Height(x0, z0), c = Height(x0 + step, z0 + step);
            if (v >= u) { float e = Height(x0, z0 + step); return a + (e - a) * v + (c - e) * u; }
            float d = Height(x0 + step, z0); return a + (d - a) * u + (c - d) * v;
        }

        public float ForestDensity(float x, float z)
        {
            float moisture = Mathf.PerlinNoise(x * .006f + 32, z * .006f + seed * .02f);
            float groves = Mathf.SmoothStep(0, 1, (moisture - .35f) * 3.2f);
            return groves * Mathf.Clamp01(1 - Height(x, z) / 72);
        }

        public Vector3[] BuildSurvey()
        {
            if (surveyAnchors == null || surveyAnchors.Length < 2)
                throw new InvalidOperationException("长途美术预览缺少巡视点。");
            var points = new System.Collections.Generic.List<Vector3>();
            for (int i = 1; i < surveyAnchors.Length; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(surveyAnchors[i - 1], surveyAnchors[i]) / 4));
                for (int j = 0; j < steps; j++)
                {
                    Vector2 p = Vector2.Lerp(surveyAnchors[i - 1], surveyAnchors[i], (float)j / steps);
                    points.Add(new Vector3(p.x, SurfaceHeight(p.x, p.y), p.y));
                }
            }
            Vector2 last = surveyAnchors[surveyAnchors.Length - 1];
            points.Add(new Vector3(last.x, SurfaceHeight(last.x, last.y), last.y));
            return points.ToArray();
        }
    }
}
