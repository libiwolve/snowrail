using System;
using System.Collections.Generic;

/// <summary>
/// 连片地形场：把「世界坐标」映成地形类型（0=Standerd / 1=Grass / 2=Snow，与
/// HexTileGenerationSettings.TileType 同序）。
///
/// 为什么按**世界**坐标取样：全图是 16 个 7×7 的 chunk 各自 LayoutGrid 出来的。
/// 若按 chunk 内的局部坐标取样，每个 chunk 会长出一模一样的图案 —— 现网正是如此
/// （全图只有 2 种 7×7 图案，各贴 7 次和 9 次；同色相邻率 33.7%，比纯随机的 35.4% 还低）。
/// 按世界坐标取样则跨 chunk 天然连续，而且**与地图形状、与一格有几个邻居都无关**。
///
/// 本文件**不引用 UnityEngine**（只用 float[]），所以 工具\check-map.ps1 能把它拉出来
/// 用 dotnet 真跑断言。邻居表一律由格心距离推出，不写死「6 个邻居」。
/// </summary>
public static class HexTerrainField
{
    public const int Standerd = 0;
    public const int Grass = 1;
    public const int Snow = 2;
    public const int TerrainCount = 3;

    /// <summary>
    /// 半径 1、点顶（isFlatTop=false）六边形排布的相邻格心距 = √3。
    /// ★ 这只是**默认参数**不是假设：BuildNeighbours 收它当入参，换成别的格型/半径时传新值即可。
    /// </summary>
    public const float HexNeighbourDistance = 1.7320508f;

    /// <summary>默认分档→地形：场值低=干燥=雪原、中=裸地、高=湿润=草地。</summary>
    public static int[] DefaultBandTerrain()
    {
        return new int[] { Snow, Standerd, Grass };
    }

    // ------------------------------------------------------------------
    //  噪声
    // ------------------------------------------------------------------

    /// <summary>整数格点 → [0,1) 的确定性哈希。同一 (x,y,seed) 永远同一个值。</summary>
    public static float Hash01(int ix, int iy, int seed)
    {
        unchecked
        {
            int h = ix * 73856093 ^ iy * 19349663 ^ seed * 83492791;
            h = (h ^ (h >> 13)) * 1274126177;
            h = h ^ (h >> 16);
            return (h & 0x7fffffff) / 2147483647f;
        }
    }

    private static int FloorToInt(float v)
    {
        int i = (int)v;
        return v < i ? i - 1 : i;
    }

    /// <summary>值噪声：四角哈希 + smoothstep 双线性插值。输出落在 [0,1)。</summary>
    public static float ValueNoise(float x, float y, int seed)
    {
        int ix = FloorToInt(x);
        int iy = FloorToInt(y);
        float fx = x - ix;
        float fy = y - iy;
        float ux = fx * fx * (3f - 2f * fx);
        float uy = fy * fy * (3f - 2f * fy);

        float a = Hash01(ix, iy, seed);
        float b = Hash01(ix + 1, iy, seed);
        float c = Hash01(ix, iy + 1, seed);
        float d = Hash01(ix + 1, iy + 1, seed);

        float top = a + (b - a) * ux;
        float bottom = c + (d - c) * ux;
        return top + (bottom - top) * uy;
    }

    /// <summary>
    /// 多倍频叠加（每层频率 ×2、振幅 ×0.5），再归一化回 [0,1)。
    /// 层数越多，大块套小块，越像自然地形。
    /// </summary>
    public static float[] BuildField(float[] xs, float[] zs, float scale, int seed, int octaves)
    {
        if (octaves < 1)
        {
            octaves = 1;
        }

        int n = xs.Length;
        float[] field = new float[n];
        for (int i = 0; i < n; i++)
        {
            float sum = 0f;
            float amp = 1f;
            float freq = 1f;
            float ampTotal = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * ValueNoise(xs[i] * scale * freq, zs[i] * scale * freq, seed + o * 101);
                ampTotal += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            field[i] = sum / ampTotal;
        }
        return field;
    }

