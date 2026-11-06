// =============================================================================
//  ExpeditionGridDistance.cs —— 格子距离场（纯算法，多源 BFS）
//  归属：Scripts/Exploration/
//
//  为什么需要它（2026-10-26）：
//    「这个位置合理吗」经常要问一句「它离某个东西有多远」：
//      · 树要知道自己离林缘多远（林心密、林缘稀）；
//      · 岩石要知道自己离山脚 / 湖岸 / 林缘有多近（只在交界处出现）；
//      · 雪堆要知道自己是不是贴着林缘或山脚（雪堆是风积出来的）。
//    每帧遍历全图找距离太慢，所以在 300×192 的格子上做一次多源 BFS，
//    之后 O(1) 查表。
//
//  ★ 只依赖 byte[]，不引用 UnityEngine —— 可以离线 300 种子跑断言。
// =============================================================================
using System;

namespace Snowrail.Exploration
{
    public sealed class ExpeditionGridDistance
    {
        public readonly int W;
        public readonly int H;
        public readonly float MapWidth;
        public readonly float MapLength;
        /// <summary>一格 ≈ 多少世界单位（横纵取均值；两轴分辨率接近时足够准）。</summary>
        public readonly float CellWorld;
        /// <summary>每个格子到最近目标格子的距离（格数）；-1 = 找不到目标。</summary>
        public readonly int[] Cells;

        public ExpeditionGridDistance(byte[] data, int w, int h,
                                      float mapWidth, float mapLength, byte target)
        {
            W = Math.Max(1, w);
            H = Math.Max(1, h);
            MapWidth = mapWidth;
            MapLength = mapLength;
            CellWorld = (mapWidth / W + mapLength / H) * 0.5f;
            Cells = Build(data, W, H, target);
        }

        private static int[] Build(byte[] data, int w, int h, byte target)
        {
            int n = w * h;
            var dist = new int[n];
            if (data == null || data.Length < n)
            {
                for (int i = 0; i < n; i++) dist[i] = -1;
                return dist;
            }

            var queue = new int[n];
            int head = 0, tail = 0;
            for (int i = 0; i < n; i++)
            {
                if (data[i] == target) { dist[i] = 0; queue[tail++] = i; }
                else dist[i] = -1;
            }
            while (head < tail)
            {
                int a = queue[head++];
                int ay = a / w, ax = a % w;
                int d = dist[a] + 1;
                if (ax > 0) Push(queue, ref tail, dist, a - 1, d);
                if (ax < w - 1) Push(queue, ref tail, dist, a + 1, d);
                if (ay > 0) Push(queue, ref tail, dist, a - w, d);
                if (ay < h - 1) Push(queue, ref tail, dist, a + w, d);
            }
            return dist;
        }

        private static void Push(int[] queue, ref int tail, int[] dist, int index, int value)
        {
            if (dist[index] >= 0) return;
            dist[index] = value;
            queue[tail++] = index;
        }

        /// <summary>世界坐标 → 到最近目标格子的世界距离；图外/无目标返回一个很大的数。</summary>
        public float At(float x, float z)
        {
            int gx = (int)((x + MapWidth * 0.5f) / MapWidth * W);
            int gy = (int)((z + MapLength * 0.5f) / MapLength * H);
            if (gx < 0 || gx >= W || gy < 0 || gy >= H) return 99f;
            int d = Cells[gy * W + gx];
            return d < 0 ? 99f : d * CellWorld;
        }

        /// <summary>格子下标对应的距离（格数），-1 = 无目标。</summary>
        public int CellsAt(int gx, int gy)
        {
            if (gx < 0 || gx >= W || gy < 0 || gy >= H) return -1;
            return Cells[gy * W + gx];
        }
    }
}
