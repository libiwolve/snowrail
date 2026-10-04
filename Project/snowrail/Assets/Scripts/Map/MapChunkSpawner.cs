using Kilosoft.Tools;
using System.Collections.Generic;
using UnityEngine;

public class MapChunkSpawner : MonoBehaviour
{
    [Header("Map Settings")]
    public Vector2Int mapSize;
    public int chunkSize = 7;
    public List<GameObject> chunks;
    //private void OnEnable()
    //{
    //    LayoutGrid();
    //}
    [EditorButton("Clear")]
    public void Clear()
    {
        List<GameObject> children = new List<GameObject>();
        for (int i = 0; i < transform.childCount; i++)
        {
            GameObject child = transform.GetChild(i).gameObject;
            children.Add(child);
        }

        foreach (GameObject child in children)
        {
            DestroyImmediate(child);
        }
    }
    [EditorButton("Row")]
    public void LayoutGrid()
    {
        Clear();

        for (int y = 0; y < mapSize.y; y++)
        {
            for (int x = 0; x < mapSize.x; x++)
            {
                GameObject chunk = GameObject.Instantiate(chunks[(int)Random.Range(0, chunks.Count)]);
                chunk.name = $"Chunk(C{x},R{y})";
                chunk.transform.position = MapUtils.GetPositionForHexFromCoordinate(chunkSize * x, chunkSize * y);
                chunk.transform.SetParent(transform, false);

                Vector2Int chunkCornerCorrdinate = new Vector2Int(chunkSize * x, chunkSize * y);

                foreach (Transform child in chunk.transform)
                {
                    HexTile tile = child.GetComponent<HexTile>();
                    tile.offsetCoordinate += new Vector2Int(chunkCornerCorrdinate.x, chunkCornerCorrdinate.y);
                    tile.cubeCoordinate = MapUtils.OffsetToCube(tile.offsetCoordinate);

                    tile.name = $"Hex_{tile.offsetCoordinate.x}_{tile.offsetCoordinate.y}";

                }
            }
        }
    }
}
