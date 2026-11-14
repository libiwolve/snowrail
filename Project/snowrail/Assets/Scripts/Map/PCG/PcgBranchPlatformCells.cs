using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.Map.PCG
{
    // Semantic access cells only: shared by event regions and location queries, never placement masks.
    internal static class PcgBranchPlatformCells
    {
        public static Dictionary<int,PcgPlaceInfo> Build(MapData map)
        {
            var result=new Dictionary<int,PcgPlaceInfo>();
            foreach(var branch in map.Branches){
                var appearance=branch.Configuration.destination;
                var place=map.Layout.Places.Single(p=>p.Appearance==appearance);
                var root=appearance.prefab.transform;
                var matrix=Matrix4x4.TRS(appearance.position,Quaternion.Euler(appearance.rotation),Vector3.one);
                var points=branch.LocalPoints.ToArray();
                var curve=new TrainRailSpline(points,branch.Document.step,1,0,0,0);
                foreach(var platform in appearance.prefab.GetComponentsInChildren<PcgPlatformRegion>(true)){
                    if(!platform.enabled)continue;
                    platform.GetEnds(root,out var a,out var b);a=matrix.MultiplyPoint3x4(a);b=matrix.MultiplyPoint3x4(b);
                    float start=curve.Project(a),end=curve.Project(b);
                    var p=curve.PositionAt(start);var q=curve.PositionAt(end);
                    if(Vector2.Distance(new Vector2(a.x,a.z),new Vector2(p.x,p.z))>platform.maximumRailGap||
                       Vector2.Distance(new Vector2(b.x,b.z),new Vector2(q.x,q.z))>platform.maximumRailGap||Mathf.Abs(end-start)<.1f)
                        throw new InvalidOperationException("站台侧沿未与目的地支线对应："+place.PlaceId);
                    float lo=Mathf.Min(start,end),hi=Mathf.Max(start,end),s=0;
                    var ids=new HashSet<int>();
                    for(int i=1;i<points.Length&&s<hi;i++){
                        float length=Vector3.Distance(points[i-1],points[i]);
                        if(length>.0001f&&s+length>=lo)
                            PcgStationRegionCells.AddSegment(map,Vector3.Lerp(points[i-1],points[i],(lo-s)/length),
                                Vector3.Lerp(points[i-1],points[i],(hi-s)/length),ids);
                        s+=length;
                    }
                    if(ids.Count==0)throw new InvalidOperationException("站台对应轨道没有可用干地格："+place.PlaceId);
                    foreach(int id in ids){
                        if(map.Layout.TryGetPlaceAtCell(id,out var owner)&&owner.PlaceId!=place.PlaceId||
                           result.TryGetValue(id,out owner)&&owner.PlaceId!=place.PlaceId||map.Layout.LevelAt(id)>0)
                            throw new InvalidOperationException("站台区域与其他地点重叠："+id);
                        result[id]=place;
                    }
                }
            }
            return result;
        }
    }
}
