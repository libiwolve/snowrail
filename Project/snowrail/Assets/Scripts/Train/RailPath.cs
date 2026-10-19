using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 把"逐格的路径点"变成一条平滑的世界空间曲线。
///
/// 为什么需要它：Train 原来在两格中心之间做直线插值，六边形格心是蜂窝状排列，
/// 所以列车（和 Scene 里的 gizmo）走出来的是一条锯齿折线。
/// 这里用 Catmull-Rom 样条穿过这些格心再等距重采样，铁轨模型与列车运动都吃这一份点，
/// 两边就不会错位（铁轨在曲线上、列车却还在锯齿上）。
/// </summary>
public static class RailPath
{
    /// <summary>把稀疏的锚点（PathPointManager.waypoints）按 A* 展开成连续的格子序列。</summary>
    public static List<HexTile> Expand(List<HexTile> anchors)
    {
        List<HexTile> result = new List<HexTile>();
        if (anchors == null || anchors.Count == 0)
        {
            return result;
        }

        for (int i = 0; i < anchors.Count; i++)
        {
            if (anchors[i] == null) continue;
            if (i == 0)
            {
                result.Add(anchors[0]);
                continue;
            }

            List<HexTile> seg = MapUtils.FindPath(anchors[i], anchors[i - 1]);
            if (seg == null || seg.Count == 0)
            {
                result.Add(anchors[i]);
                continue;
            }

            for (int k = 1; k < seg.Count; k++)
            {
                if (seg[k] == null) continue;
                if (result.Count > 0 && result[result.Count - 1] == seg[k]) continue;
                result.Add(seg[k]);
            }
        }
        return result;
    }

    /// <summary>
    /// 穿过每格中心做样条平滑，并按 step 等距重采样。
    /// blend: 1 = 纯样条，0 = 纯折线。lift: 每个控制点在世界 y 上的抬高量。
    /// </summary>
    public static Vector3[] SmoothWorld(List<HexTile> tiles, float step, float blend, float lift)
    {
        return SmoothWorld(tiles, step, blend, t => t.transform.position.y + lift);
    }

    /// <summary>同上，但每格的 y 由调用方决定（铁轨要贴地表，列车可以抬高一点）。</summary>
    public static Vector3[] SmoothWorld(List<HexTile> tiles, float step, float blend, Func<HexTile, float> heightOf)
    {
        if (tiles == null || tiles.Count == 0)
        {
            return new Vector3[0];
        }
        if (tiles.Count == 1)
        {
            Vector3 only = tiles[0].transform.position;
            only.y = heightOf(tiles[0]);
            return new[] { only };
        }

        List<Vector3> ctrl = new List<Vector3>(tiles.Count);
        for (int i = 0; i < tiles.Count; i++)
        {
            if (tiles[i] == null) continue;
            Vector3 p = tiles[i].transform.position;
            p.y = heightOf(tiles[i]);
            if (ctrl.Count > 0 && (ctrl[ctrl.Count - 1] - p).sqrMagnitude < 1e-6f) continue;
            ctrl.Add(p);
        }
        if (ctrl.Count < 2)
        {
            return ctrl.ToArray();
        }

        step = Mathf.Max(0.02f, step);
        blend = Mathf.Clamp01(blend);

        List<Vector3> result = new List<Vector3>();
        result.Add(ctrl[0]);

        for (int i = 0; i < ctrl.Count - 1; i++)
        {
            Vector3 p0 = ctrl[Mathf.Max(0, i - 1)];
            Vector3 p1 = ctrl[i];
            Vector3 p2 = ctrl[i + 1];
            Vector3 p3 = ctrl[Mathf.Min(ctrl.Count - 1, i + 2)];

            float segLen = Vector3.Distance(p1, p2);
            int steps = Mathf.Max(2, Mathf.RoundToInt(segLen / step));
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps;
                Vector3 straight = Vector3.Lerp(p1, p2, t);
                Vector3 curved = CatmullRom(p0, p1, p2, p3, t);
                result.Add(Vector3.Lerp(straight, curved, blend));
            }
        }
        return result.ToArray();
    }

    /// <summary>
    /// 每个格子对应"走到第几个采样点算到达"。列车按弧长前进时需要它来做到站记账。
    /// 单调递增：保证不会因为曲线回头而把下标弄乱。
    /// </summary>
    public static int[] ArrivalIndices(List<HexTile> tiles, Vector3[] points)
    {
        int[] arrive = new int[tiles.Count];
        if (points == null || points.Length == 0)
        {
            return arrive;
        }

        int cursor = 0;
        for (int i = 0; i < tiles.Count; i++)
        {
            if (tiles[i] == null || i == 0)
            {
                arrive[i] = cursor;
                continue;
            }

            Vector3 target = tiles[i].transform.position;
            float best = float.MaxValue;
            int bestIdx = cursor;
            for (int k = cursor; k < points.Length; k++)
            {
                Vector3 flat = points[k];
                float d = (flat.x - target.x) * (flat.x - target.x) + (flat.z - target.z) * (flat.z - target.z);
                if (d < best)
                {
                    best = d;
                    bestIdx = k;
                }
            }
            cursor = bestIdx;
            arrive[i] = cursor;
        }
        if (arrive[tiles.Count - 1] < points.Length - 1)
        {
            arrive[tiles.Count - 1] = points.Length - 1;
        }
        return arrive;
    }

    /// <summary>Catmull-Rom：穿过 p1、p2，p0/p3 只提供切线方向。</summary>
    public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        Vector3 v = p1 * 2f
                    + (p2 - p0) * t
                    + (p0 * 2f - p1 * 5f + p2 * 4f - p3) * t2
                    + (p1 * 3f - p0 - p2 * 3f + p3) * t3;
        return v * 0.5f;
    }
}
