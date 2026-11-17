using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>Exact horizontal rectangle/hex overlap after the shared conservative broad phase.</summary>
    public static class PcgRailFootprint
    {
        public static int[] ConvexCells(MapData map,Vector3[] corners)
        {
            if(map==null||corners==null||corners.Length<3)throw new ArgumentException("Invalid rail polygon.");
            var origin=corners[0];var bounds=new Bounds(origin,Vector3.zero);var polygon=new Vector2[corners.Length];
            for(int i=0;i<corners.Length;i++)
            {
                if(!Finite(corners[i].x)||!Finite(corners[i].z))throw new ArgumentException("Non-finite rail polygon.");
                bounds.Encapsulate(corners[i]);polygon[i]=new Vector2(corners[i].x-origin.x,corners[i].z-origin.z);
            }
            var cells=new List<int>();
            foreach(int id in PcgFootprintCells.Cover(map,new[]{bounds},Array.Empty<int>()))
            {
                var cell=map.Cells[id];
                if(OverlapsConvex(polygon,new Vector2(cell.X-origin.x,cell.Z-origin.z),map.CellW/Mathf.Sqrt(3)))cells.Add(id);
            }
            return cells.ToArray();
        }
        internal static bool OverlapsConvex(Vector2[] polygon,Vector2 hexCenter,float radius)
        {
            foreach(var axis in new[]{Vector2.right,new Vector2(.5f,.8660254f),new Vector2(-.5f,.8660254f)})
                if(Separated(polygon,hexCenter,radius,axis))return false;
            for(int i=0;i<polygon.Length;i++)
            {
                var edge=polygon[(i+1)%polygon.Length]-polygon[i];
                if(edge.sqrMagnitude<1e-12f)continue;
                if(Separated(polygon,hexCenter,radius,new Vector2(-edge.y,edge.x).normalized))return false;
            }
            return true;
        }
        static bool Separated(Vector2[] polygon,Vector2 center,float radius,Vector2 axis)
        {
            float low=float.PositiveInfinity,high=float.NegativeInfinity,support=0;
            foreach(var p in polygon){float d=Vector2.Dot(p,axis);low=Mathf.Min(low,d);high=Mathf.Max(high,d);}
            for(int i=0;i<6;i++){float angle=(30+60*i)*Mathf.Deg2Rad;support=Mathf.Max(support,Mathf.Abs(axis.x*Mathf.Cos(angle)+axis.y*Mathf.Sin(angle))*radius);}
            float middle=Vector2.Dot(center,axis);
            return low>middle+support+.00001f || high<middle-support-.00001f;
        }
        public static int[] Cells(MapData map,Vector3 center,Vector3 side,float halfWidth,float halfDepth)
        {
            if(map==null || halfWidth<=0 || halfDepth<=0 || !Finite(halfWidth) || !Finite(halfDepth) ||
                !Finite(center.x) || !Finite(center.z) || !Finite(side.x) || !Finite(side.z))
                throw new ArgumentException("Invalid rail footprint.");
            side.y=0;if(side.sqrMagnitude<.000001f)throw new ArgumentException("Degenerate footprint direction.");
            side.Normalize();var forward=Vector3.Cross(side,Vector3.up);
            var bounds=new Bounds(center,Vector3.zero);
            foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})bounds.Encapsulate(center+side*(x*halfWidth)+forward*(z*halfDepth));
            var selected=new List<int>();
            foreach(int id in PcgFootprintCells.Cover(map,new[]{bounds},Array.Empty<int>()))
            {
                var cell=map.Cells[id];
                if(Overlaps(new Vector2(cell.X-center.x,cell.Z-center.z),new Vector2(side.x,side.z),halfWidth,halfDepth,map.CellW/Mathf.Sqrt(3)))selected.Add(id);
            }
            return selected.ToArray();
        }
        internal static bool Overlaps(Vector2 delta,Vector2 side,float halfWidth,float halfDepth,float radius)
        {
            var forward=new Vector2(-side.y,side.x);
            // Pointy hex corners are at 30+60*k degrees, matching MeshBuilder.HexCorner.
            var corners=new Vector2[6];
            for(int i=0;i<6;i++){float angle=(30+60*i)*Mathf.Deg2Rad;corners[i]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;}
            foreach(var axis in new[]{side,forward,Vector2.right,new Vector2(.5f,.8660254f),new Vector2(-.5f,.8660254f)})
            {
                float hexSupport=0;foreach(var corner in corners)hexSupport=Mathf.Max(hexSupport,Mathf.Abs(Vector2.Dot(corner,axis)));
                float rectangleSupport=Mathf.Abs(Vector2.Dot(side,axis))*halfWidth+Mathf.Abs(Vector2.Dot(forward,axis))*halfDepth;
                // Treat touching as overlap, with a small tolerance against floating-point false negatives.
                if(Mathf.Abs(Vector2.Dot(delta,axis))>hexSupport+rectangleSupport+.00001f)return false;
            }
            return true;
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }
}
