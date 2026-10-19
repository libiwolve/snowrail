using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class MapUtils
{
    public static Vector3 GetPositionForHexFromCoordinate(int column, int row, float radius = 1f, bool isFlatTop = false)
    {
        float width;
        float height;
        float xPosition = 0f;
        float yPosition = 0f;
        bool shouldOffset;
        float horizontalDistance;
        float verticalDistance;
        float offset;
        float size = radius;

        if (!isFlatTop)
        {
            shouldOffset = (row % 2) == 0;
            width = Mathf.Sqrt(3) * size;
            height = 2f * size;

            horizontalDistance = width;
            verticalDistance = height * (3f / 4f);

            offset = (shouldOffset) ? width / 2f : 0f;

            xPosition = (column * (horizontalDistance)) + offset;
            yPosition = row * verticalDistance;
        }
        else
        {
            shouldOffset = (column % 2) == 0;
            width = 2f * size;
            height = Mathf.Sqrt(3) * size;

            horizontalDistance = width * (3f / 4f);
            verticalDistance = height;

            offset = (shouldOffset) ? height / 2f : 0f;
            xPosition = (column * (horizontalDistance));
            yPosition = (row * verticalDistance) - offset;
        }

        return new Vector3(xPosition, 0f, -yPosition);
    }

    public static Vector3Int OffsetToCube(Vector2Int offset)
    {
        var q = offset.x - (offset.y + (offset.y & 1)) / 2;
        var r = offset.y;
        return new Vector3Int(q, r, -q - r);
    }

    /// <summary>
    /// 立方坐标下的六边形距离 = 三轴差的最大值（也等于 (|dq|+|dr|+|ds|)/2）。
    /// 别用欧氏距离：立方坐标是 q+r+s=0 的斜坐标，欧氏距离会把斜向的格算得更远
    /// （dq=5,dr=-2,ds=-3 时欧氏 6.16、真实 5），A* 的代价项因此失真。
    /// </summary>
    public static int HexDistance(Vector3Int a, Vector3Int b)
    {
        return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Max(Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z)));
    }

    public static List<HexTile> FindPath(HexTile origin, HexTile destination)
    {
        Dictionary<HexTile, Node> nodesNotEvaluated = new Dictionary<HexTile, Node>();
        Dictionary<HexTile, Node> nodesAlreadyEvaluated = new Dictionary<HexTile, Node>();

        Node startNode = new Node(origin, origin, destination, 0);
        nodesNotEvaluated.Add(origin, startNode);

        bool gotPath = EvaluateNextNode(nodesNotEvaluated, nodesAlreadyEvaluated, origin,destination, out List<HexTile> path);

        while(!gotPath)
        {
            gotPath = EvaluateNextNode(nodesNotEvaluated, nodesAlreadyEvaluated,origin, destination, out path);
        }
        return path;
    }

    private static bool EvaluateNextNode(Dictionary<HexTile, Node> nodesNotEvaluated, Dictionary<HexTile, Node> nodesAlreadyEvaluated, HexTile origin, HexTile destination, out List<HexTile> path)
    {
        Node currentNode = GetCheapestNode(nodesNotEvaluated.Values.ToArray());
        if(currentNode == null)
        {
            path = new List<HexTile>();
            return false;
        }
        nodesNotEvaluated.Remove(currentNode.target);
        nodesAlreadyEvaluated.Add(currentNode.target, currentNode);

        path = new List<HexTile>();

        if(currentNode.target == destination)
        {
            while(currentNode != null)
            {
                path.Add(currentNode.target);
                currentNode = currentNode.parent;
            }
            return true;
        }

        List<Node> neighbours = new List<Node>();
        foreach(HexTile tile in currentNode.target.neighbours)
        {
            Node node = new Node(tile, origin, destination, currentNode.GetCost());
            // Set a high cost for standard tiles to discourage pathfinding through them
            //if (tile.tileType == HexTileGenerationSettings.TileType.Standerd)
            //{
            //    node.baseCost = 99999999;
            //}
            neighbours.Add(node);
        }

        foreach(Node neighbour in neighbours)
        {
            if(nodesAlreadyEvaluated.ContainsKey(neighbour.target))
            {
                continue;
            }
            if(neighbour.GetCost() < currentNode.GetCost() || !nodesNotEvaluated.Keys.Contains(neighbour.target))
            {
                neighbour.SetParent(currentNode);
                if(!nodesNotEvaluated.ContainsKey(neighbour.target))
                {
                    nodesNotEvaluated.Add(neighbour.target, neighbour);
                }
            }
        }
        return false;
    }

    private static Node GetCheapestNode(Node[] nodesNotEvaluated)
    {
        if(nodesNotEvaluated.Length == 0)
        {
            return null;
        }
        Node selectedNode = nodesNotEvaluated[0];

        for(int i = 1; i < nodesNotEvaluated.Length; i++)
        {
            var currentNode = nodesNotEvaluated[i];
            if (currentNode.GetCost() < selectedNode.GetCost())
            {
                selectedNode = currentNode;
            }
            else if (currentNode.GetCost() == selectedNode.GetCost() && currentNode.costToDestination < selectedNode.costToDestination)
            {
                if(currentNode.costToDestination < selectedNode.costToDestination)
                {
                    selectedNode = currentNode;
                }
            }
        }

        return selectedNode;
    }
}
