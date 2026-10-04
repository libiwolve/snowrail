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
        costFronOrigin = (int)Vector3Int.Distance(current.cubeCoordinate, origin.cubeCoordinate);
        costToDestination = (int)Vector3Int.Distance(current.cubeCoordinate, destination.cubeCoordinate);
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