    // ------------------------------------------------------------------
    //  分档（按分位数，所以「各地形占比」是可直接调的旋钮，而不是抽象阈值）
    // ------------------------------------------------------------------

    /// <summary>
    /// 按 shares 给出的占比切分位数：场值最低的一段给 bandTerrain[0]，次低给 [1]……
    /// shares 之和不必等于 1，最后一段收尾兜住剩下的。
    /// </summary>
    public static int[] Classify(float[] field, float[] shares, int[] bandTerrain)
    {
        int n = field.Length;
        float[] keys = (float[])field.Clone();
        int[] order = new int[n];
        for (int i = 0; i < n; i++)
        {
            order[i] = i;
        }
        Array.Sort(keys, order);

        int[] terrain = new int[n];
        float acc = 0f;
        int lo = 0;
        for (int band = 0; band < bandTerrain.Length; band++)
        {
            acc += shares[band];
            int hi = (band == bandTerrain.Length - 1) ? n : (int)Math.Round(acc * n);
            if (hi > n)
            {
                hi = n;
            }
            if (hi < lo)
            {
                hi = lo;
            }
            for (int k = lo; k < hi; k++)
            {
                terrain[order[k]] = bandTerrain[band];
            }
            lo = hi;
        }
        // 兜底：分位数四舍五入可能留下尾巴
        for (int i = 0; i < n; i++)
        {
            if (!IsKnown(terrain[i]))
            {
                terrain[i] = bandTerrain[bandTerrain.Length - 1];
            }
        }
        return terrain;
    }

    private static bool IsKnown(int t)
    {
        return t >= 0 && t < TerrainCount;
    }

    // ------------------------------------------------------------------
    //  邻居表：从几何推，不假设个数
    // ------------------------------------------------------------------

