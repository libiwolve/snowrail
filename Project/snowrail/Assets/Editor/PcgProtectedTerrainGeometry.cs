using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgProtectedTerrainGeometry
    {
        public static Mesh Detail(MapProtectedSurface surface,int col,int row,int cells,float floor,string name)
        {
            var map=surface.Map;var builder=new MeshBuilder();builder.Tint(Color.gray);
            for(int r=row;r<Mathf.Min(row+cells,map.Rows);r++)for(int c=col;c<Mathf.Min(col+cells,map.Cols);c++)
            {
                int id=r*map.Cols+c;
                for(int k=0;k<6;k++)
                {
                    var face=surface.Face(id,k);builder.AddTri(face.a,face.b,face.c);
                    AddWall(surface,builder,id,k,floor);
                }
            }
            return builder.ToMesh(name);
        }
        internal static void AddWall(MapProtectedSurface surface,MeshBuilder builder,int id,int k,float floor)
        {
            var a=surface.Corner(id,k);var b=surface.Corner(id,(k+1)%6);int n=surface.NeighbourAcross(id,k);
            var lowA=n<0?new Vector3(a.x,floor,a.z):surface.Corner(n,(k+4)%6);
            var lowB=n<0?new Vector3(b.x,floor,b.z):surface.Corner(n,(k+3)%6);
            Curtain(builder,a,b,lowA,lowB);
        }
        // Only the higher cell owns a step wall. If slopes cross, split at their intersection.
        static void Curtain(MeshBuilder builder,Vector3 a,Vector3 b,Vector3 lowA,Vector3 lowB)
        {
            float da=a.y-lowA.y,db=b.y-lowB.y;
            if(da<=0&&db<=0)return;
            if(da<0){float t=da/(da-db);a=Vector3.Lerp(a,b,t);lowA=Vector3.Lerp(lowA,lowB,t);}
            else if(db<0){float t=da/(da-db);b=Vector3.Lerp(a,b,t);lowB=Vector3.Lerp(lowA,lowB,t);}
            if((Vector3.Cross(lowB-a,lowA-a)).sqrMagnitude>1e-14f)builder.AddTri(a,lowB,lowA);
            if((Vector3.Cross(b-a,lowB-a)).sqrMagnitude>1e-14f)builder.AddTri(a,b,lowB);
        }
    }
}
