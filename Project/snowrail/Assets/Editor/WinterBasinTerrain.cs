using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class WinterBasinTerrain
    {
        [Serializable] sealed class CorridorDocument { public Snowrail.Train.RailCurve curve; }
        internal sealed class Result
        {
            public Dictionary<int,float> delta;
            public HashSet<int> changed=new HashSet<int>();
            public MapProtectedSurface surface;
        }
        public static Result Build(MapData map,PcgWorldPresentation p,PcgBasinProfile basin,MapProtectedSurface baseline,PcgLandscapeData landscape)
        {
            basin.Validate();
            Vector2[] corridor=null;
            if(basin.freightCorridor)
            {
                var curve=JsonUtility.FromJson<CorridorDocument>(basin.freightCorridor.text)?.curve;
                if(curve?.p==null || curve.p.Length<6 || curve.p.Length%3!=0)throw new InvalidOperationException("粮运山口缺少完整曲线。");
                if(curve.p.Any(v=>float.IsNaN(v)||float.IsInfinity(v)))throw new InvalidOperationException("粮运山口曲线包含无效坐标。");
                var offset=p.world.mapSource.RootOffset;
                corridor=Enumerable.Range(0,curve.p.Length/3).Select(i=>new Vector2(curve.p[3*i]-offset.x,curve.p[3*i+2]-offset.z)).ToArray();
            }
            if(!baseline.TrySample(basin.centre.x,basin.centre.y,out float floor))throw new InvalidOperationException("盆地中心超出地图。");
            // Distance from protected/wet cells fades the rim before a stream or existing engineering corridor.
            var distance=new float[map.Cells.Length];for(int i=0;i<distance.Length;i++)distance[i]=float.PositiveInfinity;
            var queue=new Queue<int>();
            foreach(var cell in map.Cells)if(cell.HasWater||baseline.IsProtected(cell.Index)) {distance[cell.Index]=0;queue.Enqueue(cell.Index);}
            while(queue.Count>0)
            {
                int id=queue.Dequeue();float next=distance[id]+1.5f;if(next>basin.protectedFadeWidth+6)continue;
                foreach(int n in map.Cells[id].Neighbours)if(next<distance[n]){distance[n]=next;queue.Enqueue(n);}
            }
            var sites=p.places.bindings.SelectMany(b=>b.appearance.zones).Select(z=>z.bounds).ToArray();
            var result=new Result{delta=landscape.Delta.ToDictionary(pair=>pair.Key,pair=>pair.Value)};
            foreach(var cell in map.Cells)
            {
                float dx=cell.X-basin.centre.x,dz=cell.Z-basin.centre.y,r=Mathf.Sqrt(dx*dx+dz*dz);
                if(r>basin.rimRadius+basin.rimHalfWidth+basin.radiusVariation || r<basin.rimRadius-basin.rimHalfWidth-basin.radiusVariation || distance[cell.Index]<=4)continue;
                float angle=Mathf.Atan2(dx,dz),heading=angle*Mathf.Rad2Deg;
                float radius=basin.rimRadius+basin.radiusVariation*(.65f*Mathf.Sin(angle*3+.7f)+.35f*Mathf.Sin(angle*5));
                float radial=Mathf.Clamp01(1-Mathf.Abs(r-radius)/basin.rimHalfWidth);radial=radial*radial*(3-2*radial);
                float clear=Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,basin.protectedFadeWidth,distance[cell.Index]));
                foreach(var bounds in sites)
                {
                    float x=Mathf.Max(0,Mathf.Max(bounds.min.x-cell.X,cell.X-bounds.max.x));
                    float z=Mathf.Max(0,Mathf.Max(bounds.min.z-cell.Z,cell.Z-bounds.max.z));
                    clear=Mathf.Min(clear,Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,basin.protectedFadeWidth,Mathf.Sqrt(x*x+z*z))));
                }
                float pass=corridor==null?Pass(heading,r,basin.freightPassHeading,basin.freightPassHalfWidth,0):
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(basin.corridorHalfWidth,basin.corridorHalfWidth+basin.corridorShoulderWidth,Distance(new Vector2(cell.X,cell.Z),corridor)));
                pass*=Pass(heading,r,basin.footPassHeading,basin.footPassHalfWidth,basin.footPassRidgeFraction);
                float crest=floor+basin.crestAboveFloor+basin.crestVariation*Mathf.Sin(angle*4+.4f);
                float raise=Mathf.Max(0,crest-baseline.Centre(cell.Index).y)*radial*clear*pass;
                if(raise<.015f)continue;
                result.delta.TryGetValue(cell.Index,out float prior);result.delta[cell.Index]=prior+raise;result.changed.Add(cell.Index);
            }
            if(result.changed.Count==0)throw new InvalidOperationException("盆地未产生可见围合。");
            result.surface=new MapProtectedSurface(map,p.sharedSurface,result.delta);return result;
        }
        static float Pass(float angle,float radius,float target,float halfWidth,float minimum)
        {
            float offset=Mathf.Abs(Mathf.DeltaAngle(angle,target))*Mathf.Deg2Rad*radius;
            return Mathf.Lerp(minimum,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(halfWidth,halfWidth+23,offset)));
        }
        static float Distance(Vector2 point,Vector2[] points)
        {
            float best=float.PositiveInfinity;
            for(int i=1;i<points.Length;i++)
            {
                var d=points[i]-points[i-1];float t=d.sqrMagnitude>0?Mathf.Clamp01(Vector2.Dot(point-points[i-1],d)/d.sqrMagnitude):0;
                best=Mathf.Min(best,(point-points[i-1]-d*t).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }
    }
}