    /// <summary>
    /// 按格心距离建邻接表：距离落在 expectedDistance ± tolerance 内即相邻。
    /// 返回的是**变长**表（边界格的邻居天然更少），因此下游不能假设每格 6 个。
    /// 形状怎么改都吃得住：挖空、异形边界、以后换半径/换格型都只是换那两个参数。
    /// </summary>
    public static int[][] BuildNeighbours(float[] xs, float[] zs, float expectedDistance, float tolerance)
    {
        int n = xs.Length;
        List<int>[] found = new List<int>[n];
        for (int i = 0; i < n; i++)
        {
            found[i] = new List<int>();
        }

        float lo = expectedDistance - tolerance;
        float hi = expectedDistance + tolerance;
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                float dx = xs[i] - xs[j];
                float dz = zs[i] - zs[j];
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d >= lo && d <= hi)
                {
                    found[i].Add(j);
                    found[j].Add(i);
                }
            }
        }

        int[][] neighbours = new int[n][];
        for (int i = 0; i < n; i++)
        {
            found[i].Sort();
            neighbours[i] = found[i].ToArray();
        }
        return neighbours;
    }

    // ------------------------------------------------------------------
    //  平滑：多数投票（在通用图上跑，用不到「六边形」这个条件）
    // ------------------------------------------------------------------

    /// <summary>
    /// 从数据本身推相邻间距 = 所有格心两两距离里的最小值。
    /// ★ 不写死 √3：半径改大、换格型、换排布都会自适应（六边形半径 r 时结果就是 √3·r）。
    /// </summary>
    public static float EstimateNeighbourDistance(float[] xs, float[] zs)
    {
        int n = xs.Length;
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                float dx = xs[i] - xs[j];
                float dz = zs[i] - zs[j];
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d > 1e-4f && d < best)
                {
                    best = d;
                }
            }
        }
        return best == float.MaxValue ? 0f : best;
    }

    /// <summary>EstimateNeighbourDistance + BuildNeighbours，容差取间距的 1%。</summary>
    public static int[][] BuildNeighboursAuto(float[] xs, float[] zs, out float spacing)
    {
        spacing = EstimateNeighbourDistance(xs, zs);
        return BuildNeighbours(xs, zs, spacing, spacing * 0.01f);
    }

    /// <summary>
    /// rounds 轮多数投票。计票含自己；平票时**保留原值**（避免整片随机漂移）。
    /// 边界格邻居少，票数少，但规则一样，不需要特殊分支。
    /// </summary>
    public static void Smooth(int[] terrain, int[][] neighbours, int rounds)
    {
        if (rounds <= 0)
        {
            return;
        }

        int n = terrain.Length;
        int[] next = new int[n];
        int[] votes = new int[TerrainCount];

        for (int r = 0; r < rounds; r++)
        {
            for (int i = 0; i < n; i++)
            {
                for (int t = 0; t < TerrainCount; t++)
                {
                    votes[t] = 0;
                }
                votes[terrain[i]]++;

                int[] nb = neighbours[i];
                for (int j = 0; j < nb.Length; j++)
                {
                    votes[terrain[nb[j]]]++;
                }

                int best = terrain[i];
                for (int t = 0; t < TerrainCount; t++)
                {
                    if (votes[t] > votes[best])
                    {
                        best = t;
                    }
                }
                next[i] = best;
            }
            Array.Copy(next, terrain, n);
        }
    }

    // ------------------------------------------------------------------
    //  度量
    // ------------------------------------------------------------------

    /// <summary>同色相邻对 / 全部相邻对。每对只数一次。</summary>
    public static void Measure(int[] terrain, int[][] neighbours, out int same, out int total)
    {
        same = 0;
        total = 0;
        for (int i = 0; i < terrain.Length; i++)
        {
            int[] nb = neighbours[i];
            for (int j = 0; j < nb.Length; j++)
            {
                if (nb[j] < i)
                {
                    continue;
                }
                total++;
                if (terrain[nb[j]] == terrain[i])
                {
                    same++;
                }
            }
        }
    }

    public static float SameTerrainRatio(int[] terrain, int[][] neighbours)
    {
        int same;
        int total;
        Measure(terrain, neighbours, out same, out total);
        return total == 0 ? 0f : (float)same / total;
    }

    /// <summary>各地形的格数（下标 = 地形编号）。</summary>
    public static int[] Counts(int[] terrain)
    {
        int[] counts = new int[TerrainCount];
        for (int i = 0; i < terrain.Length; i++)
        {
            if (IsKnown(terrain[i]))
            {
                counts[terrain[i]]++;
            }
        }
        return counts;
    }

    /// <summary>纯随机的期望同色相邻率 = Σ p²，用来当「及格线」参照。</summary>
    public static float RandomBaseline(int[] terrain)
    {
        int n = terrain.Length;
        if (n == 0)
        {
            return 0f;
        }
        int[] counts = Counts(terrain);
        float sum = 0f;
        for (int t = 0; t < TerrainCount; t++)
        {
            float p = (float)counts[t] / n;
            sum += p * p;
        }
        return sum;
    }

    // ------------------------------------------------------------------
    //  高度场（第三刀·甲：整格抬升）
    // ------------------------------------------------------------------

    /// <summary>
    /// 高度场：与地形同一套值噪声（可以共用参数，也可以是另一套），再做 rounds 轮
    /// 「自己 + 邻居取平均」，最后线性拉伸到 [0,1]。1 = 最高、0 = 最低；
    /// 乘上幅度（米）就是这一格要抬多高。
    ///
    /// 为什么高度也必须连片：地形碎成彩色米只是难看，高度碎成疙瘩是**立体的**难看
    /// —— 一格一个台阶，像撒了一地盒子。所以这里比地形多一条硬判据：相邻高差要小，
    /// 由 MeasureHeights 量出来，断言在 工具\check-map.ps1 的 Stage M0。
    /// </summary>
    public static float[] BuildHeights(float[] xs, float[] zs, float scale, int seed, int octaves,
                                       int smoothRounds, int[][] neighbours)
    {
        float[] heights = BuildField(xs, zs, scale, seed, octaves);
        SmoothHeights(heights, neighbours, smoothRounds);
        Normalize01(heights);
        return heights;
    }

    /// <summary>
    /// rounds 轮「自己 + 邻居」的算术平均。按图跑、不假设 6 个邻居（边界格邻居少也照算）。
    /// 平均值永远落在参与平均的那些值的 [min,max] 之间 ⇒ 跑多少轮都不会跑飞，只会越来越平。
    /// </summary>
    public static void SmoothHeights(float[] heights, int[][] neighbours, int rounds)
    {
        if (rounds <= 0)
        {
            return;
        }

        int n = heights.Length;
        float[] next = new float[n];
        for (int r = 0; r < rounds; r++)
        {
            for (int i = 0; i < n; i++)
            {
                float sum = heights[i];
                int count = 1;
                int[] nb = neighbours[i];
                for (int j = 0; j < nb.Length; j++)
                {
                    sum += heights[nb[j]];
                    count++;
                }
                next[i] = sum / count;
            }
            Array.Copy(next, heights, n);
        }
    }

    /// <summary>
    /// 线性拉伸到 [0,1]（最低那格 = 0、最高那格 = 1），这样「幅度」旋钮才有一致含义：
    /// 幅度 0.6 米 = 最高处比最低处高 0.6 米。
    /// 原值全一样时全部归 0，不把浮点尾巴放大成假起伏。
    /// </summary>
    public static void Normalize01(float[] values)
    {
        int n = values.Length;
        if (n == 0)
        {
            return;
        }

        float lo = values[0];
        float hi = values[0];
        for (int i = 1; i < n; i++)
        {
            if (values[i] < lo)
            {
                lo = values[i];
            }
            if (values[i] > hi)
            {
                hi = values[i];
            }
        }

        float span = hi - lo;
        if (span <= 1e-6f)
        {
            for (int i = 0; i < n; i++)
            {
                values[i] = 0f;
            }
            return;
        }

        for (int i = 0; i < n; i++)
        {
            values[i] = (values[i] - lo) / span;
        }
    }

    /// <summary>
    /// 高度度量（单位 = 场值；乘上幅度就是米）：平均相邻高差 = 「坡有多缓」，
    /// 最大相邻高差 = 「最陡的那一处台阶有多高」。每对只数一次。
    /// </summary>
    public static void MeasureHeights(float[] heights, int[][] neighbours, out float meanDelta, out float maxDelta)
    {
        double sum = 0.0;
        int total = 0;
        float worst = 0f;
        for (int i = 0; i < heights.Length; i++)
        {
            int[] nb = neighbours[i];
            for (int j = 0; j < nb.Length; j++)
            {
                if (nb[j] < i)
                {
                    continue;
                }
                float d = heights[i] - heights[nb[j]];
                if (d < 0f)
                {
                    d = -d;
                }
                sum += d;
                total++;
                if (d > worst)
                {
                    worst = d;
                }
            }
        }
        meanDelta = total == 0 ? 0f : (float)(sum / total);
        maxDelta = worst;
    }

    // ------------------------------------------------------------------
    //  一次跑完
    // ------------------------------------------------------------------

    /// <summary>噪声 → 分档 → rounds 轮平滑。seed 相同、输入相同 ⇒ 输出逐位相同。</summary>
    public static int[] Generate(float[] xs, float[] zs, float scale, int seed, int octaves,
                                 float[] shares, int[] bandTerrain, int smoothRounds,
                                 int[][] neighbours)
    {
        float[] field = BuildField(xs, zs, scale, seed, octaves);
        int[] terrain = Classify(field, shares, bandTerrain);
        Smooth(terrain, neighbours, smoothRounds);
        return terrain;
    }
}
