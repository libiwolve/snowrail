using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Exploration
{
    public sealed class ExpeditionStreetView : MonoBehaviour
    {
        Mesh mesh;
        Material top, rim, courtyard;

        public void Build(ExpeditionStationMap station, Func<float, float, float> ground, float centreZ)
        {
            var streets = station.Streets;
            var vertices = new List<Vector3>();
            var faces = new List<int>(); var sides = new List<int>(); var yards = new List<int>();
            foreach (var p in streets.Cells)
            {
                float y = streets.Height(p), bottom = ground(p.x, p.y) - .08f;
                var c = new Vector3(p.x, y, p.y + centreZ);
                float bevel = Mathf.Clamp(station.Profile.streetBevel, 0, .15f) * streets.Radius;
                float outer = streets.Radius * .94f;
                for (int i = 0; i < 6; i++)
                {
                    float a = (30 + 60 * i) * Mathf.Deg2Rad, b = (90 + 60 * i) * Mathf.Deg2Rad;
                    var da = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var db = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                    var ia = c + da * (outer - bevel); var ib = c + db * (outer - bevel);
                    var va = c + da * outer - Vector3.up * bevel * .65f;
                    var vb = c + db * outer - Vector3.up * bevel * .65f;
                    Add(vertices, faces, c, ib, ia);
                    if (bevel > 0)
                    {
                        Add(vertices, yards, ia, ib, vb); Add(vertices, yards, ia, vb, va);
                    }
                    var ba = new Vector3(va.x, bottom, va.z); var bb = new Vector3(vb.x, bottom, vb.z);
                    Add(vertices, sides, va, vb, bb); Add(vertices, sides, va, bb, ba);
                }
            }
            if (station.Profile.streetStairRise > 0)
                foreach (var path in streets.Paths) for (int i = 1; i < path.Length; i++)
                {
                    var low = streets.WorldPoint(path[i - 1]); var high = streets.WorldPoint(path[i]);
                    if (low.y > high.y) { var swap = low; low = high; high = swap; }
                    float rise = high.y - low.y;
                    if (rise <= station.Profile.streetStairRise * 1.5f) continue;
                    int steps = Mathf.CeilToInt(rise / station.Profile.streetStairRise);
                    var direction = new Vector3(high.x - low.x, 0, high.z - low.z).normalized;
                    var side = Vector3.Cross(Vector3.up, direction) * streets.Radius * .34f;
                    var middle = (low + high) * .5f;
                    var start = middle - direction * streets.Radius * .5f;
                    var end = middle + direction * streets.Radius * .13f;
                    for (int step = 0; step < steps; step++)
                    {
                        var a = step == steps - 1 ? middle : Vector3.Lerp(start, middle, (float)step / (steps - 1));
                        var b = step == steps - 1 ? end : Vector3.Lerp(start, middle, (float)(step + 1) / (steps - 1));
                        float y = Mathf.Lerp(low.y, high.y, (float)(step + 1) / steps) + .006f;
                        var al = a - side; var ar = a + side; var bl = b - side; var br = b + side;
                        al.y = ar.y = bl.y = br.y = y;
                        Add(vertices, yards, al, bl, br); Add(vertices, yards, al, br, ar);
                        var abl = al; var abr = ar; var bbl = bl; var bbr = br;
                        abl.y = abr.y = bbl.y = bbr.y = low.y - .03f;
                        Add(vertices, sides, al, ar, abr); Add(vertices, sides, al, abr, abl);
                        Add(vertices, sides, al, abl, bbl); Add(vertices, sides, al, bbl, bl);
                        Add(vertices, sides, br, bbr, abr); Add(vertices, sides, br, abr, ar);
                    }
                }
            foreach (var node in station.Profile.nodes)
            {
                if (!station.TryGetStreetBuilding(node.id, out var building, out float radius)) continue;
                // Raised foundations own their doorway approach; do not lay a snow fan through the model.
                if (node.foundationSize.x > 0 && node.foundationSize.y > 0) continue;
                // A worn snow apron connects each miniature to its surroundings.
                // Sample the existing ground; this never creates a new terrain fact.
                var centre = new Vector3(building.x, ground(building.x, building.y) + .028f, building.y + centreZ);
                // Clipped corners and a deeper front apron follow the building,
                // rather than giving every house a circular display pedestal.
                var outline = new[] { new Vector2(-.72f,-1), new Vector2(.72f,-1),
                    new Vector2(1,-.70f), new Vector2(1,.48f), new Vector2(.72f,.72f),
                    new Vector2(-.72f,.72f), new Vector2(-1,.48f), new Vector2(-1,-.70f) };
                var rotation = Quaternion.Euler(0, node.buildingYaw, 0);
                for (int sector = 0; node.snowApron && sector < outline.Length; sector++)
                {
                    var a = rotation * new Vector3(outline[sector].x, 0, outline[sector].y) * radius;
                    var b = rotation * new Vector3(outline[(sector + 1) % outline.Length].x, 0,
                        outline[(sector + 1) % outline.Length].y) * radius;
                    var pa = building + new Vector2(a.x, a.z);
                    var pb = building + new Vector2(b.x, b.z);
                    Add(vertices, yards, centre,
                        new Vector3(pb.x, ground(pb.x, pb.y) + .028f, pb.y + centreZ),
                        new Vector3(pa.x, ground(pa.x, pa.y) + .028f, pa.y + centreZ));
                }
                var stop = station.Profile.StreetPoint(node.streetCell);
                var direction = (building - stop).normalized;
                var doorstep = building - direction * Mathf.Max(.6f, radius - .45f);
                var side = new Vector2(-direction.y, direction.x) * .38f;
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(stop, doorstep) / .4f));
                for (int i = 0; i < steps; i++)
                {
                    var a = Vector2.Lerp(stop, doorstep, (float)i / steps);
                    var b = Vector2.Lerp(stop, doorstep, (float)(i + 1) / steps);
                    float ay = i == 0 ? streets.Height(stop) + .004f : ground(a.x, a.y) + .035f;
                    float by = ground(b.x, b.y) + .035f;
                    var al = new Vector3(a.x - side.x, ay, a.y - side.y + centreZ);
                    var ar = new Vector3(a.x + side.x, ay, a.y + side.y + centreZ);
                    var bl = new Vector3(b.x - side.x, by, b.y - side.y + centreZ);
                    var br = new Vector3(b.x + side.x, by, b.y + side.y + centreZ);
                    Add(vertices, yards, al, ar, br); Add(vertices, yards, al, br, bl);
                }
            }
            mesh = new Mesh { name = "StationHexStreet" };
            mesh.SetVertices(vertices); mesh.subMeshCount = 3;
            mesh.SetTriangles(faces, 0); mesh.SetTriangles(sides, 1); mesh.SetTriangles(yards, 2);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            top = Surface(station.Profile.streetColor); rim = Surface(station.Profile.streetRimColor);
            courtyard = Surface(station.Profile.courtyardColor);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { top, rim, courtyard };
        }

        static Material Surface(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                { name = "StationStreetSurface", color = color };
            material.SetFloat("_Smoothness", .08f);
            return material;
        }

        static void Add(List<Vector3> vertices, List<int> indices, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c);
            indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
        }

        void OnDestroy()
        {
            Release(mesh); Release(top); Release(rim); Release(courtyard);
        }
        static void Release(UnityEngine.Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
