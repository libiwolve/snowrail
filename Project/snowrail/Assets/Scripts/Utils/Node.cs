using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Node
{
    public Node parent;
    public HexTile target;
    public HexTile destination;
    public HexTile origin;

    public int baseCost;
    public int costFronOrigin;
    public int costToDestination;
    public int pathCost;

    public Node(HexTile current, HexTile origin, HexTile destination, int pathCost)
    {
        this.parent = null;

        this.target = current;
        this.origin = origin;
        this.destination = destination;

        baseCost = 1;
        // 六边形距离（三轴差的最大值），不是欧氏距离 —— 立方坐标是斜坐标，欧氏会把斜向算远。
        costFronOrigin = MapUtils.HexDistance(current.cubeCoordinate, origin.cubeCoordinate);
        costToDestination = MapUtils.HexDistance(current.cubeCoordinate, destination.cubeCoordinate);
        this.pathCost = pathCost;
    }
    public int GetCost()
    {
        return pathCost + baseCost + costFronOrigin + costToDestination;
    }

    public void SetParent(Node node)
    {
        this.parent = node;
    }
}
