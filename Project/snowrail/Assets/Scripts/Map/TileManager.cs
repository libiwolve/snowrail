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

    public void RevealTile(HexTile tile)
    {
        tile.Reveal();
        foreach (HexTile neighbor in tile.neighbours)
        {
            neighbor.Reveal();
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
        player.FollowPath(MapUtils.FindPath(tile, player.currentTile));
    }

    
}
