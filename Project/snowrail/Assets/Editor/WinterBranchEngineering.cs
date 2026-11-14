using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Globalization;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    internal static class WinterBranchEngineering
    {
        [Serializable] public sealed class Span { public float from,to,minimumWaterOpening; }
        public sealed class Result
        {
            public readonly List<Mesh> meshes=new List<Mesh>();
            public readonly List<Span> spans=new List<Span>();
            public readonly List<PcgSiteZone> zones=new List<PcgSiteZone>();
            public readonly List<Bounds> physicalFootprints=new List<Bounds>();
            public int segments;public float maximumGroundAboveSeat;
        }
        public static Result Build(PcgBranchPresentation config,TrainRailSpline spline,IMapSurface surface,float offset)
        {
            var profile=config.world.railEngineering;var map=surface.Map;
            float step=.25f,half=profile.roadbedFootHalfWidth;int count=Mathf.CeilToInt(spline.Length/step);
            var wet=new bool[count];var result=new Result();
            var defects=new List<string>();var rows=new List<string>{"s,x,z,ground,seat,above,cell,wet,destinationReserved"};
            Vector3[] Foot(float s0,float s1,float width)
            {
                var a=spline.PositionAt(s0);var b=spline.PositionAt(s1);var sa=PcgBridgeGeometry.Side(spline,s0);var sb=PcgBridgeGeometry.Side(spline,s1);
                return new[]{a-sa*width,a+sa*width,b+sb*width,b-sb*width};
            }
            for(int i=0;i<count;i++)wet[i]=PcgRailFootprint.ConvexCells(map,Foot(i*step,Mathf.Min(spline.Length,(i+1)*step),profile.deckHalfWidth))
                .Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake);
            for(int i=0;i<count;i++)if(wet[i])
            {
                int first=i;while(i+1<count&&wet[i+1])i++;
                var span=new Span{from=Mathf.Max(0,first*step-1),to=Mathf.Min(spline.Length,(i+1)*step+1),minimumWaterOpening=float.PositiveInfinity};
                if(result.spans.Count>0&&result.spans.Last().to>=span.from)result.spans.Last().to=span.to;else result.spans.Add(span);
            }
            var builder=new JourneyArtGeometry.Builder();int inChunk=0;
            for(int i=0;i<count;i++)
            {
                float s0=i*step,s1=Mathf.Min(spline.Length,(i+1)*step),middle=(s0+s1)*.5f;
                var span=result.spans.FirstOrDefault(v=>middle>=v.from&&middle<=v.to);
                float width=span!=null?profile.deckHalfWidth:profile.roadbedTopHalfWidth;
                var top=Foot(s0,s1,width);
                float seat=offset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight+(span==null?profile.roadbedSleeperSeat:0);
                for(int k=0;k<4;k++)top[k].y+=seat;
                float minGround=float.PositiveInfinity;
                foreach(var point in new[]{top[0],top[1],top[2],top[3],spline.PositionAt(middle)})
                {
                    if(!surface.TrySample(point.x,point.z,out float ground))throw new InvalidOperationException("支线路基超出共同地表。");
                    minGround=Mathf.Min(minGround,ground);
                    var c=SettlementCompositionBaker.CellAt(map,point.x,point.z);
                    if(span!=null&&(c.HasWater||c.IsLake))
                        span.minimumWaterOpening=Mathf.Min(span.minimumWaterOpening,spline.PositionAt(middle).y+seat-config.bridgeDeckDepth-ground);
                    if(span==null)
                    {
                        float above=ground-(spline.PositionAt(middle).y+seat);result.maximumGroundAboveSeat=Mathf.Max(result.maximumGroundAboveSeat,above);
                        if(above>.035f)rows.Add(string.Format(CultureInfo.InvariantCulture,"{0:R},{1:R},{2:R},{3:R},{4:R},{5:R},{6},{7},{8}",middle,point.x,point.z,ground,spline.PositionAt(middle).y+seat,above,c.Index,c.HasWater,config.destination.reservedCells.Contains(c.Index)));
                    }
                }
                float depth=span!=null?config.bridgeDeckDepth:Mathf.Max(.05f,Mathf.Max(top[0].y,top[2].y)-minGround+profile.roadbedEmbed);
                PcgRailSurfaceGeometry.Prism(builder,top[0],top[1],top[2],top[3],depth,span!=null?profile.deck:profile.roadbed);
                var b=new Bounds((top[0]+top[2])*.5f,Vector3.zero);foreach(var v in Foot(s0,s1,config.forestClearanceHalfWidth))b.Encapsulate(v);
                result.zones.Add(new PcgSiteZone{purpose=span!=null?"粮运跨水桥面净空":"粮运轨道路基净空",bounds=b});
                var physical=new Bounds((top[0]+top[2])*.5f,Vector3.zero);foreach(var v in Foot(s0,s1,span!=null?profile.deckHalfWidth:half))physical.Encapsulate(v);
                result.physicalFootprints.Add(physical);
                result.segments++;inChunk++;
                if(inChunk>=256||i==count-1){result.meshes.Add(builder.Mesh("BranchRoadbed"+result.meshes.Count.ToString("D3")));builder=new JourneyArtGeometry.Builder();inChunk=0;}
            }
            if(rows.Count>1)defects.Add("路基侵入"+(rows.Count-1)+"个横向采样，最大"+result.maximumGroundAboveSeat+"m");
            foreach(var span in result.spans)
                if(float.IsInfinity(span.minimumWaterOpening)||span.minimumWaterOpening<config.bridgeWaterOpening)
                    defects.Add("桥底通水不足：s="+span.from+".."+span.to+", opening="+span.minimumWaterOpening);
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            if(!string.IsNullOrWhiteSpace(output))
            {
                File.WriteAllLines(Path.Combine(output,"engineering-defects.csv"),rows);
                File.WriteAllText(Path.Combine(output,"crossings.json"),"["+string.Join(",",result.spans.Select(v=>JsonUtility.ToJson(v)))+"]");
            }
            if(defects.Count>0){foreach(var mesh in result.meshes)UnityEngine.Object.DestroyImmediate(mesh);throw new InvalidOperationException(string.Join("; ",defects));}
            foreach(var span in result.spans)foreach(float s in new[]{span.from,span.to})
            {
                var foot=Foot(Mathf.Max(0,s-.2f),Mathf.Min(spline.Length,s+.2f),profile.deckHalfWidth);
                var ids=PcgRailFootprint.ConvexCells(map,foot);
                if(ids.Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake))throw new InvalidOperationException("桥台占水，需要延长桥跨：s="+s);
                float bottom=float.PositiveInfinity;
                foreach(var point in foot){surface.TrySample(point.x,point.z,out float ground);bottom=Mathf.Min(bottom,ground-profile.surfaceEmbed);}
                float top=spline.PositionAt(s).y+offset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight-config.bridgeDeckDepth+.01f;
                if(bottom>=top)continue;
                for(int k=0;k<4;k++)foot[k].y=top;
                var abutment=new JourneyArtGeometry.Builder();PcgRailSurfaceGeometry.Prism(abutment,foot[0],foot[1],foot[2],foot[3],top-bottom,profile.supports);
                result.meshes.Add(abutment.Mesh("BranchAbutment"+result.meshes.Count.ToString("D3")));
            }
            return result;
        }
    }
}
