using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Dry-land fill under the frozen rail. Never fills water or changes terrain or track height.</summary>
    public static class PcgRoadbedGeometry
    {
        [Serializable] public sealed class Segment {public float start,end,bottom;}
        public sealed class Part : IDisposable
        {
            public Mesh near,overview;public Segment[] segments;public int skippedWater,skippedCrossings;
            public void Dispose(){if(near)UnityEngine.Object.DestroyImmediate(near);if(overview)UnityEngine.Object.DestroyImmediate(overview);}
        }
        public static IEnumerable<Part> Build(TrainRailSpline spline,MapData map,float railTopOffset,PcgRailEngineeringProfile profile,PcgBridgeInput.Entry[] crossings)
        {
            profile.Validate();float chunkLength=profile.railSurface.chunkLength;
            var seams=crossings.SelectMany(c=>new[]{c.sStart,c.sEnd}).ToArray();
            int chunks=Mathf.CeilToInt(spline.Length/chunkLength);
            for(int chunk=0;chunk<chunks;chunk++)
            {
                float begin=chunk*chunkLength,end=Mathf.Min(spline.Length,begin+chunkLength);
                var cuts=PcgRailGeometryCuts.Along(spline,begin,end,profile.segmentLength,seams);
                var full=new JourneyArtGeometry.Builder();var overview=new JourneyArtGeometry.Builder();
                var segments=new List<Segment>();var result=new Part();
                for(int i=0;i<cuts.Length-1;i++)
                {
                    float s0=cuts[i],s1=cuts[i+1];
                    if(s1-s0<.00001f)continue;
                    // A shared endpoint belongs to both modules; only overlapping interiors exclude fill.
                    if(crossings.Any(c=>s1>c.sStart && s0<c.sEnd)){result.skippedCrossings++;continue;}
                    var a=spline.PositionAt(s0);var b=spline.PositionAt(s1);
                    var sa=PcgBridgeGeometry.Side(spline,s0);var sb=PcgBridgeGeometry.Side(spline,s1);
                    var foot=new[]{a-sa*profile.roadbedFootHalfWidth,a+sa*profile.roadbedFootHalfWidth,b+sb*profile.roadbedFootHalfWidth,b-sb*profile.roadbedFootHalfWidth};
                    var ids=PcgRailFootprint.ConvexCells(map,foot);
                    if(ids.Length==0)throw new InvalidOperationException("路基足迹没有对应地形格：s="+s0);
                    if(ids.Any(id=>map.Cells[id].HasWater)){result.skippedWater++;continue;}
                    float topOffset=railTopOffset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight+profile.roadbedSleeperSeat;
                    a.y+=topOffset;b.y+=topOffset;
                    float bottom=ids.Min(id=>PcgWorldTerrainGeometry.Surface(map.Cells[id]))-profile.roadbedEmbed;
                    if(ids.Any(id=>PcgWorldTerrainGeometry.Surface(map.Cells[id])>Mathf.Min(a.y,b.y)+.01f))
                        throw new InvalidOperationException("路基需要挖方，不能静默掩埋轨道：s="+s0);
                    var top=new[]{a-sa*profile.roadbedTopHalfWidth,a+sa*profile.roadbedTopHalfWidth,b+sb*profile.roadbedTopHalfWidth,b-sb*profile.roadbedTopHalfWidth};
                    for(int k=0;k<4;k++)foot[k].y=bottom;
                    Face(full,top[0],top[1],top[2],top[3],Vector3.up,profile.roadbed);
                    Face(overview,top[0],top[1],top[2],top[3],Vector3.up,profile.roadbed);
                    var center=(a+b)*.5f;
                    for(int k=0;k<4;k++)
                    {
                        int next=(k+1)%4;
                        Face(full,top[k],foot[k],foot[next],top[next],(top[k]+top[next])*.5f-center,profile.roadbed*.86f);
                    }
                    segments.Add(new Segment{start=s0,end=s1,bottom=bottom});
                }
                result.segments=segments.ToArray();
                if(segments.Count>0){result.near=full.Mesh("Roadbed"+chunk.ToString("D3"));result.overview=overview.Mesh("Roadbed"+chunk.ToString("D3")+"Overview");}
                yield return result;
            }
        }
        static void Face(JourneyArtGeometry.Builder builder,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,Color color)
        {
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0){var swap=b;b=d;d=swap;}
            builder.Triangle(a,b,c,color);builder.Triangle(a,c,d,color);
        }
    }
}
