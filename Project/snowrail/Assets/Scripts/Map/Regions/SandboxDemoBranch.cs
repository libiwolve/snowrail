using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // One short, rejoining choice in the authored demo. Both arms are real shared rail geometry.
 public static class SandboxDemoBranch {
  public const string Split="demo-choice-split",Merge="demo-choice-merge";
  public const string Continuation="demo-choice-continuation",Main="demo-choice-main",Alternative="demo-choice-outer";
  public static bool Exists(RegionAtlasPlan plan)=>plan.railNetwork.nodes.Any(n=>n.id==Split);
  public static void Apply(RegionAtlasPlan plan,RegionAtlasProfile profile,SandboxDemoRouteProfile config){
   if(!config.singleDemoChoice||Exists(plan))return;
   var network=plan.railNetwork;var edge=network.edges.Single(e=>e.id==config.choiceEdgeId);
   if(network.hazards.Any(h=>h.edgeId==edge.id))throw new InvalidOperationException("短岔路不能拆分已有断轨线路。");
   var original=edge.points;float length=RegionAtlasPlan.Length(original),from=config.choiceStartArc,to=config.choiceEndArc;
   if(from<=config.junctionCut+2||to-from<30||to>=length-config.junctionCut-2)throw new InvalidOperationException("演示短岔路缺少共轨或选路距离。");
   var middle=AtlasNetworkJunctions.Slice(original,from,to);Vector3[] alternative=null;var field=new RegionAtlasField(plan,profile);
   // Try both sides and reject land/water, settlement, damage and excessive earthworks.
   string rejected="";
   foreach(float sign in new[]{1f,-1f}){
    var chord=middle.Last()-middle[0];chord.y=0;var side=Vector3.Cross(chord.normalized,Vector3.up);
    int count=Mathf.CeilToInt((to-from)/.5f);var candidate=new Vector3[count+1];bool clear=true;
    for(int i=0;i<=count;i++){
     float t=i/(float)count,arc=Mathf.Lerp(from,to,t);var p=AtlasRailGeometry.At(original,arc);
     p+=side*(sign*config.choiceWidth*Mathf.Pow(Mathf.Sin(Mathf.PI*t),2));candidate[i]=p;
     if(!plan.Coordinates(p,out int region,out int col,out int row)||field.Sample(region,col,row).water||Mathf.Abs(plan.nature.Height(p)-p.y)>config.maximumEarthwork){if(clear)rejected+=$" terrain {p} earth={Mathf.Abs(plan.nature.Height(p)-p.y)};";clear=false;}
     if(i>0&&!AtlasTransportPlanner.ClearsSettlements(plan,candidate[i-1],p)){if(clear)rejected+=" settlement;";clear=false;}
     if(plan.impacts.Any(impact=>SandboxDemoRouteBuilder.Flat(p,impact.position)<config.craterClearance)){if(clear)rejected+=" crater;";clear=false;}
     if(plan.traces.Any(v=>SandboxDemoRouteBuilder.Flat(p,v.position)<v.radius+2.8f)||plan.linePoles.Any(v=>SandboxDemoRouteBuilder.Flat(p,v.foot)<1.4f)){if(clear)rejected+=" landmark/pole;";clear=false;}
     foreach(var other in network.edges.Where(e=>e!=edge))for(int k=1;k<other.points.Length;k++)
      if(SandboxDemoRouteBuilder.Distance(p,other.points[k-1],other.points[k])<3){if(clear)rejected+=" crossing "+other.id+";";clear=false;}
    }
    candidate[0]=middle[0];candidate[count]=middle.Last();
    float radius=SandboxDemoRailCurve.MinimumRadius(candidate);
    if(!clear||radius<config.minimumTurnRadius){rejected+=" radius="+radius+";";continue;}
    if(Enumerable.Range(1,count).Any(i=>Mathf.Abs(candidate[i].y-candidate[i-1].y)/Mathf.Max(.001f,SandboxDemoRouteBuilder.Flat(candidate[i],candidate[i-1]))>config.maximumGrade+.0001f)){rejected+=" grade;";continue;}
    alternative=candidate;break;
   }
   if(alternative==null)throw new InvalidOperationException("短岔路未通过检查："+rejected);
   string oldTo=edge.toNodeId;
   string low=config.choiceReverse?Merge:Split,high=config.choiceReverse?Split:Merge;
   edge.toNodeId=low;edge.points=AtlasNetworkJunctions.Slice(original,0,from);
   AtlasRailEdge New(string id,string a,string b,Vector3[] points)=>new AtlasRailEdge{id=id,fromNodeId=a,toNodeId=b,points=points,role=AtlasRailRole.Link,demandIds=edge.demandIds};
   network.nodes=network.nodes.Concat(new[]{new AtlasRailNode{id=low,position=middle[0]},new AtlasRailNode{id=high,position=middle.Last()}}).ToArray();
   network.edges=network.edges.Concat(new[]{New(Main,low,high,middle),New(Alternative,low,high,alternative),New(Continuation,high,oldTo,AtlasNetworkJunctions.Slice(original,to,length))}).ToArray();
   foreach(var junction in network.junctions.Where(j=>j.nodeId==oldTo))foreach(var turn in junction.turns){
    if(turn.firstEdgeId==edge.id)turn.firstEdgeId=Continuation;if(turn.secondEdgeId==edge.id)turn.secondEdgeId=Continuation;
   }
   plan.supportedRailEdges=plan.supportedRailEdges.Concat(new[]{Main,Alternative,Continuation}).Distinct().ToArray();
   foreach(var demand in network.demands.Where(d=>d.edgeIds!=null&&d.edgeIds.Contains(edge.id)))demand.edgeIds=demand.edgeIds.SelectMany(id=>id==edge.id?new[]{edge.id,Main,Alternative,Continuation}:new[]{id}).ToArray();
  }
 }
}
