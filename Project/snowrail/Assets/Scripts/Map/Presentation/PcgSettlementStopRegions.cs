using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Train;

namespace Snowrail.Map.Presentation
{
    // Semantic ownership only. Physical terrain, occupancy and exploration safety stay authoritative elsewhere.
    public static class PcgSettlementStopRegions
    {
        public static string ContentFingerprint(PcgSettlementRailStop[] stops)
        {
            if(stops==null||stops.Length==0)return "";
            string Settings(UnityEngine.Object value)=>Regex.Replace(JsonUtility.ToJson(value),"\"instanceID\"\\s*:\\s*-?[0-9]+","\"instanceID\":0");
            var parts=new List<string>();
            foreach(var stop in stops)
            {
                if(!stop||!stop.places||!stop.appearance)throw new InvalidOperationException("停靠区域缺少来源。");
                parts.Add(Settings(stop));parts.Add(Settings(stop.appearance));parts.Add(stop.places.ContentFingerprint);
            }
            return PcgPlaceSource.Hash(Encoding.UTF8.GetBytes(string.Join("\n",parts)));
        }

        internal static Dictionary<int,PcgPlaceInfo> Build(MapData map,RailCurveSource rail,PcgSettlementRailStop[] stops)
        {
            var result=new Dictionary<int,PcgPlaceInfo>();
            foreach(var stop in stops??Array.Empty<PcgSettlementRailStop>())
            {
                if(!stop||stop.curveHash!=rail.File.pHash||!map.Layout.TryGetPlace(stop.placeId,out var place)||place.CenterCell!=stop.settlementCell)
                    throw new InvalidOperationException("停靠区域与已登记地点或曲线不同源。");
                var curve=rail.Find(stop.pathId);if(curve==null)throw new InvalidOperationException("停靠区域缺少线路："+stop.pathId);
                var points=PcgBranchPresentation.Points(curve).Select(p=>p-rail.RootOffset).ToArray();
                var ids=new HashSet<int>();float s=0;
                for(int i=1;i<points.Length&&s<stop.platformEnd;i++)
                {
                    float length=Vector3.Distance(points[i-1],points[i]);
                    if(length>.0001f&&s+length>=stop.platformStart)
                        PcgStationRegionCells.AddSegment(map,Vector3.Lerp(points[i-1],points[i],(stop.platformStart-s)/length),
                            Vector3.Lerp(points[i-1],points[i],(stop.platformEnd-s)/length),ids);
                    s+=length;
                }
                if(ids.Count==0)throw new InvalidOperationException("站台对应轨道没有可用干地格："+stop.stationId);
                for(int i=1;i<stop.accessPath.Length;i++)PcgStationRegionCells.AddSegment(map,stop.accessPath[i-1],stop.accessPath[i],ids);
                foreach(int id in ids)
                {
                    if(map.Layout.TryGetPlaceAtCell(id,out var owner)&&owner.PlaceId!=place.PlaceId||
                        result.TryGetValue(id,out owner)&&owner.PlaceId!=place.PlaceId||map.Layout.LevelAt(id)>0)
                        throw new InvalidOperationException("停靠/入镇区域与其他地点重叠："+id);
                    result[id]=place;
                }
            }
            return result;
        }
    }
}
