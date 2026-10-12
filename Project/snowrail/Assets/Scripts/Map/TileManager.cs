using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TileManager : MonoBehaviour
{
    public static TileManager instance;
    private Dictionary<Vector3Int, HexTile> tiles;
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
        tiles = new Dictionary<Vector3Int, HexTile>();

        hexTiles = gameObject.GetComponentsInChildren<HexTile>();

        foreach (HexTile tile2 in hexTiles)
        {
            RegisterTile(tile2);
            AddFogOfWarTile(tile2);
        }

        foreach (HexTile tile1 in hexTiles)
        {
            List<HexTile> neighbours = GetNeighbors(tile1);
            tile1.neighbours = neighbours;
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

    private List<HexTile> GetNeighbors(HexTile tile)
    {
        List<HexTile> neighbors = new List<HexTile>();

        Vector3Int[] neighborOffsets = new Vector3Int[]
        {
            new Vector3Int(1, -1, 0), // East
            new Vector3Int(1, 0, -1), // Northeast
            new Vector3Int(0, 1, -1), // Northwest
            new Vector3Int(-1, 1, 0), // West
            new Vector3Int(-1, 0, 1), // Southwest
            new Vector3Int(0, -1, 1)  // Southeast
        };

        foreach (Vector3Int offset in neighborOffsets)
        {
            Vector3Int tileCoord = tile.cubeCoordinate;
            if (tiles.TryGetValue(tileCoord + offset, out HexTile neighborTile))
            {
                neighbors.Add(neighborTile);
            }
        }
        return neighbors;
    }

    private void RegisterTile(HexTile tile)
    {
        tiles.Add(tile.cubeCoordinate, tile);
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
