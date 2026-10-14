#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 把整张沙盘的地形重刷成「连片的」：按世界坐标取噪声 → 按占比分档 → 多数投票平滑。
///
/// 算法全在 HexTerrainField.cs（那个文件不引用 UnityEngine，所以能离线跑断言，
/// 见 工具\check-map.ps1 的 Stage M0）；这里只管找格子、写回场景、报数。
///
/// 用法：菜单栏 Tools ▸ Snowrail ▸ 生成连片地形（快捷键 Ctrl+Shift+G）
/// 参数：选中场景里的 HexTileGenerationSettings 资产，在 Inspector 的「连片地形」栏里改。
/// 撤销：一次 Ctrl+Z 全部回退（整张地图只记一条 undo）。
/// </summary>
public static class HexTerrainGenerator
{
    private const string UndoLabel = "生成连片地形";

    [MenuItem("Tools/Snowrail/生成连片地形 %#g")]
    public static void GenerateCoherentTerrain()
    {
        HexTile[] tiles = Object.FindObjectsOfType<HexTile>();
        if (tiles == null || tiles.Length == 0)
        {
            Debug.LogWarning("[连片地形] 场景里一个 HexTile 都没找到 —— 先打开 SandboxMap 场景再点这个菜单。");
            return;
        }

        HexTileGenerationSettings settings = FindSettings(tiles);
        if (settings == null)
        {
            Debug.LogError("[连片地形] 这些 HexTile 上都没挂 HexTileGenerationSettings，不猜参数，已中止。");
            return;
        }

        float[] xs = new float[tiles.Length];
        float[] zs = new float[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            Vector3 p = tiles[i].transform.position;
            xs[i] = p.x;
            zs[i] = p.z;
        }

        // 相邻间距从格心距离自己推，不读 HexGrid.radius（那是每个 chunk 各自的值）
        float spacing;
        int[][] neighbours = HexTerrainField.BuildNeighboursAuto(xs, zs, out spacing);

        float[] shares = BuildShares(settings);
        int[] before = ReadTerrain(tiles);
        int[] after = HexTerrainField.Generate(xs, zs, settings.terrainNoiseScale, settings.terrainSeed,
                                               settings.terrainOctaves, shares,
                                               HexTerrainField.DefaultBandTerrain(),
                                               settings.terrainSmoothRounds, neighbours);

        Undo.RegisterFullObjectHierarchyUndo(tiles[0].transform.root.gameObject, UndoLabel);

        int changed = 0;
        for (int i = 0; i < tiles.Length; i++)
        {
            if (before[i] == after[i] && tiles[i].tile != null)
            {
                continue;
            }
            ApplyTerrain(tiles[i], (HexTileGenerationSettings.TileType)after[i]);
            changed++;
        }

        float heightScale = settings.heightFollowsTerrain ? settings.terrainNoiseScale : settings.heightNoiseScale;
        float[] heights = HexTerrainField.BuildHeights(xs, zs, heightScale, settings.terrainSeed,
                                                       settings.terrainOctaves, settings.heightSmoothRounds, neighbours);
        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i].elevation = heights[i];
        }

        EditorSceneManager.MarkSceneDirty(tiles[0].gameObject.scene);
        Debug.Log(BuildReport(tiles.Length, settings, spacing, before, after, changed, neighbours)
                  + BuildHeightReport(settings, spacing, heights, neighbours, heightScale));
    }

    /// <summary>
    /// 高度那一段的报告（单独一支方法，免得 BuildReport 的参数越加越长）。
    /// ★ 这里只写数据（每格的 elevation），**不碰 transform** —— 把值变成高度是 HexTile.ApplyElevation
    ///   的活（唯一写者）。所以换高度参数不用重跑生成器，拖 Settings 里的幅度即可。
    /// </summary>
    private static string BuildHeightReport(HexTileGenerationSettings settings, float spacing,
                                            float[] heights, int[][] neighbours, float heightScale)
    {
        float meanDelta;
        float maxDelta;
        HexTerrainField.MeasureHeights(heights, neighbours, out meanDelta, out maxDelta);
        float amplitude = settings.heightAmplitude;

        StringBuilder sb = new StringBuilder();
        sb.Append("\n  高度：幅度 ").Append(amplitude.ToString("F2")).Append(" 米")
          .Append("（格心间距 ").Append(spacing.ToString("F2")).Append(" 米 ⇒ 半格宽 = ")
          .Append((spacing * 0.5f).ToString("F2")).Append(" 米）")
          .Append("  噪声 scale ").Append(heightScale.ToString("F4"))
          .Append(settings.heightFollowsTerrain ? "（跟地形走）" : "（独立一套）")
          .Append("  平滑 ").Append(settings.heightSmoothRounds).Append(" 轮");
        sb.Append("\n  相邻高差：平均 ").Append(meanDelta.ToString("F4")).Append(" / 最大 ").Append(maxDelta.ToString("F4"))
          .Append("（场值）⇒ ").Append((meanDelta * amplitude).ToString("F3")).Append(" / ")
          .Append((maxDelta * amplitude).ToString("F3")).Append(" 米");
        sb.Append("\n  最高处抬 ").Append(amplitude.ToString("F2")).Append(" 米 = ")
          .Append(spacing > 0f ? (amplitude / spacing).ToString("F2") : "n/a").Append(" 格宽");
        if (amplitude <= 0f)
        {
            sb.Append("\n  ★ 幅度是 0：所有格子都会落回 y = 0，即改造前的纯平。");
        }
        return sb.ToString();
    }

    /// <summary>分档占比。顺序必须与 HexTerrainField.DefaultBandTerrain() 一致：雪 / 裸地 / 草。</summary>
    private static float[] BuildShares(HexTileGenerationSettings settings)
    {
        float snow = Clamp01(settings.terrainSnowShare);
        float grass = Clamp01(settings.terrainGrassShare);
        if (snow + grass > 1f)
        {
            float total = snow + grass;
            snow /= total;
            grass /= total;
            Debug.LogWarning("[连片地形] 雪原占比 + 草地占比 超过 1，已按比例缩回 1（雪 " + snow + " / 草 " + grass + "）。");
        }
        return new float[] { snow, 1f - snow - grass, grass };
    }

    private static int[] ReadTerrain(HexTile[] tiles)
    {
        int[] terrain = new int[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            terrain[i] = (int)tiles[i].tileType;
        }
        return terrain;
    }

    private static HexTileGenerationSettings FindSettings(HexTile[] tiles)
    {
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i].settings != null)
            {
                return tiles[i].settings;
            }
        }
        return null;
    }

    private static void ApplyTerrain(HexTile tile, HexTileGenerationSettings.TileType type)
    {
        tile.tileType = type;

        if (tile.tile != null)
        {
            Object.DestroyImmediate(tile.tile);
            tile.tile = null;
        }
        tile.AddTile();

        // ★ AddTile 只在「还没有 MeshCollider」时补一个；重刷地形时旧的 collider 还指着
        //   上一版地形的网格 —— 点选/射线会继续打在旧形状上。这里强制刷成新网格。
        MeshCollider collider = tile.GetComponent<MeshCollider>();
        MeshFilter filter = tile.GetComponentInChildren<MeshFilter>();
        if (collider != null && filter != null)
        {
            collider.sharedMesh = filter.sharedMesh;
        }
    }

    private static string BuildReport(int tileCount, HexTileGenerationSettings settings, float spacing,
                                      int[] before, int[] after, int changed, int[][] neighbours)
    {
        int sameBefore;
        int totalBefore;
        int sameAfter;
        int totalAfter;
        HexTerrainField.Measure(before, neighbours, out sameBefore, out totalBefore);
        HexTerrainField.Measure(after, neighbours, out sameAfter, out totalAfter);

        StringBuilder sb = new StringBuilder();
        sb.Append("[连片地形] 完成：").Append(tileCount).Append(" 格，改写 ").Append(changed).Append(" 格");
        sb.Append("\n  参数 seed=").Append(settings.terrainSeed)
          .Append("  scale=").Append(settings.terrainNoiseScale)
          .Append("  octaves=").Append(settings.terrainOctaves)
          .Append("  平滑=").Append(settings.terrainSmoothRounds).Append(" 轮");
        sb.Append("\n  相邻间距（格心距离实测）= ").Append(spacing.ToString("F4"));
        sb.Append("\n  同色相邻率 修前 ").Append(Ratio(sameBefore, totalBefore))
          .Append(" → 修后 ").Append(Ratio(sameAfter, totalAfter))
          .Append("（纯随机参照 ").Append(HexTerrainField.RandomBaseline(after).ToString("F4")).Append("）");
        sb.Append("\n  组成 修前 ").Append(Describe(before)).Append(" → 修后 ").Append(Describe(after));
        return sb.ToString();
    }

    private static string Describe(int[] terrain)
    {
        int[] counts = HexTerrainField.Counts(terrain);
        return "雪 " + counts[HexTerrainField.Snow]
             + " / 裸地 " + counts[HexTerrainField.Standerd]
             + " / 草 " + counts[HexTerrainField.Grass];
    }

    private static string Ratio(int same, int total)
    {
        return total == 0 ? "n/a" : ((float)same / total).ToString("F4");
    }

    private static float Clamp01(float v)
    {
        if (v < 0f)
        {
            return 0f;
        }
        if (v > 1f)
        {
            return 1f;
        }
        return v;
    }
}
#endif
