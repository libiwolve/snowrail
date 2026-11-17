using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    // Local excavation of dry, unprotected cells. All regenerated geometry reads the returned common surface.
    internal static class WinterBranchGrading
    {
        public static WinterBasinTerrain.Result Build(PcgBranchPresentation config,MapData map,MapProtectedSurface before,Dictionary<int,float> source,Vector3[] points)
        {
            var result=new WinterBasinTerrain.Result{delta=new Dictionary<int,float>(source)};
            float extent=config.gradingHalfWidth+config.gradingShoulder;
            var candidates=new HashSet<int>();int reach=Mathf.CeilToInt((extent+2)/1.5f);
            foreach(var p in points)
            {
                var centre=SettlementCompositionBaker.CellAt(map,p.x,p.z);int row=centre.Index/map.Cols,col=centre.Index%map.Cols;
                for(int r=Math.Max(0,row-reach);r<=Math.Min(map.Rows-1,row+reach);r++)for(int c=Math.Max(0,col-reach);c<=Math.Min(map.Cols-1,col+reach);c++)candidates.Add(r*map.Cols+c);
            }
            var protectedCells=new HashSet<int>(config.destination.reservedCells.Concat(config.world.places.bindings.SelectMany(b=>b.appearance.reservedCells)));
            foreach(int id in candidates)
            {
                var cell=map.Cells[id];if(cell.HasWater||cell.IsLake||before.IsProtected(id))continue;
                if(protectedCells.Contains(id))continue;
                float best=float.PositiveInfinity,height=0;
                for(int i=1;i<points.Length;i++)
                {
                    var a=new Vector2(points[i-1].x,points[i-1].z);var d=new Vector2(points[i].x,points[i].z)-a;
                    float t=d.sqrMagnitude>0?Mathf.Clamp01(Vector2.Dot(new Vector2(cell.X,cell.Z)-a,d)/d.sqrMagnitude):0;
                    float sq=(new Vector2(cell.X,cell.Z)-a-d*t).sqrMagnitude;
                    if(sq<best){best=sq;height=Mathf.Lerp(points[i-1].y,points[i].y,t);}
                }
                float distance=Mathf.Sqrt(best);if(distance>=extent)continue;
                float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(config.gradingHalfWidth,extent,distance));
                float lower=Mathf.Max(0,before.Centre(id).y-(height-config.excavationMargin))*weight;
                if(lower<.001f)continue;
                result.delta.TryGetValue(id,out float prior);result.delta[id]=prior-lower;result.changed.Add(id);
            }
            result.surface=new MapProtectedSurface(map,config.world.sharedSurface,result.delta);
            return result;
        }
    }
}
