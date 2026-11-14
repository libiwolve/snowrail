using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    /// <summary>Candidate triangulation of authoritative cell centres. Local coordinates only.
    /// Does not change cells, publish terrain or imply water/rail compatibility.</summary>
    public sealed class MapContinuousSurface : IMapSurface
    {
        public struct Triangle
        {
            public int aId,bId,cId;
            public Vector3 a,b,c;
            public bool TryHeight(float x,float z,out float height,double edgeTolerance=1e-5)
            {
                double ux=b.x-a.x,uz=b.z-a.z,vx=c.x-a.x,vz=c.z-a.z,dx=x-a.x,dz=z-a.z;
                double det=ux*vz-vx*uz;
                if(Math.Abs(det)<1e-10){height=0;return false;}
                double s=(dx*vz-dz*vx)/det,t=(dz*ux-dx*uz)/det;
                if(s< -edgeTolerance||t< -edgeTolerance||s+t>1+edgeTolerance){height=0;return false;}
                height=(float)(a.y+s*(b.y-a.y)+t*(c.y-a.y));return true;
            }
        }
        readonly MapData map;
        public MapData Map=>map;
        public MapContinuousSurface(MapData map)
        {
            this.map=map??throw new ArgumentNullException(nameof(map));
            if(map.Rows<2||map.Cols<2||map.Cells.Length!=map.Rows*map.Cols)throw new ArgumentException("Dense odd-r map required.");
        }
        public static float Elevation(MapCell cell)=>cell.IsLake?cell.LakeSurface:cell.Height;
        Vector3 Point(int id){var c=map.Cells[id];return new Vector3(c.X,Elevation(c),c.Z);}
        Triangle Make(int a,int b,int c)
        {
            var result=new Triangle{aId=a,bId=b,cId=c,a=Point(a),b=Point(b),c=Point(c)};
            if(Vector3.Cross(result.b-result.a,result.c-result.a).y<0)
            {var point=result.b;result.b=result.c;result.c=point;int id=result.bId;result.bId=result.cId;result.cId=id;}
            return result;
        }
        /// <summary>Each face belongs to its smallest cell ID, so chunks can share borders without duplicate faces.</summary>
        public void OwnedTriangles(int cellId,List<Triangle> output)
        {
            output.Clear();var neighbours=map.Cells[cellId].Neighbours;
            for(int i=0;i<neighbours.Length;i++)for(int j=i+1;j<neighbours.Length;j++)
            {
                int b=neighbours[i],c=neighbours[j];
                if(cellId>=b||cellId>=c||Array.IndexOf(map.Cells[b].Neighbours,c)<0)continue;
                output.Add(Make(cellId,b,c));
            }
        }
        public bool TrySample(float x,float z,out float height)
        {
            height=0;if(float.IsNaN(x)||float.IsInfinity(x)||float.IsNaN(z)||float.IsInfinity(z))return false;
            // Nearest-centre lookup on this map's odd-r spacing; then test its incident faces.
            float rowStep=map.Cells[map.Cols].Z-map.Cells[0].Z;
            if(rowStep<=0)throw new InvalidOperationException("Non-increasing map rows.");
            int row=Mathf.Clamp(Mathf.RoundToInt((z-map.Cells[0].Z)/rowStep),0,map.Rows-1);
            int col=Mathf.Clamp(Mathf.RoundToInt((x-map.Cells[0].X)/map.CellW-(row&1)*.5f),0,map.Cols-1);
            int seed=row*map.Cols+col,centre=seed;float best=Distance(map.Cells[centre],x,z);
            foreach(int id in map.Cells[seed].Neighbours){float d=Distance(map.Cells[id],x,z);if(d<best){best=d;centre=id;}}
            var neighbours=map.Cells[centre].Neighbours;
            for(int i=0;i<neighbours.Length;i++)for(int j=i+1;j<neighbours.Length;j++)
            {
                int b=neighbours[i],c=neighbours[j];
                if(Array.IndexOf(map.Cells[b].Neighbours,c)>=0&&Make(centre,b,c).TryHeight(x,z,out height))return true;
            }
            return false; // No clamping outside the triangulated world footprint.
        }
        static float Distance(MapCell cell,float x,float z){float dx=cell.X-x,dz=cell.Z-z;return dx*dx+dz*dz;}
    }
}
