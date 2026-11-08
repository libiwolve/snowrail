using System;
using System.Collections.Generic;
using UnityEngine;

public class TileManager : MonoBehaviour
{
    public static TileManager instance;
    public HexTile[] hexTiles;

    public GameObject hightlight;
    public GameObject selector;

    public Vector3Int playerPos;
    public Train player;

    public GameObject fogOfWarPrefeb;

    [Header("Fog of War")]
    [Tooltip("Reveal radius in tiles: 0 = only the tile itself, 1 = the ring of neighbours, 2 = one more ring out.")]
    [Min(0)]
    public int revealRadius = 1;

    // Reused by RevealTile so revealing costs no per-step allocation.
    private readonly List<HexTile> revealFrontier = new List<HexTile>();
    private readonly HashSet<HexTile> revealVisited = new HashSet<HexTile>();

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;   
        }
        instance = this;

        hexTiles = gameObject.GetComponentsInChildren<HexTile>();

        foreach (HexTile tile2 in hexTiles)
        {
            AddFogOfWarTile(tile2);
        }

        RebuildNeighbours();

        // The PCG sandbox can use TrainConvoy without the legacy tile-based Train.
        if (player == null || hexTiles.Length == 0)
        {
            Debug.LogWarning("[TileManager] 没有旧格子列车或格子，跳过旧地图出生点布置。", this);
            return;
        }

        //Put the player on a random tile
        HexTile tile = hexTiles[UnityEngine.Random.Range(0, hexTiles.Length)];
        
        while (tile.tileType != HexTileGenerationSettings.TileType.Standerd)
        {
            tile = hexTiles[UnityEngine.Random.Range(0, hexTiles.Length)];
        }
        playerPos = tile.cubeCoordinate;
        player.transform.position = tile.transform.position + new Vector3(0,1f,0);
        player.currentTile = tile;

        RevealTile(tile);
    }

    /// <summary>
    /// 邻居表：按**格心距离**几何推导，不再拿 cube 坐标去查字典。
    /// 为什么换：cube 坐标与真实摆出来的棋盘不是同一套格（十六个 chunk 各自 LayoutGrid、
    /// 半格偏移被加了两次），实测 2241 对几何相邻里有 324 对 cube 距离 = 2 —— 旧表会让
    /// 迷雾在 chunk 缝上出现缺口、小火车可能绕路。见 工具\_baseline\sandbox-ledger.json。
    ///
    /// 六边形的 6 个邻居**距离完全相同、区别只在方向** ⇒ 距离用来判「是不是邻居」，
    /// 方位角用来给邻居编号：排完序后 neighbours[0..5] 就是绕一圈的 6 个方向，
    /// 从 +X 轴起按角度递增（与格型、行列、奇偶都无关）。
    /// 边界格的邻居天生少于 6 个，所以下游不能假设每格 6 个。
    ///
    /// 外部若重建了格子（换形状 / 换半径 / 动态生成），调一次这里就能刷新。
    /// </summary>
    public void RebuildNeighbours()
    {
        float[] xs = new float[hexTiles.Length];
        float[] zs = new float[hexTiles.Length];
        for (int i = 0; i < hexTiles.Length; i++)
        {
            Vector3 position = hexTiles[i].transform.position;
            xs[i] = position.x;
            zs[i] = position.z;
        }

        int[][] table = HexTerrainField.BuildNeighboursAuto(xs, zs, out float spacing);

        int pairs = 0;
        for (int i = 0; i < hexTiles.Length; i++)
        {
            hexTiles[i].neighbours = SortByAngle(hexTiles, xs, zs, i, table[i]);
            pairs += table[i].Length;
        }

        Debug.Log("邻居表：格子 " + hexTiles.Length + "，格心间距 " + spacing.ToString("F4")
            + "，相邻对 " + (pairs / 2) + "（按格心距离推导）");
    }

    private static List<HexTile> SortByAngle(HexTile[] all, float[] xs, float[] zs, int center, int[] neighbours)
    {
        float[] angles = new float[neighbours.Length];
        HexTile[] ordered = new HexTile[neighbours.Length];
        for (int i = 0; i < neighbours.Length; i++)
        {
            ordered[i] = all[neighbours[i]];
            // 用 System.Math.Atan2 而不是 Mathf：邻居数学与 HexTerrainField 同源（那支只用 float[] + System.Math）。
            angles[i] = (float)Math.Atan2(zs[neighbours[i]] - zs[center], xs[neighbours[i]] - xs[center]);
        }

        Array.Sort(angles, ordered);
        return new List<HexTile>(ordered);
    }

    // Reveals every tile within revealRadius steps of the given tile (the tile itself is step 0).
    public void RevealTile(HexTile tile)
    {
        if (tile == null)
        {
            return;
        }

        revealFrontier.Clear();
        revealVisited.Clear();

        tile.Reveal();
        revealVisited.Add(tile);
        revealFrontier.Add(tile);

        int radius = Mathf.Max(0, revealRadius);

        // Level-by-level BFS: at each step, [0, count) of the frontier is the ring we expand from.
        for (int step = 0; step < radius; step++)
        {
            int count = revealFrontier.Count;
            for (int i = 0; i < count; i++)
            {
                List<HexTile> neighbours = revealFrontier[i].neighbours;
                if (neighbours == null)
                {
                    continue;
                }

                foreach (HexTile neighbour in neighbours)
                {
                    if (neighbour == null || !revealVisited.Add(neighbour))
                    {
                        continue;
                    }

                    neighbour.Reveal();
                    revealFrontier.Add(neighbour);
                }
            }
        }
    }

    private void AddFogOfWarTile(HexTile tile)
    {
        GameObject fow = Instantiate(fogOfWarPrefeb, transform);
        fow.name = "Fow " + tile.offsetCoordinate;
        fow.transform.position = tile.transform.position;
        tile.fow = fow;
        tile.gameObject.layer= LayerMask.NameToLayer("Hidden");
    }

    public void OnHighlightTile(HexTile tile)
    {
        hightlight.transform.position = tile.transform.position;
    }
    public void OnSelectTile(HexTile tile)
    {
        selector.transform.position = tile.transform.position;
        // Route from the tile the train is actually on: while it sits between tiles, that is the closest one.
        player.FollowPath(MapUtils.FindPath(tile, player.NearestTile()));
    }

    
}
