using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HexGridLayout : MonoBehaviour
{
    [Header("Grid Settings")]
    public Vector2Int gridSize;

    [Header("Title Settings")]
    public float outerSize = 1f;
    public float innerSize = 0f;
    public float height = 1f;
    public bool isFlatTop;
    public Material material;

    private void OnEnable()
    {
        LayoutGrid();
    }
    private void OnValidate()
    {
        if(Application.isPlaying && Time.time > 0.5)
        {
            LayoutGrid();
        }
    }
    public List<GameObject> rowList = new List<GameObject>();
    private void LayoutGrid()
    {

        if (transform.childCount > gridSize.y)
        {
            for (int i = transform.childCount - 1; i >= gridSize.y; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
                rowList.RemoveAt(i);
            }
            return;
        }
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform row = transform.GetChild(i);
            if (row.childCount > gridSize.x)
            {
               for (int j = row.childCount - 1; j >= gridSize.x; j--)
                {
                    Destroy(row.GetChild(j).gameObject);
                }
            }
        }

        // Create rows and tiles
        for (int y = 0; y < gridSize.y; y++)
        {
            if(transform.childCount - 1 < y)
            {
                GameObject row = new GameObject($"Row {y}");
                row.transform.SetParent(transform,true);
                rowList.Add(row);
            }

            for (int x = 0; x < gridSize.x; x++)
            {
                GameObject tile;
                if (rowList[y].transform.childCount > x)
                {
                    // 已存在 → 更新它
                    tile = rowList[y].transform.GetChild(x).gameObject;
                }
                else
                {
                    // 不存在 → 建立它
                    tile = new GameObject($"Hex {x},{y}", typeof(HexRenderer));
                    tile.transform.SetParent(rowList[y].transform, true);
                }
                tile.transform.position = GetPositionForHexFromCoordinate(new Vector2Int(x,y));

                HexRenderer hexRenderer = tile.GetComponent<HexRenderer>();
                hexRenderer.isFlatTop = isFlatTop;
                hexRenderer.outerSize = outerSize;
                hexRenderer.innerSize = innerSize;
                hexRenderer.height = height;
                hexRenderer.SetMaterial(material);
                hexRenderer.DrawMesh();
            }
        }
    }

    private Vector3 GetPositionForHexFromCoordinate(Vector2Int coordinate)
    {
        int column = coordinate.x;
        int row = coordinate.y;
        float width;
        float height;
        float xPosition = 0f;
        float yPosition = 0f;
        bool shouldOffset;
        float horizontalDistance;
        float verticalDistance;
        float offset;
        float size = outerSize;

        if(!isFlatTop)
        {
            shouldOffset = (row % 2) == 0;
            width = Mathf.Sqrt(3) * size;
            height = 2f * size;

            horizontalDistance = width;
            verticalDistance = height * (3f/4f);

            offset = (shouldOffset) ? width / 2f : 0f;

            xPosition = (column * (horizontalDistance)) + offset;
            yPosition = row * verticalDistance;
        }
        else
        {
            shouldOffset = (column % 2) == 0;
            width = 2f * size;
            height = Mathf.Sqrt(3) * size;

            horizontalDistance = width * (3f/4f);
            verticalDistance = height;

            offset = (shouldOffset) ? height / 2f : 0f;
            xPosition = (column * (horizontalDistance));
            yPosition = (row * verticalDistance) - offset;
        }




            return new Vector3(xPosition, 0f, -yPosition);
    }
}
