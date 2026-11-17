using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Finds one unobstructed stepped connection from the platform's town-facing edge to a public lane.</summary>
    public static class PcgStationAccessBuilder
    {
        struct Candidate { public Vector3 start, end; public float length; }
        struct Tread { public Vector3 a, b, c, d; public float ground; }

        public static void Attach(MapData map, SettlementComposition recipe, SettlementCompositionBaker.Result town,
            PcgStationPlatformBuilder.Result platform, PcgStationPlatformProfile profile)
        {
            var modules = town.root.GetComponentsInChildren<Transform>();
            var obstacles = recipe.modules.Where(m => !m.pathSurface)
                .Select(m => SettlementGenerationChecks.Footprint(modules.Single(t => t.name == m.name))).ToArray();
            var lanes = town.root.transform.Find("Paths and stepped approaches").GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.name != "Stair support").Select(r => new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z)).ToArray();
            var candidates = new List<Candidate>();
            // Avoid the two end caps and require the stair to leave away from the railway.
            for (int i = 1; i < platform.outer.Length - 1; i++)
            {
                var start = platform.outer[i]; var outward = (start - platform.inner[i]).normalized;
                foreach (var end in lanes)
                {
                    var delta = end - start; delta.y = 0; float length = delta.magnitude;
                    if (length < .5f || length > profile.maximumAccessLength || Vector3.Dot(delta.normalized, outward) < .5f) continue;
                    candidates.Add(new Candidate { start = start, end = end, length = length });
                }
            }
            foreach (var candidate in candidates.OrderBy(c => c.length + Mathf.Abs(c.start.y-c.end.y)))
            {
                var forward = candidate.end-candidate.start; forward.y = 0; forward.Normalize();
                var across = Vector3.Cross(Vector3.up, forward) * profile.accessWidth * .5f;
                int count = Mathf.Max(2, Mathf.CeilToInt(candidate.length/profile.treadDepth),
                    Mathf.CeilToInt(Mathf.Abs(candidate.end.y-candidate.start.y)/profile.maximumStepRise));
                float depth = candidate.length/count;
                if (depth < .14f) continue;
                var treads = new List<Tread>(); bool valid = true;
                for (int j = 0; j <= count; j++)
                {
                    var center = Vector3.Lerp(candidate.start, candidate.end, j/(float)count);
                    var along = forward * (depth*.5f + .015f);
                    var tread = new Tread { a = center - along - across, b = center - along + across,
                        c = center + along + across, d = center + along - across };
                    var polygon = new[] { tread.a, tread.b, tread.c, tread.d }.Select(p => new Vector2(p.x,p.z)).ToArray();
                    if (obstacles.Any(obstacle => SettlementGenerationChecks.Overlap(obstacle, polygon))) { valid = false; break; }
                    try
                    {
                        float highest = float.NegativeInfinity, lowest = float.PositiveInfinity;
                        foreach (var point in new[] { tread.a, tread.b, tread.c, tread.d, center })
                        {
                            float ground = PcgStationPlatformBuilder.Ground(map, point);
                            highest = Mathf.Max(highest, ground); lowest = Mathf.Min(lowest, ground);
                            if (map.Placement.RailDistance(point.x,point.z) < .62f) { valid = false; break; }
                        }
                        // Ground paths sit only .07 above the terrain; use their .09 slab thickness at the join.
                        if (center.y < highest + .015f || center.y-lowest > profile.maximumSupportHeight) valid = false;
                        tread.ground = PcgStationPlatformBuilder.Ground(map, center) - .04f;
                    }
                    catch (InvalidOperationException) { valid = false; }
                    if (!valid) break; treads.Add(tread);
                }
                if (!valid) continue;
                var surfaces = new MeshBuilder(); var supports = new MeshBuilder();
                for (int i = 0; i < treads.Count; i++)
                {
                    var tread = treads[i];
                    PcgStationPlatformBuilder.Prism(surfaces,tread.a,tread.b,tread.c,tread.d,.09f);
                    var bounds = new Bounds(tread.a,Vector3.zero); bounds.Encapsulate(tread.b); bounds.Encapsulate(tread.c); bounds.Encapsulate(tread.d);
                    bounds.Expand(new Vector3(profile.reservationMargin*2,.18f,profile.reservationMargin*2)); platform.footprints.Add(bounds);
                    if (i%3 != 0) continue;
                    var center = (tread.a+tread.b+tread.c+tread.d)*.25f - Vector3.up*.09f;
                    if (center.y-tread.ground <= .05f) continue;
                    var x=Vector3.right*profile.supportWidth*.5f; var z=Vector3.forward*profile.supportWidth*.5f;
                    PcgStationPlatformBuilder.Prism(supports,center-x-z,center+x-z,center+x+z,center-x+z,center.y-tread.ground);
                }
                platform.access=surfaces.ToMesh("Station town access stairs");
                PcgStationPlatformBuilder.AddMesh(platform.root.transform,platform.access,profile.deckMaterial);
                if (!supports.IsEmpty)
                {
                    platform.accessSupports=supports.ToMesh("Station access supports");
                    PcgStationPlatformBuilder.AddMesh(platform.root.transform,platform.accessSupports,profile.supportMaterial);
                }
                platform.accessStart=candidate.start; platform.accessEnd=candidate.end; platform.accessSteps=treads.Count;
                town.notes.Add("Station access stairs="+treads.Count+"; length="+candidate.length);
                return;
            }
            throw new InvalidOperationException("完整站台找不到不穿建筑且高差合理的入镇通道。");
        }
    }
}
