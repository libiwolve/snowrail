using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgStationPlatformValidation
    {
        public static string Check(PcgStationPlatformBuilder.Result platform, PcgStationPlatformBuilder.Site site, float stopS)
        {
            var config = site.profile.train;
            var points = site.spline.Points.Select(p => p + Vector3.up * site.railTopOffset).ToArray();
            var spline = new TrainRailSpline(points, .5f, 1, 0, 0, 0);
            var root = new GameObject("Station validation convoy");
            var convoy = root.AddComponent<TrainConvoy>(); convoy.enabled = false; convoy.bogieHalf = config.bogieHalf; convoy.followSlope = true;
            var method = typeof(TrainConvoy).GetMethod("PlaceCar", BindingFlags.Instance | BindingFlags.NonPublic);
            var colliders = platform.root.GetComponentsInChildren<MeshFilter>().Select(filter =>
            { var collider = filter.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh = filter.sharedMesh; return collider; }).ToArray();
            try
            {
                var bodies = new BoxCollider[config.carCount];
                for (int i = 0; i < bodies.Length; i++)
                {
                    var car = new GameObject("Car " + i).transform; car.SetParent(root.transform, false);
                    var body = car.gameObject.AddComponent<BoxCollider>();
                    body.center = Vector3.up * (config.floorClearance + config.height * .5f);
                    body.size = new Vector3(config.width, config.height, config.length); bodies[i] = body;
                }
                // Positive control: the same collision query must detect an intentionally embedded body.
                var control = bodies[0];
                control.transform.position = (platform.inner[1] + platform.outer[1]) * .5f - Vector3.up * (config.floorClearance + config.height*.5f);
                control.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                if (!colliders.Any(c => Physics.ComputePenetration(control, control.transform.position, control.transform.rotation,
                    c, c.transform.position, c.transform.rotation, out _, out float depth) && depth > .01f))
                    throw new InvalidOperationException("站台碰撞阳性对照未检出故意嵌入的车体。");
                int poses = 0;
                float first = (config.carCount - 1) * config.carSpacing + config.bogieHalf;
                float last = spline.Length - config.bogieHalf;
                float from = Mathf.Max(first, site.start - config.length), to = Mathf.Min(last, site.end + config.carSpacing * (config.carCount - 1) + config.length);
                void Place(float head)
                {
                    for (int i = 0; i < bodies.Length; i++)
                    {
                        var body = bodies[i];
                        method.Invoke(convoy, new object[] { body.transform, spline, head - i * config.carSpacing });
                        foreach (var platformCollider in colliders)
                            if (Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                                platformCollider, platformCollider.transform.position, platformCollider.transform.rotation, out _, out float depth) && depth > .001f)
                                throw new InvalidOperationException($"车体穿入站台：head={head:F3}, car={i}, depth={depth:F4}");
                    }
                }
                for (float head = from; head <= to; head += .25f) { Place(head); poses++; }
                Place(to); Place(stopS);
                float maxHeight = 0, maxGap = 0;
                for (int i = 0; i < bodies.Length; i++)
                {
                    float s = stopS - i * config.carSpacing;
                    if (s < site.start || s > site.end) throw new InvalidOperationException("停车时车厢登车中心不在站台区间。");
                    int index = Enumerable.Range(0, platform.distances.Length).OrderBy(j => Mathf.Abs(platform.distances[j] - s)).First();
                    var edge = platform.inner[index]; var car = bodies[i].transform;
                    float side = Vector3.Dot(edge - car.position, car.right) >= 0 ? 1 : -1;
                    var door = car.TransformPoint(new Vector3(side * config.width * .5f, config.floorClearance, 0));
                    float deltaHeight = Mathf.Abs(door.y - edge.y);
                    float gap = Vector2.Distance(new Vector2(door.x, door.z), new Vector2(edge.x, edge.z));
                    maxHeight = Mathf.Max(maxHeight, deltaHeight); maxGap = Mathf.Max(maxGap, gap);
                    if (deltaHeight > .22f || gap > .6f) throw new InvalidOperationException($"停车登车间距不合理：car={i}, height={deltaHeight:F3}, gap={gap:F3}");
                }
                if (!platform.access || platform.accessSteps < 2) throw new InvalidOperationException("站台尚未接上公共道路。");
                return $"PLATFORM PASS: span={site.end-site.start:F3}, floorAboveRail={site.profile.FloorAboveRail:F3}; actual TrainConvoy.PlaceCar / BoxCollider vs platform meshes, positive collision control passed; head poses={poses+2}, cars={bodies.Length}; boarding height delta max={maxHeight:F3}, gap max={maxGap:F3}; accessSteps={platform.accessSteps}, accessStart={platform.accessStart:F3}, accessEnd={platform.accessEnd:F3}. Diagnostic frozen input only.";
            }
            finally
            {
                foreach (var collider in colliders) Object.DestroyImmediate(collider);
                Object.DestroyImmediate(root);
            }
        }
    }
}
