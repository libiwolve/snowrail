using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using Kilosoft.Tools;
public class HexGrid : MonoBehaviour
{
    [Header("Grid Settings")]
    public Vector2Int gridSize;
    public float radius;
    //public  GameObject hexPrefab;
    public bool isFlatTop;

    public HexTileGenerationSettings settings;

    public void Clear()
    {
        List<GameObject> children = new List<GameObject>();
        for (int i = 0;i<transform.childCount;i++)
        {
            GameObject child = transform.GetChild(i).gameObject;
            children.Add(child);
        }

        foreach (GameObject child in children)
        {
            DestroyImmediate(child);
        }
    }
    [EditorButton("Layout")]
    public void LayoutGrid()
    {
        Clear();
        for (int y = 0; y < gridSize.y; y++)
        {
            for(int x = 0;x < gridSize.x;x++)
            {
                GameObject tile = new GameObject($"Hex_{x}_{y}");
                tile.transform.position = MapUtils.GetPositionForHexFromCoordinate(x, y,radius);
                tile.transform.SetParent(transform, true);

                HexTile hexTile = tile.AddComponent<HexTile>();
                hexTile.settings = settings;
                hexTile.RollTileType();
                hexTile.AddTile();

                hexTile.offsetCoordinate = new Vector2Int(x, y);

                hexTile.cubeCoordinate = MapUtils.OffsetToCube(hexTile.offsetCoordinate);

            }
        }
    }

    
}
