using System;
using System.Collections.Generic;
using Snowrail.Map.Regions;
using UnityEngine;

namespace Snowrail.Exploration
{
    // Local construction above the existing terrain; never stamps source geography.
    public static class ExpeditionStationFoundation
    {
        public static IEnumerable<Vector2> Footprint(Vector2 centre, Vector2 size, float yaw)
        {
            var rotation = Quaternion.Euler(0, yaw, 0);
            int nx = Mathf.Max(1, Mathf.CeilToInt(size.x / .15f));
            int nz = Mathf.Max(1, Mathf.CeilToInt(size.y / .15f));
            for (int x = 0; x <= nx; x++) for (int z = 0; z <= nz; z++)
            {
                var offset = rotation * new Vector3(Mathf.Lerp(-size.x * .5f, size.x * .5f, (float)x / nx),
                    0, Mathf.Lerp(-size.y * .5f, size.y * .5f, (float)z / nz));
                yield return centre + new Vector2(offset.x, offset.z);
            }
        }

        public static float Height(Vector2 centre, Vector2 size, float yaw,
            Func<float, float, float> ground, out float bottom)
        {
            float top = float.MinValue;
            bottom = float.MaxValue;
            foreach (var p in Footprint(centre, size, yaw))
            {
                float y = ground(p.x, p.y);
                top = Mathf.Max(top, y); bottom = Mathf.Min(bottom, y);
            }
            bottom -= .12f;
            return top + .05f;
        }

        public static void Add(AtlasMesh mesh, Vector2 centre, Vector2 size, float yaw,
            Func<float, float, float> ground, float centreZ)
        {
            float top = Height(centre, size, yaw, ground, out float bottom);
            mesh.Box(new Vector3(centre.x, (top + bottom) * .5f, centre.y + centreZ),
                new Vector3(size.x, top - bottom, size.y), Quaternion.Euler(0, yaw, 0));
        }

        public static void Entrance(AtlasMesh mesh, ExpeditionStationMap station, ExpeditionStationNode node,
            Vector2 building, Func<float, float, float> ground, float centreZ)
        {
            var stop = station.Profile.StreetPoint(node.streetCell);
            var direction = (building - stop).normalized;
            float top = Height(building, node.foundationSize, node.buildingYaw, ground, out _);
            // Front is -Z in the building's local space. Existing nodes face their road.
            var back = Quaternion.Euler(0, node.buildingYaw, 0) * Vector3.back * (node.foundationSize.y * .5f);
            var end = building + new Vector2(back.x, back.z);
            var start = stop + direction * station.Profile.streetRadius * .48f;
            float length = Vector2.Distance(start, end);
            if (length < .08f) return;
            float streetY = station.Streets.Height(stop);
            int count = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(top - streetY) / .12f), Mathf.CeilToInt(length / .28f));
            var rotation = Quaternion.LookRotation(new Vector3(end.x - start.x, 0, end.y - start.y));
            for (int i = 0; i < count; i++)
            {
                var p = Vector2.Lerp(start, end, (i + .5f) / count);
                var size = new Vector2(.78f, length / count + .018f);
                float floor = Height(p, size, rotation.eulerAngles.y, ground, out float bottom);
                float y = Mathf.Max(floor, Mathf.Lerp(streetY, top, (i + 1f) / count));
                mesh.Box(new Vector3(p.x, (bottom + y) * .5f, p.y + centreZ),
                    new Vector3(size.x, y - bottom, size.y), rotation);
            }
        }
    }
}
