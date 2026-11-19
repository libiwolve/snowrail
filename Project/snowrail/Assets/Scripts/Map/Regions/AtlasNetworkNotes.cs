using System;
using System.Collections.Generic;
using System.Linq;

namespace Snowrail.Map.Regions
{
    // Read only the player's saved knowledge. Displaying the notebook never reveals a new edge.
    public static class AtlasNetworkNotes
    {
        public static List<string> Read(RegionAtlasPlan plan,AtlasJourneyMemory memory){
            var result=new List<string>();
            if(plan?.railNetwork==null||memory?.knownNetworkEdges==null)return result;
            foreach(string id in memory.knownNetworkEdges.Distinct()){
                var edge=plan.railNetwork.edges.FirstOrDefault(e=>e.id==id);if(edge==null)continue;
                bool exact=false;
                foreach(var h in plan.railNetwork.hazards.Where(h=>h.edgeId==id)){
                    string key=AtlasNetworkReports.ReportId(h.id);
                    if(!AtlasNetworkReports.KnowsHazard(memory,h.id,key))continue;
                    var report=memory.readNetworkReports?.Contains(key)==true?Array.Find(plan.reports,r=>r.id==key):null;
                    exact=true;
                    if(report!=null){result.Add(AtlasNetworkReports.Text(plan,report));continue;}
                    var point=AtlasRailGeometry.At(edge.points,(h.fromArc+h.toArc)*.5f);
                    if(!plan.Coordinates(point,out int region,out _,out _))throw new InvalidOperationException("已发现的断路位置不在地图内。");
                    result.Add(plan.regions[region].name+" · 现场观察\n"+Observed(h.kind)+"。这条线路不能穿越。");
                }
                if(!exact)result.Add("旧路况 · 这条线路存在阻断，具体位置未记录。");
            }
            return result;
        }
        static string Observed(AtlasNetworkHazardKind kind){
            switch(kind){
                case AtlasNetworkHazardKind.NuclearGap:return "坑沿钢轨被撕断，对岸仍有残轨";
                case AtlasNetworkHazardKind.CollapsedBridge:return "河上桥跨坠落，两岸铁路被缺口隔开";
                case AtlasNetworkHazardKind.Landslide:return "山坡落石覆盖铁路，碎石间露出残轨";
                case AtlasNetworkHazardKind.Cliff:return "路基坍落，下方是陡坡深谷";
                default:throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }
}
