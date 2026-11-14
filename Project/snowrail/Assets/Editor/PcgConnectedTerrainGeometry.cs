using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgConnectedTerrainGeometry
    {
        public static Mesh Detail(MapData map,int col,int row,int chunkCells,string name)
        {
            var surface=new MapContinuousSurface(map);var faces=new List<MapContinuousSurface.Triangle>(6);
            var builder=new MeshBuilder();builder.Tint(Color.gray);
            for(int r=row;r<Mathf.Min(row+chunkCells,map.Rows);r++)for(int c=col;c<Mathf.Min(col+chunkCells,map.Cols);c++)
            {
                surface.OwnedTriangles(r*map.Cols+c,faces);
                foreach(var face in faces)builder.AddTri(face.a,face.b,face.c);
            }
            return builder.ToMesh(name);
        }
    }
}
