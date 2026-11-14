using System;
using System.Collections.Generic;
using UnityEngine;
using SurfaceTriangle=Snowrail.Map.Presentation.MapContinuousSurface.Triangle;

namespace Snowrail.ArtTools
{
    /// <summary>Two piecewise linear surfaces differ linearly on each triangle intersection.
    /// Testing intersection vertices bounds the error across the full overlap, not just a grid.</summary>
    public sealed class PcgSurfaceError
    {
        readonly List<Vector2> polygon=new List<Vector2>(8),scratch=new List<Vector2>(8);
        public bool Within(SurfaceTriangle source,SurfaceTriangle candidate,float allowed,out float maximum)
        {
            maximum=0;
            if(Mathf.Max(source.a.x,Mathf.Max(source.b.x,source.c.x))<Mathf.Min(candidate.a.x,Mathf.Min(candidate.b.x,candidate.c.x))
                ||Mathf.Min(source.a.x,Mathf.Min(source.b.x,source.c.x))>Mathf.Max(candidate.a.x,Mathf.Max(candidate.b.x,candidate.c.x))
                ||Mathf.Max(source.a.z,Mathf.Max(source.b.z,source.c.z))<Mathf.Min(candidate.a.z,Mathf.Min(candidate.b.z,candidate.c.z))
                ||Mathf.Min(source.a.z,Mathf.Min(source.b.z,source.c.z))>Mathf.Max(candidate.a.z,Mathf.Max(candidate.b.z,candidate.c.z)))return true;
            polygon.Clear();polygon.Add(XZ(source.a));polygon.Add(XZ(source.b));polygon.Add(XZ(source.c));
            Clip(XZ(candidate.a),XZ(candidate.b));Clip(XZ(candidate.b),XZ(candidate.c));Clip(XZ(candidate.c),XZ(candidate.a));
            foreach(var p in polygon)
            {
                float delta=(float)Math.Abs(Height(source,p)-Height(candidate,p));maximum=Mathf.Max(maximum,delta);
                if(delta>allowed)return false;
            }
            return true;
        }
        void Clip(Vector2 a,Vector2 b)
        {
            if(polygon.Count==0)return;scratch.Clear();var previous=polygon[polygon.Count-1];double prev=Cross(b-a,previous-a);
            foreach(var current in polygon)
            {
                double now=Cross(b-a,current-a);bool inside=now<=0,prevInside=prev<=0;
                if(inside!=prevInside)scratch.Add(Vector2.LerpUnclamped(previous,current,(float)(prev/(prev-now))));
                if(inside)scratch.Add(current);previous=current;prev=now;
            }
            polygon.Clear();polygon.AddRange(scratch);
        }
        static Vector2 XZ(Vector3 p)=>new Vector2(p.x,p.z);
        static double Cross(Vector2 a,Vector2 b)=>(double)a.x*b.y-(double)a.y*b.x;
        static double Height(SurfaceTriangle f,Vector2 p)
        {
            var u=XZ(f.b-f.a);var v=XZ(f.c-f.a);var d=p-XZ(f.a);double det=Cross(u,v);
            if(Math.Abs(det)<1e-12)throw new ArgumentException("Degenerate surface triangle");
            return f.a.y+Cross(d,v)/det*(f.b.y-f.a.y)+Cross(u,d)/det*(f.c.y-f.a.y);
        }
    }
}
