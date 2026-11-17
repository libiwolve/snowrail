using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Builds platform surfaces from the same arc-length spline as the convoy. Callers validate the source.</summary>
    public static class PcgStationPlatformBuilder
    {
        public sealed class Site
        {
            public TrainRailSpline spline;
            public float start, end, railTopOffset;
            public PcgStationPlatformProfile profile;
        }
        public sealed class Result : IDisposable
        {
            public GameObject root;
            public Mesh deck, supports;
            public Mesh access, accessSupports;
            public int accessSteps;
            public Vector3 accessStart, accessEnd;
            public Vector3[] inner, outer;
            public float[] distances;
            public readonly List<Bounds> footprints = new List<Bounds>();
            public void Dispose()
            {
                if (root) Object.DestroyImmediate(root);
                if (deck) Object.DestroyImmediate(deck);
                if (supports) Object.DestroyImmediate(supports);
                if (access) Object.DestroyImmediate(access);
                if (accessSupports) Object.DestroyImmediate(accessSupports);
            }
        }

        public static void RemoveSamplePlatform(SettlementGenerationRequest request, SettlementComposition recipe)
        {
            var ids = request.layout.rows.Where(r => r.facility == SettlementFacility.Platform).Select(r => r.id + "/").ToArray();
            recipe.modules = recipe.modules.Where(m => !ids.Any(id => m.name.StartsWith(id, StringComparison.Ordinal))).ToArray();
        }

        public static Result Attach(MapData map, SettlementGenerationRequest request, SettlementComposition recipe,
            SettlementCompositionBaker.Result town, Site site)
        {
            var row = request.layout.rows.First(r => r.facility == SettlementFacility.Station);
            var station = recipe.modules.First(m => m.name.StartsWith(row.id + "/", StringComparison.Ordinal));
            var position = town.root.transform.position + station.offset;
            float s = Mathf.Clamp(site.spline.Project(position), site.start, site.end);
            var tangent = site.spline.PositionAt(site.spline.Clamp(s + .25f)) - site.spline.PositionAt(site.spline.Clamp(s - .25f));
            var lateral = Vector3.Cross(Vector3.up, tangent).normalized;
            int side = Vector3.Dot(position - site.spline.PositionAt(s), lateral) >= 0 ? 1 : -1;
            var result = Build(map, site.spline, site.start, site.end, side, site.railTopOffset, site.profile);
            try
            {
                foreach (var module in recipe.modules.Where(m => !m.pathSurface))
                {
                    var transform = town.root.GetComponentsInChildren<Transform>().Single(t => t.name == module.name);
                    var footprint = SettlementGenerationChecks.Footprint(transform);
                    for (int i = 1; i < result.inner.Length; i++)
                    {
                        var quad = new[] { result.inner[i-1], result.outer[i-1], result.outer[i], result.inner[i] }
                            .Select(p => new Vector2(p.x, p.z)).ToArray();
                        if (SettlementGenerationChecks.Overlap(footprint, quad))
                            throw new InvalidOperationException("完整站台与城镇建筑重叠：" + module.name);
                    }
                }
                PcgStationAccessBuilder.Attach(map, recipe, town, result, site.profile);
                result.root.transform.SetParent(town.root.transform, true);
                town.footprints.AddRange(result.footprints);
                town.notes.Add("Platform span=" + (site.end-site.start) + "; floor above rail=" + site.profile.FloorAboveRail);
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        public static Result Build(MapData map, TrainRailSpline spline, float start, float end, int side,
            float railTopOffset, PcgStationPlatformProfile profile,IMapSurface surface=null)
        {
            profile.Validate();
            if (map == null || map.Placement == null || spline == null || !spline.IsUsable ||
                float.IsNaN(start) || float.IsNaN(end) || float.IsInfinity(start) || float.IsInfinity(end) ||
                start < 0 || end > spline.Length + .01f || end <= start || (side != -1 && side != 1) ||
                float.IsNaN(railTopOffset) || float.IsInfinity(railTopOffset))
                throw new InvalidOperationException("站台需要有效区间、方向、统一地图净空及轨面基准。");
            int count = Mathf.CeilToInt((end - start) / profile.sampleStep);
            if (count > 20000) throw new InvalidOperationException("站台区间过长。");
            var result = new Result { root = new GameObject("站台 - 最终线路区间"),
                inner = new Vector3[count + 1], outer = new Vector3[count + 1], distances = new float[count + 1] };
            try
            {
                var deck = new MeshBuilder(); var posts = new MeshBuilder();
                int supportEvery = Mathf.Max(1, Mathf.RoundToInt(profile.supportSpacing / ((end - start) / count)));
                for (int i = 0; i <= count; i++)
                {
                    float s = Mathf.Lerp(start, end, i / (float)count); result.distances[i] = s;
                    var p = spline.PositionAt(spline.Clamp(s)) + Vector3.up * (railTopOffset + profile.FloorAboveRail);
                    var forward = spline.PositionAt(spline.Clamp(s + .25f)) - spline.PositionAt(spline.Clamp(s - .25f));
                    forward.y = 0;
                    if (forward.sqrMagnitude < .00001f) throw new InvalidOperationException("站台内轨道方向退化。");
                    var lateral = Vector3.Cross(Vector3.up, forward.normalized) * side;
                    result.inner[i] = p + lateral * profile.InnerOffset;
                    result.outer[i] = p + lateral * (profile.InnerOffset + profile.width);
                    for (int cross = 0; cross <= 4; cross++)
                    {
                        var point = Vector3.Lerp(result.inner[i], result.outer[i], cross / 4f);
                        var cell=SettlementCompositionBaker.CellAt(map,point.x,point.z);
                        if(cell.HasWater||cell.IsLake)throw new InvalidOperationException("站台占地跨水，应重新选址。");
                        float ground = surface!=null?SettlementCompositionBaker.Height(map,point.x,point.z,surface):Ground(map,point);
                        if (point.y - profile.deckThickness < ground + .015f)
                            throw new InvalidOperationException("站台穿入地面；不能自行抬高轨道或修改站区。s=" + s);
                        if (map.Placement.RailDistance(point.x, point.z) < .62f)
                            throw new InvalidOperationException("站台侵入线路净空。s=" + s);
                    }
                    if (i % supportEvery == 0 || i == count)
                        foreach (float fraction in new[] { .15f, .85f })
                        {
                            var point = Vector3.Lerp(result.inner[i], result.outer[i], fraction);
                            float bottom = (surface!=null?SettlementCompositionBaker.Height(map,point.x,point.z,surface):Ground(map,point)) - .04f, top = point.y - profile.deckThickness;
                            if (top - bottom > profile.maximumSupportHeight)
                                throw new InvalidOperationException("站台支撑过高，需要调整选址或站区工程。s=" + s);
                            var x = Vector3.right * profile.supportWidth * .5f;
                            var z = Vector3.forward * profile.supportWidth * .5f;
                            var center = new Vector3(point.x, top, point.z);
                            Prism(posts, center - x - z, center + x - z, center + x + z, center - x + z, top - bottom);
                        }
                    if (i == 0) continue;
                    Prism(deck, result.inner[i-1], result.outer[i-1], result.outer[i], result.inner[i], profile.deckThickness);
                    var bounds = new Bounds(result.inner[i-1], Vector3.zero);
                    bounds.Encapsulate(result.outer[i-1]); bounds.Encapsulate(result.outer[i]); bounds.Encapsulate(result.inner[i]);
                    bounds.Expand(new Vector3(profile.reservationMargin * 2, profile.deckThickness * 2, profile.reservationMargin * 2));
                    result.footprints.Add(bounds);
                }
                result.deck = deck.ToMesh("Station platform deck"); result.supports = posts.ToMesh("Station platform supports");
                AddMesh(result.root.transform, result.deck, profile.deckMaterial);
                AddMesh(result.root.transform, result.supports, profile.supportMaterial);
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        internal static float Ground(MapData map, Vector3 p)
        {
            if (p.x < 0 || p.z < 0 || p.x > (map.Cols - 1) * map.CellW || p.z > (map.Rows - 1) * 1.5f)
                throw new InvalidOperationException("站台超出地图。");
            var cell = SettlementCompositionBaker.CellAt(map, p.x, p.z);
            if (cell.IsLake || cell.IsRiver) throw new InvalidOperationException("站台落在水域，当前配方仅支持陆上站台。cell=" + cell.Index);
            return cell.Height;
        }
        internal static void AddMesh(Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(mesh.name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
        internal static void Prism(MeshBuilder mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float thickness)
        {
            var down = Vector3.down * thickness;
            Face(mesh, a, b, c, d, Vector3.up);
            Face(mesh, a + down, b + down, c + down, d + down, Vector3.down);
            var ring = new[] { a, b, c, d }; var center = (a + b + c + d) * .25f;
            for (int i = 0; i < 4; i++)
            {
                var x = ring[i]; var y = ring[(i+1)%4];
                Face(mesh, x, y, y + down, x + down, (x + y) * .5f - center);
            }
        }
        static void Face(MeshBuilder mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b-a, c-a), outward) < 0)
            { mesh.AddTri(a, c, b); mesh.AddTri(a, d, c); }
            else { mesh.AddTri(a, b, c); mesh.AddTri(a, c, d); }
        }
    }
}
