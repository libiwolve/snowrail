using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 public static class SandboxOpeningPlanner {
  public static void Apply(RegionAtlasPlan plan,RegionAtlasProfile profile,SandboxDemoRouteProfile config){
   var art=config.opening;
   var industrial=plan.sites.Single(s=>s.id==config.departureSiteId);
   var residential=plan.sites.Single(s=>s.id==config.destinationSiteId);
   industrial.name=art.settlementName+" · 工业区机修站";
   residential.name=art.settlementName+" · 湖畔居住区";
   // Preserve stable site IDs and natural resource evidence. District purpose is explicit below.
   var layout=new SandboxOpeningLayout{settlementId=art.settlementId,settlementName=art.settlementName,industrialSiteId=industrial.id,residentialSiteId=residential.id};
   var anchors=new List<SandboxOpeningAnchor>();
   void Add(string id,AtlasSite site,string role,Vector3 offset,float yaw,float radius){
    var prefab=art.Resolve(role);
    if(new Vector2(offset.x,offset.z).magnitude+radius>site.radius)throw new InvalidOperationException("开头建筑超出既有聚落净空："+id);
    var anchor=new SandboxOpeningAnchor{id=id,siteId=site.id,role=role,position=site.position+offset,yaw=yaw,radius=radius};
    if(site==industrial)SandboxOpeningClearance.RequireRailSpace(plan,anchor,prefab,art.industrialRailClearance);
    anchors.Add(anchor);
   }
   Add("A3-repair",industrial,"repair",new Vector3(-1,0,1.5f),0,3.4f);
   Add("A1-duty",industrial,"duty",new Vector3(3.7f,0,1.5f),0,1.7f);
   Add("A2-stores",industrial,"stores",new Vector3(3.5f,0,-3),0,1.8f);
   Add("B2-heating",residential,"heating",new Vector3(-3.7f,0,2),0,2.2f);
   Add("B3-home",residential,"home",new Vector3(3.2f,0,2.5f),0,2.0f);
   Add("B4-records",residential,"records",new Vector3(0,0,-3),0,2.0f);
   Add("B-house-west",residential,"home",new Vector3(-3.8f,0,-2.2f),0,1.9f);
   Add("B-house-east",residential,"home",new Vector3(3.6f,0,-2.4f),0,1.9f);
   // Remove only decorative edge props that would overlap this authored arrangement.
   plan.settlementEdges=plan.settlementEdges.Where(e=>e.siteId!=industrial.id&&e.siteId!=residential.id).ToArray();
   var field=new RegionAtlasField(plan,profile);
   var edges=plan.railNetwork.edges.Where(e=>config.journeyEdges.Contains(e.id)||e.id==SandboxDemoBranch.Continuation||e.id==SandboxDemoBranch.Main).ToArray();
   var impact=plan.impacts.Single(i=>i.id==config.impactId);
   var candidates=new List<(float score,Vector3[] line,float arc)>();
   foreach(var e in edges){float length=RegionAtlasPlan.Length(e.points);for(float at=18;at<length-18;at+=3)candidates.Add((SandboxDemoRouteBuilder.Flat(AtlasRailGeometry.At(e.points,at),impact.position),e.points,at));}
   bool placed=false;
   foreach(var c in candidates.OrderBy(v=>v.score)){
    var proposed=new List<SandboxOpeningAnchor>();
    for(int i=0;i<art.fenceSegments;i++){
     float at=c.arc+(i-(art.fenceSegments-1)*.5f)*3;
     if(at<3||at>RegionAtlasPlan.Length(c.line)-3)break;
     var p=AtlasRailGeometry.At(c.line,at);var forward=AtlasRailGeometry.At(c.line,at+1)-AtlasRailGeometry.At(c.line,at-1);forward.y=0;forward.Normalize();
     var side=Vector3.Cross(Vector3.up,forward);if(Vector3.Dot(impact.position-p,side)<0)side=-side;
     p+=side*art.fenceRailOffset;
     if(!plan.Coordinates(p,out int r,out int col,out int row))break;
     var cell=field.Sample(r,col,row);
     if(cell.water||!string.IsNullOrEmpty(cell.siteId)||!string.IsNullOrEmpty(cell.impactId)||plan.RailLines().Any(l=>Enumerable.Range(1,l.Length-1).Any(j=>SandboxDemoRouteBuilder.Distance(p,l[j-1],l[j])<4)))break;
     p.y=cell.height-.16f;
     if(proposed.Count>0&&Mathf.Abs(p.y-proposed.Last().position.y)>1.3f)break;
     proposed.Add(new SandboxOpeningAnchor{id="radiation-fence-"+i,siteId="",role=i%3==1?"warning":"fence",position=p,yaw=Quaternion.LookRotation(-side).eulerAngles.y,radius=1.7f});
    }
    if(proposed.Count==art.fenceSegments){anchors.AddRange(proposed);placed=true;break;}
   }
   if(!placed)throw new InvalidOperationException("沿途没有满足铁路与地形净空的污染围栏位置。");
   var fish=plan.iceFishing.Single(f=>f.id==SandboxDemoRouteBuilder.FishingId);
   anchors.Add(new SandboxOpeningAnchor{id="B5-lake",siteId=residential.id,role="lake",position=fish.bank,yaw=fish.yaw,radius=1});
   var paths=new List<SandboxOpeningPath>();
   void Path(string id,params Vector3[] points){
    var samples=new List<Vector3>();
    for(int k=1;k<points.Length;k++){
     int count=Mathf.CeilToInt(SandboxDemoRouteBuilder.Flat(points[k-1],points[k])/.8f);
     for(int i=0;i<count;i++){
      var p=Vector3.Lerp(points[k-1],points[k],i/(float)count);
      if(!plan.Coordinates(p,out int r,out int col,out int row))throw new InvalidOperationException("开头步道越界："+id);
      var cell=field.Sample(r,col,row);if(cell.water)throw new InvalidOperationException("开头步道进入水面："+id);
      p.y=cell.height;samples.Add(p);
     }
    }
    var end=points.Last();
    if(!plan.Coordinates(end,out int endRegion,out int endCol,out int endRow))throw new InvalidOperationException("开头步道终点越界："+id);
    var endCell=field.Sample(endRegion,endCol,endRow);if(endCell.water)throw new InvalidOperationException("开头步道终点进入水面："+id);
    end.y=endCell.height;samples.Add(end);
    paths.Add(new SandboxOpeningPath{id=id,points=samples.ToArray()});
   }
   Path("A-platform-yard",industrial.railPosition+Vector3.forward*3,industrial.position+new Vector3(0,0,-3),industrial.position+new Vector3(0,0,-1));
   if(art.residentialApproachOffsets.Length>0){
    var approach=art.residentialApproachOffsets.Select(p=>residential.position+new Vector3(p.x,0,p.y)).ToArray();
    Path("B-platform-square",new[]{residential.railPosition+Vector3.forward*3}.Concat(approach).ToArray());
    Path("B-records-door",approach[0],residential.position+new Vector3(art.recordsDoorOffset.x,0,art.recordsDoorOffset.y));
   }else Path("B-platform-square",residential.railPosition+Vector3.forward*3,residential.position+new Vector3(0,0,-6),residential.position+new Vector3(1.8f,0,-1));
   if(art.lakeAccessEnabled){
    layout.lakeAccess=SandboxLakeAccessPlanner.Build(plan,field,art,residential,fish.bank,anchors);
    layout.revision=2;
   }else Path("B-home-lake",residential.position+new Vector3(5.7f,0,0),residential.position+new Vector3(10,0,2),fish.bank);
   layout.paths=paths.ToArray();layout.anchors=anchors.ToArray();plan.opening=layout;
  }
 }
}
