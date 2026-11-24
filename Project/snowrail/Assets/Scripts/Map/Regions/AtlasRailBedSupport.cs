using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // Only explicitly selected rails receive a masonry bed extending into the actual hex ground.
 internal sealed class AtlasRailBedSupport {
  readonly HashSet<(Vector3,Vector3)> segments=new HashSet<(Vector3,Vector3)>();
  readonly RegionAtlasPlan plan;readonly RegionAtlasField field;
  // One helper belongs to one region build with a fixed plan. Adjacent rail samples
  // repeatedly hit the same hex; retain only validated dry heights until that build ends.
  readonly Dictionary<(int region,int column,int row),float> dryHeights=new Dictionary<(int,int,int),float>();
  public AtlasRailBedSupport(RegionAtlasPlan plan,RegionAtlasField field){
   this.plan=plan;this.field=field;
   if(!plan.UsesRailNetwork||plan.supportedRailEdges==null||plan.supportedRailEdges.Length==0)return;
   var selected=new HashSet<string>(plan.supportedRailEdges);
   foreach(string id in selected){var edge=plan.railNetwork.edges.Single(e=>e.id==id);Add(AtlasNetworkJunctions.Edge(plan.railNetwork,edge));}
   foreach(var junction in plan.railNetwork.junctions)foreach(var turn in junction.turns)
    if(selected.Contains(turn.firstEdgeId)||selected.Contains(turn.secondEdgeId))Add(turn.points);
  }
  void Add(Vector3[] points){for(int i=1;i<points.Length;i++)segments.Add((points[i-1],points[i]));}
  public bool TryBottom(Vector3 a,Vector3 b,Vector3 rightA,Vector3 rightB,out float bottom){
   bottom=0;if(!segments.Contains((a,b))&&!segments.Contains((b,a)))return false;
   float low=Mathf.Min(a.y,b.y)-.7f;int count=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.2f));
   for(int i=0;i<=count;i++)for(int side=-1;side<=1;side++){
    float t=(float)i/count;var p=Vector3.Lerp(a,b,t)+Vector3.Lerp(rightA,rightB,t)*(.64f*side);
    if(!plan.Coordinates(p,out int r,out int c,out int z))throw new InvalidOperationException("支撑路基超出地图。");
    var key=(r,c,z);
    if(!dryHeights.TryGetValue(key,out float height)){
     var cell=field.Sample(r,c,z);
     if(cell.water)throw new InvalidOperationException("该支撑路基遇到水面，应配置桥梁而非填平湖河。");
     height=cell.height;dryHeights.Add(key,height);
    }
    low=Mathf.Min(low,height-.12f);
   }
   bottom=low;return true;
  }
 }
}
