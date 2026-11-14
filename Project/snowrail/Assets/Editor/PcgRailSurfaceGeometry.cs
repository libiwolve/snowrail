using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Only steel and sleepers. Earthworks and water crossings belong to separate engineering consumers.</summary>
    public static class PcgRailSurfaceGeometry
    {
        public sealed class Part : IDisposable
        {
            public Mesh near, overview;
            public int firstPoint, lastPoint, sleepers;
            public float startS, endS;
            public void Dispose()
            {
                if (near) UnityEngine.Object.DestroyImmediate(near);
                if (overview) UnityEngine.Object.DestroyImmediate(overview);
            }
        }

        public static IEnumerable<Part> Build(RailCurve curve, Vector3 rootOffset, float railTopOffset, PcgRailSurfaceProfile profile)
        {
            profile.Validate();
            if (curve == null || curve.p == null || curve.p.Length < 6 || curve.p.Length % 3 != 0 || float.IsNaN(railTopOffset) || float.IsInfinity(railTopOffset))
                throw new ArgumentException("铁路表面需要已校验的完整最终点数组。");
            int count = curve.p.Length/3;
            var points = new Vector3[count]; var sides = new Vector3[count]; var arcs = new float[count];
            for (int i = 0; i < count; i++)
            {
                points[i] = new Vector3(curve.p[3*i], curve.p[3*i+1], curve.p[3*i+2])-rootOffset;
                if (i > 0) arcs[i] = arcs[i-1] + Vector3.Distance(points[i], points[i-1]);
            }
            for (int i = 0; i < count; i++)
            {
                var direction = points[Math.Min(count-1, i+1)]-points[Math.Max(0, i-1)]; direction.y = 0;
                if (direction.sqrMagnitude < .000001f) throw new InvalidOperationException("最终线路存在无法铺轨的退化方向。");
                sides[i] = Vector3.Cross(Vector3.up, direction.normalized);
            }
            var spline = new TrainRailSpline(points, curve.step, 1, 0, 0, 0);
            if (spline.Count != count) throw new InvalidOperationException("铺轨不能删除最终线路采样点。");
            int first = 0, number = 0;
            while (first < count-1)
            {
                int last = first+1;
                while (last < count-1 && arcs[last]-arcs[first] < profile.chunkLength) last++;
                var near = new JourneyArtGeometry.Builder(); var far = new JourneyArtGeometry.Builder();
                for (int i = first; i < last; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    float offset = side*profile.train.gauge*.5f;
                    var a = points[i]+Vector3.up*railTopOffset+sides[i]*(offset-profile.railWidth*.5f);
                    var b = points[i]+Vector3.up*railTopOffset+sides[i]*(offset+profile.railWidth*.5f);
                    var c = points[i+1]+Vector3.up*railTopOffset+sides[i+1]*(offset+profile.railWidth*.5f);
                    var d = points[i+1]+Vector3.up*railTopOffset+sides[i+1]*(offset-profile.railWidth*.5f);
                    Prism(near, a,b,c,d,profile.railHeight,profile.steel);
                    Face(far,a,b,c,d,Vector3.up,profile.steel);
                }
                int sleepers = 0;
                int startSleeper = Mathf.Max(0, Mathf.CeilToInt(arcs[first]/profile.sleeperSpacing-.5f));
                for (int i = startSleeper; ; i++)
                {
                    float s = (i+.5f)*profile.sleeperSpacing;
                    if (s >= arcs[last] || s+profile.sleeperDepth*.5f > spline.Length) break;
                    var center = spline.PositionAt(s)+Vector3.up*(railTopOffset-profile.railHeight);
                    var forward = spline.PositionAt(spline.Clamp(s+.05f))-spline.PositionAt(spline.Clamp(s-.05f));
                    forward.Normalize();
                    var lateral = Vector3.Cross(Vector3.up, forward).normalized*profile.sleeperWidth*.5f;
                    var along = forward*profile.sleeperDepth*.5f;
                    Prism(near,center-along-lateral,center-along+lateral,center+along+lateral,center+along-lateral,profile.sleeperHeight,profile.sleepers);
                    sleepers++;
                }
                yield return new Part { near = near.Mesh("RailSurface"+number.ToString("D3")), overview = far.Mesh("RailOverview"+number.ToString("D3")),
                    firstPoint = first, lastPoint = last, startS = arcs[first], endS = arcs[last], sleepers = sleepers };
                first = last; number++;
            }
        }

        internal static void Prism(JourneyArtGeometry.Builder mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float depth, Color color)
        {
            var down = Vector3.down*depth;
            Face(mesh,a,b,c,d,Vector3.up,color); Face(mesh,a+down,b+down,c+down,d+down,Vector3.down,color);
            var ring = new[] { a,b,c,d }; var center = (a+b+c+d)*.25f;
            for (int i = 0; i < 4; i++)
            {
                var p = ring[i]; var q = ring[(i+1)%4];
                Face(mesh,p,q,q+down,p+down,(p+q)*.5f-center,color);
            }
        }
        static void Face(JourneyArtGeometry.Builder mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color color)
        {
            if (Vector3.Dot(Vector3.Cross(b-a,c-a),outward) < 0) { var temp=b; b=d; d=temp; }
            mesh.Triangle(a,b,c,color); mesh.Triangle(a,c,d,color);
        }
    }
}
