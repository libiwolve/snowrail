using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    public static class PcgBridgeGeometry
    {
        [Serializable] public sealed class Support
        {
            public Vector3 top;
            public float bottom;
        }
        [Serializable] public sealed class Result
        {
            public int crossingIndex,piers,deckSections;
            public float startS,endS,minimumDeckAboveSurface=float.PositiveInfinity;
            public Vector3 center;
            public int[] footprintCells;
            public Support[] supports;
            [NonSerialized] public Mesh mesh;
        }
        public static Result Build(int index,float start,float end,TrainRailSpline spline,MapData map,float railTopOffset,PcgRailEngineeringProfile profile)
        {
            profile.Validate();
            if(start<0 || end<=start || end>spline.Length+.01f)throw new ArgumentException("桥梁区间不在正式曲线上。");
            var result=new Result{crossingIndex=index,startS=start,endS=end,center=spline.PositionAt((start+end)*.5f)};
            var geometry=new JourneyArtGeometry.Builder();var footprint=new HashSet<int>();var supports=new List<Support>();
            float belowRail=profile.railSurface.railHeight+profile.railSurface.sleeperHeight;
            var cuts=PcgRailGeometryCuts.Along(spline,start,end,profile.segmentLength);
            for(int i=0;i<cuts.Length-1;i++)
            {
                float s0=cuts[i],s1=cuts[i+1];if(s1-s0<.00001f)continue;
                var a=spline.PositionAt(s0)+Vector3.up*(railTopOffset-belowRail);
                var b=spline.PositionAt(s1)+Vector3.up*(railTopOffset-belowRail);
                var sideA=Side(spline,s0);var sideB=Side(spline,s1);
                PcgRailSurfaceGeometry.Prism(geometry,a-sideA*profile.deckHalfWidth,a+sideA*profile.deckHalfWidth,
                    b+sideB*profile.deckHalfWidth,b-sideB*profile.deckHalfWidth,profile.deckDepth,profile.deck);
                foreach(int sign in new[]{-1,1})
                {
                    float inner=sign*(profile.deckHalfWidth-profile.girderWidth),outer=sign*profile.deckHalfWidth;
                    var down=Vector3.down*profile.deckDepth;
                    PcgRailSurfaceGeometry.Prism(geometry,a+sideA*inner+down,a+sideA*outer+down,b+sideB*outer+down,b+sideB*inner+down,profile.girderDepth,profile.girders);
                }
                var bounds=new Bounds(a,Vector3.zero);bounds.Encapsulate(b);bounds.Expand(new Vector3(profile.deckHalfWidth*2,0,profile.deckHalfWidth*2));
                foreach(int id in PcgFootprintCells.Cover(map,new[]{bounds},new int[0]))footprint.Add(id);
                foreach(var sampleS in new[]{s0,s1})for(int side=-1;side<=1;side++)
                {
                    var point=spline.PositionAt(sampleS)+Vector3.up*(railTopOffset-belowRail)+Side(spline,sampleS)*side*profile.deckHalfWidth;
                    var cell=PcgWorldTerrainGeometry.SampleCell(map,point.x,point.z);
                    result.minimumDeckAboveSurface=Mathf.Min(result.minimumDeckAboveSurface,point.y-PcgWorldTerrainGeometry.Surface(cell));
                }
                result.deckSections++;
            }
            int spans=Mathf.Max(1,Mathf.CeilToInt((end-start)/profile.maximumPierSpacing));
            for(int i=0;i<=spans;i++)
            {
                float s=Mathf.Lerp(start,end,i/(float)spans);var side=Side(spline,s);var forward=Vector3.Cross(side,Vector3.up);
                var top=spline.PositionAt(s)+Vector3.up*(railTopOffset-belowRail-profile.deckDepth-profile.girderDepth);
                var across=side*(i==0 || i==spans?profile.deckHalfWidth:profile.pierWidth*.5f);
                var along=forward*profile.pierDepth*.5f;
                float bottom=float.PositiveInfinity;
                foreach(var offset in new[]{-across-along,across-along,across+along,-across+along})
                {
                    var point=top+offset;var cell=PcgWorldTerrainGeometry.SampleCell(map,point.x,point.z);
                    // Visible embed only: this is not an invented authoritative lake-bed depth.
                    bottom=Mathf.Min(bottom,Mathf.Min(cell.Height,PcgWorldTerrainGeometry.Surface(cell))-profile.surfaceEmbed);
                }
                if(top.y>bottom)
                {
                    PcgRailSurfaceGeometry.Prism(geometry,top-across-along,top+across-along,top+across+along,top-across+along,top.y-bottom,profile.supports);
                    // Crosshead carries both longitudinal girders above a narrow intermediate pier.
                    if(i>0 && i<spans)
                        PcgRailSurfaceGeometry.Prism(geometry,top-side*profile.deckHalfWidth-along,top+side*profile.deckHalfWidth-along,
                            top+side*profile.deckHalfWidth+along,top-side*profile.deckHalfWidth+along,.12f,profile.supports);
                    result.piers++;
                    supports.Add(new Support{top=top,bottom=bottom});
                }
            }
            var ids=new List<int>(footprint);ids.Sort();result.footprintCells=ids.ToArray();
            result.supports=supports.ToArray();
            result.mesh=geometry.Mesh("Bridge"+index.ToString("D2"));return result;
        }
        public static Vector3 Side(TrainRailSpline spline,float s)
        {
            var forward=spline.PositionAt(spline.Clamp(s+.05f))-spline.PositionAt(spline.Clamp(s-.05f));forward.y=0;
            if(forward.sqrMagnitude<.000001f)throw new InvalidOperationException("桥面遇到退化线路方向。");
            return Vector3.Cross(Vector3.up,forward.normalized);
        }
    }
}
