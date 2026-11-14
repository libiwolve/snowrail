using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Fits existing town recipes beside a supplied station anchor. Never changes terrain or the route.</summary>
    public static class SettlementSiting
    {
        public sealed class Result : IDisposable
        {
            public SettlementGenerationRequest request;
            public SettlementComposition recipe;
            public SettlementCompositionBaker.Result built;
            public PcgStationPlatformBuilder.Result platform;
            public int attempts;
            public void Dispose()
            {
                platform?.Dispose();
                if (built != null && built.root) Object.DestroyImmediate(built.root);
                if (recipe) Object.DestroyImmediate(recipe);
                if (request) Object.DestroyImmediate(request);
            }
        }

        struct Pose { public Vector2 offset; public float yaw, cost; }

        public static Result Fit(SettlementGenerationRequest source, MapData map, PcgTownSitingProfile profile,
            Vector3 stationAnchor, Vector3 trackDirection, PcgStationPlatformBuilder.Site stationPlatform = null)
        {
            if (!source || !profile || map == null || map.Placement == null) throw new ArgumentException("落位需要完整聚落配置、地图和统一净空。");
            profile.Validate(); trackDirection.y = 0;
            if (trackDirection.sqrMagnitude < .001f) throw new ArgumentException("站区方向无效。");
            trackDirection.Normalize();
            var originCell = map.Layout.Cells[source.siteId]; var origin = new Vector3(originCell.X, 0, originCell.Z);
            var request = Object.Instantiate(source); request.orientation = 0; request.offset = Vector2.zero;
            var poses = new List<Pose>();
            try
            {
                var reference = SettlementRecipeGenerator.Generate(request);
                Vector3 station;
                try
                {
                    var row = source.layout.rows.First(r => r.facility == SettlementFacility.Station);
                    station = reference.modules.First(m => m.name.StartsWith(row.id + "/", StringComparison.Ordinal)).offset;
                }
                finally { Object.DestroyImmediate(reference); }
                float trackYaw = Mathf.Atan2(-trackDirection.z, trackDirection.x) * Mathf.Rad2Deg;
                for (int side = 0; side < 2; side++)
                {
                    float yaw = trackYaw + side * 180; var rotation = Quaternion.Euler(0, yaw, 0);
                    var facing = rotation * Vector3.forward;
                    int alongCount = Mathf.FloorToInt(profile.alongRange / profile.alongStep);
                    int setbackCount = Mathf.FloorToInt((profile.stationSetback.y - profile.stationSetback.x) / profile.setbackStep);
                    for (int along = -alongCount; along <= alongCount; along++)
                    for (int setback = 0; setback <= setbackCount; setback++)
                    {
                        float distance = profile.stationSetback.x + setback * profile.setbackStep;
                        var desired = stationAnchor + trackDirection * (along * profile.alongStep) - facing * distance;
                        var offset = desired - rotation * station - origin; offset.y = 0;
                        if (offset.magnitude > profile.maximumSiteOffset) continue;
                        poses.Add(new Pose { offset = new Vector2(offset.x, offset.z), yaw = yaw,
                            cost = Mathf.Abs(along * profile.alongStep) + distance * .1f + offset.magnitude * .01f });
                    }
                }
                int attempts = 0; var errors = new Dictionary<string, int>();
                foreach (var pose in poses.OrderBy(p => p.cost).ThenBy(p => p.yaw))
                {
                    request.offset = pose.offset; request.orientation = pose.yaw; attempts++;
                    var recipe = SettlementRecipeGenerator.Generate(request);
                    SettlementCompositionBaker.Result built = null;
                    PcgStationPlatformBuilder.Result platform = null;
                    try
                    {
                        if (stationPlatform != null) PcgStationPlatformBuilder.RemoveSamplePlatform(request, recipe);
                        built = SettlementMapBaker.Prepare(request, recipe, map);
                        if (stationPlatform != null) platform = PcgStationPlatformBuilder.Attach(map, request, recipe, built, stationPlatform);
                        var result = new Result { request = request, recipe = recipe, built = built, platform = platform, attempts = attempts };
                        request = null; return result;
                    }
                    catch (InvalidOperationException error)
                    {
                        platform?.Dispose(); if (built != null && built.root) Object.DestroyImmediate(built.root);
                        Object.DestroyImmediate(recipe);
                        errors[error.Message] = errors.TryGetValue(error.Message, out int count) ? count + 1 : 1;
                    }
                    catch { platform?.Dispose(); if (built != null && built.root) Object.DestroyImmediate(built.root); Object.DestroyImmediate(recipe); throw; }
                }
                throw new InvalidOperationException("没有满足地面/水域/净空/入户条件的站旁城镇位置，候选=" + attempts + "。\n" +
                    string.Join("\n", errors.OrderByDescending(e => e.Value).Take(8).Select(e => e.Value + " × " + e.Key)));
            }
            finally { if (request) Object.DestroyImmediate(request); }
        }
    }
}
