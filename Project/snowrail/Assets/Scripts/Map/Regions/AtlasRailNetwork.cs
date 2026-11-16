using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public enum AtlasRailRole { Trunk, Regional, Industrial, Link }
    [Serializable] public sealed class AtlasRailSiteValue
    {
        public string siteId;
        public float supply,fuel,trade,depot,total;
        public bool selected;
    }
    public enum AtlasNetworkHazardKind { NuclearGap, Landslide, CollapsedBridge, Cliff }
    [Serializable] public sealed class AtlasNetworkHazard
    {
        public string id,edgeId,sourceId;
        public AtlasNetworkHazardKind kind;
        public float fromArc,toArc;
        // World truth, not player knowledge. A separate observation system must reveal this.
        public bool potentiallyFatal;
        // Non-nuclear hazards store local origin; nuclear placement remains owned by sourceId's impact.
        public Vector3 position,uphillSource,cliffToe;
        public int regionIndex,natureCell;
    }
    [Serializable] public sealed class AtlasRailDemand
    {
        public string id,fromSiteId,toSiteId,toPlaceId,reason;
        public AtlasRailRole role;
        public float length,constructionCost;
        public string[] edgeIds;
        // Natural resource cells actually served en route; no inventory or collection semantics.
        public int[] resourceCells;
    }
    [Serializable] public sealed class AtlasRailNode
    {
        public string id,siteId,placeId;
        public Vector3 position;
    }
    [Serializable] public sealed class AtlasRailEdge
    {
        public string id,fromNodeId,toNodeId;
        public AtlasRailRole role;
        public string[] demandIds;
        public Vector3[] points;
    }
    [Serializable] public sealed class AtlasRailTurn
    {
        public string firstEdgeId,secondEdgeId;
        public Vector3[] points;
    }
    [Serializable] public sealed class AtlasRailJunction
    {
        public string nodeId;
        public float cut;
        public AtlasRailTurn[] turns;
    }
    // This is the pre-war transport graph. Destruction and journey choices are a later layer.
    [Serializable] public sealed class AtlasRailNetwork
    {
        public int version=1;
        public string sourceWorldId,startSiteId,endSiteId,westHubId,eastHubId;
        public Vector3[] entryLead;
        public AtlasRailNode[] nodes;
        public AtlasRailEdge[] edges;
        public AtlasRailDemand[] demands;
        public AtlasRailSiteValue[] siteValues;
        public string[] unservedSiteIds;
        public AtlasNetworkHazard[] hazards=Array.Empty<AtlasNetworkHazard>();
        public AtlasRailJunction[] junctions=Array.Empty<AtlasRailJunction>();
    }
}
