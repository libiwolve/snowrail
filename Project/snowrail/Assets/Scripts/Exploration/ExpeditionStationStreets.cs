using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Exploration
{
    // One route authority for paving, movement, clearance and knowledge reveal.
    // Coordinates describe the unfolded board, never the source world location.
    public sealed class ExpeditionStationStreets
    {
        readonly ExpeditionStationProfile profile;
        readonly Dictionary<string, Vector2[]> paths = new Dictionary<string, Vector2[]>();
        readonly Dictionary<Vector2, float> heights = new Dictionary<Vector2, float>();
        float centreZ;
        public IEnumerable<Vector2> Cells => paths.Values.SelectMany(p => p)
            .Concat(profile.courtyardCells.Select(profile.StreetPoint)).Distinct();
        public IEnumerable<Vector2[]> Paths => paths.Values;
        public float Radius => profile.streetRadius;

        public ExpeditionStationStreets(ExpeditionStationProfile profile)
        {
            this.profile = profile;
            if (profile.streetRadius < .2f) throw new InvalidOperationException("街道格半径过小。");
            foreach (var street in profile.streets)
            {
                var a = profile.nodes.Single(n => n.id == street.from);
                var b = profile.nodes.Single(n => n.id == street.to);
                if (!a.neighbours.Contains(b.id) || !b.neighbours.Contains(a.id))
                    throw new InvalidOperationException("街道不能增加剧情图之外的连线。");
                if (street.cells.Length < 2 || street.cells[0] != a.streetCell ||
                    street.cells[street.cells.Length - 1] != b.streetCell)
                    throw new InvalidOperationException("街道端点必须是目的地点格。");
                for (int i = 1; i < street.cells.Length; i++)
                {
                    var d = street.cells[i] - street.cells[i - 1];
                    if (Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.x + d.y)) != 1)
                        throw new InvalidOperationException("街道存在不相邻的六边格。");
                }
                if (paths.ContainsKey(Key(a.id, b.id))) throw new InvalidOperationException("重复街道。");
                var points = street.cells.Select(profile.StreetPoint).ToArray();
                if (string.CompareOrdinal(a.id, b.id) > 0) Array.Reverse(points);
                paths.Add(Key(a.id, b.id), points);
            }
            foreach (var node in profile.nodes) foreach (var next in node.neighbours)
                if (!paths.ContainsKey(Key(node.id, next))) throw new InvalidOperationException("缺少已声明连线的街道。");
        }

        public Vector2[] Path(string from, string to)
        {
            if (!paths.TryGetValue(Key(from, to), out var points)) return null;
            return string.CompareOrdinal(from, to) <= 0 ? (Vector2[])points.Clone() : points.Reverse().ToArray();
        }

        public void Ground(Func<float, float, float> ground, float mapCentreZ)
        {
            heights.Clear(); centreZ = mapCentreZ;
            foreach (var p in Cells)
            {
                float y = ground(p.x, p.y);
                // Paving covers the local stepped terrain, without flattening the world.
                for (int i = 0; i < 6; i++)
                {
                    float a = (30 + 60 * i) * Mathf.Deg2Rad;
                    y = Mathf.Max(y, ground(p.x + Mathf.Cos(a) * Radius * .94f,
                                           p.y + Mathf.Sin(a) * Radius * .94f));
                }
                heights.Add(p, y + .18f);
            }
        }

        public float Height(Vector2 p)
        {
            if (heights.TryGetValue(p, out float y)) return y;
            // Adding/removing the scene's centre offset can lose a float bit.
            foreach (var pair in heights) if ((pair.Key - p).sqrMagnitude < .000001f) return pair.Value;
            throw new InvalidOperationException("街道高度查询不在路格上：" + p);
        }
        public Vector3 WorldPoint(Vector2 p) => new Vector3(p.x, Height(p), p.y + centreZ);
        public Vector3[] WorldPath(string from, string to) => Path(from, to)?.Select(WorldPoint).ToArray();
        static string Key(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
    }
}
