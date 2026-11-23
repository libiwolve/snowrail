using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using SurfaceTriangle=Snowrail.Map.Presentation.MapContinuousSurface.Triangle;

namespace Snowrail.ArtTools
{
    /// <summary>Adaptive hex-region fans keep every original perimeter segment. Adjacent
    /// near/far blocks therefore meet exactly, irrespective of their internal simplification.</summary>
    public sealed class PcgProtectedTerrainOverview
    {
        [Serializable] public sealed class Statistics
        {
            public int sourceFaces,outputFaces,mergedRegions,fineCells,rejectedRegions;
            public float maxAcceptedError;
        }
        readonly MapProtectedSurface surface;readonly PcgTerrainSurfaceProfile profile;
        readonly PcgSurfaceError error=new PcgSurfaceError();
        readonly Dictionary<int,SurfaceTriangle[]> faces=new Dictionary<int,SurfaceTriangle[]>();
        readonly List<SurfaceTriangle> candidate=new List<SurfaceTriangle>(),original=new List<SurfaceTriangle>();
        readonly MeshBuilder builder=new MeshBuilder();readonly Statistics stats=new Statistics();
        PcgProtectedTerrainOverview(MapProtectedSurface surface,PcgTerrainSurfaceProfile profile){this.surface=surface;this.profile=profile;}
        public static Mesh Build(MapProtectedSurface surface,PcgTerrainSurfaceProfile profile,int col,int row,int cells,float floor,string name,out Statistics stats)
        {
            if(surface==null||profile==null)throw new ArgumentNullException();profile.Validate();
            var build=new PcgProtectedTerrainOverview(surface,profile);var map=surface.Map;
            if(col<0||row<0||col>=map.Cols||row>=map.Rows||cells<1)throw new ArgumentException("Invalid chunk bounds");
            int endCol=Mathf.Min(map.Cols,col+cells),endRow=Mathf.Min(map.Rows,row+cells);
            build.builder.Tint(Color.gray);
            for(int r=row;r<endRow;r++)for(int c=col;c<endCol;c++)
            {
                int id=r*map.Cols+c;var fs=new SurfaceTriangle[6];for(int k=0;k<6;k++)fs[k]=surface.Face(id,k);build.faces.Add(id,fs);
            }
            for(int r=row;r<endRow;r+=profile.overviewBlockCells)for(int c=col;c<endCol;c+=profile.overviewBlockCells)
                build.Region(c,r,Mathf.Min(profile.overviewBlockCells,endCol-c),Mathf.Min(profile.overviewBlockCells,endRow-r));
            // Identical step closure is required even where the flat tops simplify successfully.
            for(int r=row;r<endRow;r++)for(int c=col;c<endCol;c++)for(int k=0;k<6;k++)PcgProtectedTerrainGeometry.AddWall(surface,build.builder,r*map.Cols+c,k,floor);
            stats=build.stats;stats.sourceFaces=(endCol-col)*(endRow-row)*6;
            return build.builder.ToMesh(name);
        }
        void Region(int col,int row,int width,int depth)
        {
            if(width==1&&depth==1)
            {
                foreach(var f in faces[row*surface.Map.Cols+col])builder.AddTri(f.a,f.b,f.c);
                stats.fineCells++;stats.outputFaces+=6;return;
            }
            if(TryFan(col,row,width,depth,out float maxError))
            {
                foreach(var f in candidate)builder.AddTri(f.a,f.b,f.c);
                stats.outputFaces+=candidate.Count;stats.mergedRegions++;stats.maxAcceptedError=Mathf.Max(stats.maxAcceptedError,maxError);return;
            }
            stats.rejectedRegions++;
            int left=width>1?width/2:width,near=depth>1?depth/2:depth;
            Region(col,row,left,near);
            if(width>left)Region(col+left,row,width-left,near);
            if(depth>near)Region(col,row+near,left,depth-near);
            if(width>left&&depth>near)Region(col+left,row+near,width-left,depth-near);
        }
        bool TryFan(int col,int row,int width,int depth,out float maxError)
        {
            maxError=0;candidate.Clear();original.Clear();var map=surface.Map;Vector3 centre=Vector3.zero;
            for(int r=row;r<row+depth;r++)for(int c=col;c<col+width;c++)
            {
                var cell=map.Cells[r*map.Cols+c];
                if(profile.preserveRiverOverview)
                {
                    if(cell.HasWater&&!cell.IsLake)return false;
                    foreach(int n in cell.Neighbours)if(map.Cells[n].HasWater&&!map.Cells[n].IsLake)return false;
                }
                centre+=surface.Centre(cell.Index);
            }
            centre/=width*depth;
            if(!surface.TrySample(centre.x,centre.z,out centre.y))return false;
            double sourceArea=0,fanArea=0;
            for(int r=row;r<row+depth;r++)for(int c=col;c<col+width;c++)
            {
                int id=r*map.Cols+c;
                for(int k=0;k<6;k++)
                {
                    var f=faces[id][k];original.Add(f);sourceArea+=UpArea(f);
                    int n=surface.NeighbourAcross(id,k),nr=n/map.Cols,nc=n%map.Cols;
                    if(n>=0&&nr>=row&&nr<row+depth&&nc>=col&&nc<col+width)
                    {
                        // Do not bridge over a protected step, even if its pixel error is small.
                        var other=faces[n][(k+3)%6];
                        if(!f.b.Equals(other.c)||!f.c.Equals(other.b))return false;
                        continue;
                    }
                    var fan=new SurfaceTriangle{a=centre,b=f.b,c=f.c};double area=UpArea(fan);
                    if(area<=1e-8)return false;fanArea+=area;candidate.Add(fan);
                }
            }
            if(candidate.Count>=original.Count||Math.Abs(fanArea-sourceArea)>Math.Max(.0001,sourceArea*1e-5))return false;
            foreach(var f in original)
            {
                float tolerance=surface.IsProtected(f.aId)?0.00001f:profile.overviewMaxError;
                foreach(var replacement in candidate)
                {
                    if(!error.Within(f,replacement,tolerance,out float delta))return false;
                    maxError=Mathf.Max(maxError,delta);
                }
            }
            return true;
        }
        static double UpArea(SurfaceTriangle f)=>((double)(f.b.z-f.a.z)*(f.c.x-f.a.x)-(double)(f.b.x-f.a.x)*(f.c.z-f.a.z))*.5;
    }
}
