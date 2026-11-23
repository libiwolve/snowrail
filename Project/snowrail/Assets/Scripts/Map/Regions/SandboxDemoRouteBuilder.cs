using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Regions {
 // An explicit authored overlay. Original geography, damage and player memory are never edited.
 public static class SandboxDemoRouteBuilder {
  public const string EdgeId="demo-nuclear-south",FishingId="demo-lake-fishing";
  public static RegionAtlasPlan Build(RegionAtlasPlan source,RegionAtlasProfile profile,SandboxDemoRouteProfile config){
   if(source==null||!profile||!config||source.worldId!=config.sourceWorldId)throw new InvalidOperationException("演示路线与源世界不匹配。");
   if(config.craterClearance<14||config.plumeDistance<=config.craterClearance||config.maximumGrade<=0||config.maximumGrade>.4f||config.curveCut<1||config.maximumEarthwork<=0||config.minimumTurnRadius<3||config.smoothingPasses<20||config.smoothingPasses>1200||config.junctionCut<8||config.junctionCut>20)throw new InvalidOperationException("演示路线参数无效。");
   var plan=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(source));var network=plan.railNetwork;
   if(config.useExistingRoute){
    if(config.journeyEdges==null||config.journeyEdges.Length==0)throw new InvalidOperationException("开局线路为空。");
    if(config.industrialCenterOffset!=Vector3.zero){
     var site=plan.sites.Single(v=>v.id==config.departureSiteId);
     var position=site.railPosition+config.industrialCenterOffset;
     if(!plan.Coordinates(position,out int region,out _,out _))throw new InvalidOperationException("工业区越界。");
     position.y=plan.nature.Height(position);site.position=position;site.regionIndex=region;
     var field=new RegionAtlasField(plan,profile);
     for(float z=-site.radius;z<=site.radius;z+=1)for(float x=-site.radius;x<=site.radius;x+=1){
      if(x*x+z*z>site.radius*site.radius)continue;
      if(!plan.Coordinates(position+new Vector3(x,0,z),out int ri,out int c,out int row)||field.Sample(ri,c,row).water)
       throw new InvalidOperationException("工业区建筑净空进入水面或越界。");
     }
    }
    AddFishing(plan,profile,config);SandboxDemoBranch.Apply(plan,profile,config);
    if(config.coalAccess)SandboxCoalAccessBuilder.Apply(plan,profile,config.coalAccess);
    if(config.opening)SandboxOpeningPlanner.Apply(plan,profile,config);
    Stamp(plan,source.worldId);return plan;
   }
   var original=network.edges.Single(e=>e.id==config.damagedEdgeId);var impact=plan.impacts.Single(i=>i.id==config.impactId);
   var fallout=plan.fallout.zones.Single(z=>z.sourceId==config.impactId);
   var start=original.points[0];var end=original.points.Last();
   var waypoint=impact.position+new Vector3(fallout.wind.x,0,fallout.wind.y)*config.plumeDistance;waypoint.y=plan.nature.Height(waypoint);
   // Stay south of the old through line: a detour must not silently create an unmodelled diamond crossing.
   bool South(Vector3 p,float width){
     float t=Mathf.Clamp01((p.x-end.x)/(start.x-end.x));float boundary=Mathf.Lerp(end.z,start.z,t);
     for(int i=1;i<original.points.Length;i++){
      var u=original.points[i-1];var v=original.points[i];if(p.x<Mathf.Min(u.x,v.x)||p.x>Mathf.Max(u.x,v.x)||Mathf.Abs(v.x-u.x)<.0001f)continue;
      boundary=Mathf.Min(boundary,Mathf.Lerp(u.z,v.z,(p.x-u.x)/(v.x-u.x)));
     }
     float margin=width*Mathf.Sin(Mathf.PI*t);return p.z<=boundary-margin+.01f;
   }
   bool Clear(Vector3 a,Vector3 b){
    return AtlasTransportPlanner.ClearsSettlements(plan,a,b)&&Distance(impact.position,a,b)>=config.craterClearance&&Mathf.Abs(a.y-b.y)/Mathf.Max(.001f,Flat(a,b))<=config.maximumGrade+.0001f&&SouthSegment(a,b,1);
   }
   bool SouthSegment(Vector3 a,Vector3 b,float width){int count=Mathf.Max(1,Mathf.CeilToInt(Flat(a,b)));for(int i=0;i<=count;i++)if(!South(Vector3.Lerp(a,b,(float)i/count),width))return false;return true;}
   bool SearchClear(Vector3 a,Vector3 b)=>Clear(a,b)&&Distance(impact.position,a,b)>=config.craterClearance+2&&SouthSegment(a,b,5);
   Vector3[] Search(Vector3 a,Vector3 b)=>AtlasTransportPlanner.NetworkConnection(plan,profile.routeRules,a,b,Vector3.zero,Vector3.zero,SearchClear);
   bool Shortcut(Vector3 a,Vector3 b){
    if(!SearchClear(a,b))return false;
    int count=Mathf.Max(1,Mathf.CeilToInt(Flat(a,b)/2));for(int i=1;i<count;i++){
     var p=Vector3.Lerp(a,b,(float)i/count);if(Mathf.Abs(plan.nature.Height(p)-p.y)>config.maximumEarthwork)return false;
    }return true;
   }
   var first=Simplify(Search(start,waypoint),Shortcut);var second=Simplify(Search(waypoint,end),Shortcut);
   var controls=first.Concat(second.Skip(1)).ToArray();Vector3[] route=null;
   string rejection="";
   foreach(float cut in new[]{config.curveCut,config.curveCut*.75f,config.curveCut*.5f,1f}){
    var rounded=SandboxDemoRailCurve.Smooth(AtlasRailGeometry.RoundLimited(cut,controls),config.minimumTurnRadius,config.smoothingPasses);SandboxDemoRailCurve.Grade(rounded,config.maximumGrade);
    if(Enumerable.Range(1,rounded.Length-1).All(i=>Clear(rounded[i-1],rounded[i]))){route=rounded;break;}
    int fail=Enumerable.Range(1,rounded.Length-1).First(i=>!Clear(rounded[i-1],rounded[i]));var a=rounded[fail-1];var b=rounded[fail];
    rejection+=$" cut={cut} at={a}->{b} grade={Mathf.Abs(a.y-b.y)/Mathf.Max(.001f,Flat(a,b))} crater={Distance(impact.position,a,b)} south={South(a,1)}/{South(b,1)} settlement={AtlasTransportPlanner.ClearsSettlements(plan,a,b)};";
   }
   if(route==null)throw new InvalidOperationException("圆滑后的绕坑线不满足坡度或净空："+rejection);
   if(!config.opening&&!route.Any(p=>AtlasFalloutRules.Read(plan,p,-1,false,out _,out _)==PcgRadiationBand.Caution))throw new InvalidOperationException("绕坑线未经过真实沉降区。");
   network.edges=network.edges.Concat(new[]{new AtlasRailEdge{id=EdgeId,fromNodeId=original.fromNodeId,toNodeId=original.toNodeId,role=AtlasRailRole.Link,demandIds=new[]{"demo-emergency-detour"},points=route}}).ToArray();
   plan.supportedRailEdges=(plan.supportedRailEdges??Array.Empty<string>()).Concat(new[]{EdgeId}).Distinct().ToArray();
   network.demands=network.demands.Concat(new[]{new AtlasRailDemand{id="demo-emergency-detour",fromSiteId="site-n6800",toSiteId="site-n6485",role=AtlasRailRole.Link,reason="演示段：绕过核坑断线的应急联络线",length=RegionAtlasPlan.Length(route),constructionCost=0}}).ToArray();
   // Recompute only the two affected turn sets, preserving every unrelated authored junction and station.
   var affected=new[]{original.fromNodeId,original.toNodeId};
   var replacements=affected.Select(node=>SandboxDemoRailCurve.Junction(plan,node,config.junctionCut,config.maximumGrade)).ToArray();
   network.junctions=network.junctions.Where(j=>!affected.Contains(j.nodeId)).Concat(replacements).ToArray();
   if(config.opening)SandboxOpeningRail.Apply(plan,config);
   foreach(var pair in new[]{(original.toNodeId,"edge-11",EdgeId),(original.fromNodeId,EdgeId,"edge-3")}){
    var turn=AtlasNetworkJunctions.Turn(network,pair.Item1,pair.Item2,pair.Item3);
    if(SandboxDemoRailCurve.MinimumRadius(turn)<config.minimumTurnRadius)throw new InvalidOperationException("演示方向的岔口半径不足："+pair.Item1+" radius="+SandboxDemoRailCurve.MinimumRadius(turn)+" cut="+config.junctionCut);
   }
   AddFishing(plan,profile,config);
   SandboxDemoBranch.Apply(plan,profile,config);
   if(config.coalAccess)SandboxCoalAccessBuilder.Apply(plan,profile,config.coalAccess);
   if(config.opening)SandboxOpeningPlanner.Apply(plan,profile,config);
   Stamp(plan,source.worldId);
   return plan;
  }
  static void Stamp(RegionAtlasPlan plan,string sourceId){
   using(var hash=SHA256.Create())plan.worldId=sourceId+"-demo-"+BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)))).Replace("-","").Substring(0,8);
   plan.railNetwork.sourceWorldId=plan.worldId;
  }
  static Vector3[] Simplify(Vector3[] points,Func<Vector3,Vector3,bool> clear){
   var result=new List<Vector3>{points[0]};int i=0;while(i<points.Length-1){int next=i+1;for(int j=points.Length-1;j>i+1;j--)if(clear(points[i],points[j])){next=j;break;}result.Add(points[next]);i=next;}return result.ToArray();
  }
  static void AddFishing(RegionAtlasPlan plan,RegionAtlasProfile profile,SandboxDemoRouteProfile config){
   var field=new RegionAtlasField(plan,profile);
   if(!plan.Coordinates(config.waterPosition,out int r,out int col,out int row)||!plan.Coordinates(config.bankPosition,out int br,out int bc,out int bz)||r!=br)throw new InvalidOperationException("湖岸候选越界。");
   var water=field.Sample(r,col,row);var dry=field.Sample(br,bc,bz);var p=plan.CellPosition(r,col,row,water.height);var bank=plan.CellPosition(br,bc,bz,dry.height);
   var band=AtlasFalloutRules.Read(plan,p,water.natureCell,true,out _,out bool unsafeWater);
   if(!water.water||!water.frozen||!plan.nature.cells[water.natureCell].lake||dry.water||dry.tree||!string.IsNullOrEmpty(dry.siteId)||!string.IsNullOrEmpty(dry.traceId)||!string.IsNullOrEmpty(dry.impactId)||Mathf.Abs(dry.height-water.height)>1.25f||unsafeWater||band!=PcgRadiationBand.OutsideLocalZone)throw new InvalidOperationException("湖岸不满足当前水文、占地或污染条件。");
   int bit=Array.IndexOf(plan.nature.resourceIds,"fish");if(bit<0)throw new InvalidOperationException("世界缺少鱼资源定义。");
   var fish=plan.nature.cells.Where(c=>(c.resources&(1<<bit))!=0&&Flat(c.position,p)<=16).OrderBy(c=>Flat(c.position,p)).FirstOrDefault();if(fish==null)throw new InvalidOperationException("湖岸没有鱼资源依据。");
   int width=plan.regionColumns*plan.cellColumns;
   plan.iceFishing=plan.iceFishing.Concat(new[]{new AtlasIceFish{id=FishingId,siteId="",regionIndex=r,centerCell=(plan.regions[r].z*plan.cellRows+row)*width+plan.regions[r].x*plan.cellColumns+col,bankCell=(plan.regions[br].z*plan.cellRows+bz)*width+plan.regions[br].x*plan.cellColumns+bc,sourceCell=water.natureCell,fishSource=fish.id,position=p,bank=bank,radius=profile.iceFish.openingRadius*plan.hexRadius,yaw=Quaternion.LookRotation(bank-p).eulerAngles.y}}).ToArray();
  }
  public static float Flat(Vector3 a,Vector3 b){a.y=b.y=0;return Vector3.Distance(a,b);}
  public static float Distance(Vector3 p,Vector3 a,Vector3 b){p.y=a.y=b.y=0;var d=b-a;return Vector3.Distance(p,a+d*Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(.000001f,d.sqrMagnitude)));}
 }
}
