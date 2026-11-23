using System;
using UnityEngine;

namespace Snowrail.Map.Regions {
 public static class SandboxOpeningView {
  public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform parent){
   var opening=plan.opening;if(opening==null||string.IsNullOrEmpty(opening.settlementId))return;
   if(!profile.openingArt)throw new InvalidOperationException("保存的开头布局缺少模型配置。");
   foreach(var a in opening.anchors){
    if(a.role=="lake"||!plan.Coordinates(a.position,out int owner,out _,out _)||owner!=region)continue;
    var go=UnityEngine.Object.Instantiate(profile.openingArt.Resolve(a.role),parent);
    go.name=a.id+" ["+opening.settlementId+"]";
    go.transform.SetPositionAndRotation(a.position,Quaternion.Euler(0,a.yaw,0));
   }
   var tread=new AtlasMesh();
   foreach(var path in opening.paths??Array.Empty<SandboxOpeningPath>())for(int i=1;i<path.points.Length;i++){
    var p=path.points[i];if(!plan.Coordinates(p,out int owner,out _,out _)||owner!=region)continue;
    var direction=p-path.points[i-1];direction.y=0;if(direction.sqrMagnitude<.001f)continue;
    var turn=Quaternion.LookRotation(direction);var shift=turn*Vector3.right*((i%2==0?1:-1)*.13f);
    tread.Box(p+shift+Vector3.up*.018f,new Vector3(.15f,.018f,.30f),turn);
   }
   tread.Build("聚落旧足迹 · 站台与湖岸",parent,profile.wildHouseholds.packedYardSnow);
   SandboxLakeAccessView.Build(plan,profile,region,parent);
  }
 }
}
