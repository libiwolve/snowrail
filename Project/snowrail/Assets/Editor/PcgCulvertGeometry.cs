using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Bottomless slab culvert: track support and dry end walls, with no fill in the waterway.</summary>
    public static class PcgCulvertGeometry
    {
        public sealed class Result : IDisposable
        {
            public Mesh mesh;public float start,end,minimumOpening;public int[] footprintCells;
            public void Dispose(){if(mesh)UnityEngine.Object.DestroyImmediate(mesh);}
        }
        public static Result Build(TrainRailSpline spline,MapData map,float railTopOffset,float start,float end,PcgRailEngineeringProfile profile)
        {
            profile.Validate();float halfDepth=profile.pierDepth*.5f;
            if(float.IsNaN(start)||float.IsNaN(end)||start<halfDepth||end>spline.Length-halfDepth||end-start<=profile.pierDepth*2||end-start>profile.culvertMaximumSpan)
                throw new ArgumentException("板涵区间无效或超出可配置跨度，应改用桥梁。");
            float topOffset=railTopOffset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight;
            var builder=new JourneyArtGeometry.Builder();var footprint=new HashSet<int>();
            foreach(float s in new[]{start,end})
            {
                var center=spline.PositionAt(s);var side=PcgBridgeGeometry.Side(spline,s);
                var ids=PcgRailFootprint.Cells(map,center,side,profile.deckHalfWidth,halfDepth);
                if(ids.Length==0 || ids.Any(id=>map.Cells[id].HasWater || map.Layout.IsSettlementCell(id)))
                    throw new InvalidOperationException("板涵承台完整占地碰水或侵入聚落：s="+s);
                foreach(int id in ids)footprint.Add(id);
                float bottom=ids.Min(id=>PcgWorldTerrainGeometry.Surface(map.Cells[id]))-profile.surfaceEmbed;
                var forward=Vector3.Cross(side,Vector3.up);
                var a=center-forward*halfDepth;var b=center+forward*halfDepth;
                a.y=spline.PositionAt(s-halfDepth).y+topOffset-profile.culvertSlabDepth+.01f;
                b.y=spline.PositionAt(s+halfDepth).y+topOffset-profile.culvertSlabDepth+.01f;
                if(bottom>=Mathf.Min(a.y,b.y))throw new InvalidOperationException("板涵净高不足，承台无法嵌入地面。");
                PcgRailSurfaceGeometry.Prism(builder,a-side*profile.deckHalfWidth,a+side*profile.deckHalfWidth,
                    b+side*profile.deckHalfWidth,b-side*profile.deckHalfWidth,Mathf.Max(a.y,b.y)-bottom,profile.supports);
            }
            float begin=start-halfDepth,finish=end+halfDepth;
            var cuts=PcgRailGeometryCuts.Along(spline,begin,finish,profile.segmentLength);
            float clearance=float.PositiveInfinity;
            for(int i=0;i<cuts.Length-1;i++)
            {
                float s0=cuts[i],s1=cuts[i+1];if(s1-s0<.00001f)continue;
                var a=spline.PositionAt(s0)+Vector3.up*topOffset;var b=spline.PositionAt(s1)+Vector3.up*topOffset;
                var sideA=PcgBridgeGeometry.Side(spline,s0);var sideB=PcgBridgeGeometry.Side(spline,s1);
                PcgRailSurfaceGeometry.Prism(builder,a-sideA*profile.deckHalfWidth,a+sideA*profile.deckHalfWidth,
                    b+sideB*profile.deckHalfWidth,b-sideB*profile.deckHalfWidth,profile.culvertSlabDepth,profile.deck);
                var bounds=new Bounds(a,Vector3.zero);bounds.Encapsulate(b);bounds.Expand(new Vector3(profile.deckHalfWidth*2,0,profile.deckHalfWidth*2));
                foreach(int id in PcgFootprintCells.Cover(map,new[]{bounds},Array.Empty<int>()))
                {
                    footprint.Add(id);var cell=map.Cells[id];
                    if(map.Layout.IsSettlementCell(id))throw new InvalidOperationException("板涵侵入聚落预留格。");
                    if(cell.HasWater)clearance=Mathf.Min(clearance,Mathf.Min(a.y,b.y)-profile.culvertSlabDepth-PcgWorldTerrainGeometry.Surface(cell));
                }
            }
            if(float.IsInfinity(clearance)||clearance<profile.culvertMinimumOpening)
                throw new InvalidOperationException("板涵通水净高不足或区间没有水域："+clearance);
            return new Result{mesh=builder.Mesh("SlabCulvert"),start=start,end=end,minimumOpening=clearance,footprintCells=footprint.OrderBy(id=>id).ToArray()};
        }
    }
}
