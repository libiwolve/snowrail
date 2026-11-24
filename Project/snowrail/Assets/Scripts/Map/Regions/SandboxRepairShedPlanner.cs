using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // Uses the same itinerary as the mover. Does not create rails or change the source atlas.
 public static class SandboxRepairShedPlanner {
  public static void Apply(RegionAtlasPlan plan,RegionAtlasProfile profile,SandboxDemoRouteProfile route){
   var config=route.opening?route.opening.repairShed:null;
   if(!config)return;
   if(!config.prefab||config.designCars<2||config.designSpacing<=0||config.designCarLength<=0||
      config.departureAdvance<0||config.centreBehindHead<0||config.footprint.x<=0||config.footprint.y<=0||
      config.footprint.y<config.designSpacing*(config.designCars-1)+config.designCarLength)
    throw new InvalidOperationException("首站修车棚缺少模型或不能容纳配置中的目标编组。");
   if(plan.opening==null)throw new InvalidOperationException("修车棚需要已生成的首站布局。");
   var trip=SandboxDemoItinerary.Build(plan,route,profile.routeRules.stopBeforeGap);
   float head=trip.departureArc+config.departureAdvance;
   if(head-config.designSpacing*(config.designCars-1)-config.designCarLength*.5f<0||head+config.designCarLength*.5f>=trip.route.stopArc)
    throw new InvalidOperationException("首站修车棚停车位置超出实际线路。");
   var line=trip.route.points;
   var centre=AtlasRailGeometry.At(line,head-config.centreBehindHead);
   var forward=AtlasRailGeometry.At(line,head)-AtlasRailGeometry.At(line,head-config.designSpacing*(config.designCars-1));forward.y=0;
   if(forward.sqrMagnitude<.001f)throw new InvalidOperationException("修车棚不能确定编组方向。");
   var rotation=Quaternion.LookRotation(forward);
   var field=new RegionAtlasField(plan,profile);
   Vector3 Ground(Vector3 p){
    if(!plan.Coordinates(p,out int r,out int c,out int row))throw new InvalidOperationException("修车棚入口或柱脚越界。");
    var cell=field.Sample(r,c,row);if(cell.water)throw new InvalidOperationException("修车棚入口或柱脚进入水面；请修改配方中的停车偏移。");
    p.y=cell.height;return p;
   }
   // The authored model includes terrain-specific feet. Reject it if its placement no longer fits.
   var supports=config.prefab.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name=="Pillar"&&f.sharedMesh).ToArray();
   if(supports.Length==0)throw new InvalidOperationException("修车棚模型缺少 Pillar 支撑网格，无法验证柱脚接地。");
   foreach(var f in supports){
    var b=f.sharedMesh.bounds;var matrix=config.prefab.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
    var foot=centre+rotation*matrix.MultiplyPoint3x4(new Vector3(b.center.x,b.min.y,b.center.z));
    var ground=Ground(foot);
    if(foot.y>ground.y+.03f||ground.y-foot.y>.4f)throw new InvalidOperationException("修车棚柱脚与当前地面不匹配；请更新源模型后再生成。");
   }
   var entrance=Ground(centre+rotation*config.entranceOffset);
   var layout=new SandboxRepairShedLayout{position=centre,yaw=rotation.eulerAngles.y,entrance=entrance,
    departureAdvance=config.departureAdvance,footprint=config.footprint,vegetationMargin=config.vegetationMargin};
   var anchor=plan.opening.anchors.Single(a=>a.id=="A3-repair");
   anchor.position=centre;anchor.yaw=layout.yaw;anchor.role="rail-repair";anchor.radius=config.footprint.magnitude*.5f;
   var oldPath=plan.opening.paths.Single(p=>p.id=="A-platform-yard");
   var end=oldPath.points.Last();var points=new List<Vector3>();
   int count=Mathf.CeilToInt(SandboxDemoRouteBuilder.Flat(entrance,end)/.6f);
   for(int i=0;i<=count;i++)points.Add(Ground(Vector3.Lerp(entrance,end,i/(float)Mathf.Max(1,count))));
   oldPath.points=points.ToArray();plan.opening.repairShed=layout;
   plan.opening.revision=Mathf.Max(plan.opening.revision,3);
  }
 }
}
