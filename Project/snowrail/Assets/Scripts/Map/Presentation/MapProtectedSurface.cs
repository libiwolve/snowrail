using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    /// <summary>Hex fans preserve entire protected cells. Wilderness corners are shared,
    /// so a single surface definition supplies both height queries and mesh faces.
    /// Does not mutate authoritative cells or smooth inherited protected height steps.</summary>
    public sealed class MapProtectedSurface : IMapSurfaceGeometry
    {
        static readonly int[] DX={1,0,-1,-1,0,1}, DZ={1,2,1,-1,-2,-1};
        readonly MapData map;
        readonly IReadOnlyDictionary<int,float> landscapeDelta;
        float hexBias,maxCornerOffset;
        // Styling shares the immutable prepared height and protection fields.
        public MapProtectedSurface WithHexStyle(PcgTerrainSurfaceProfile style){
            style.Validate();var copy=(MapProtectedSurface)MemberwiseClone();
            copy.hexBias=style.hexFaceBias;copy.maxCornerOffset=style.maxHexCornerOffset;return copy;
        }
        readonly bool[] locked;
        readonly bool continuousRivers;
        readonly Dictionary<int,float> lakeBankHeights;
        readonly MapProtectedSurface surroundings;
        readonly Vector2 region;
        readonly float inner,outer;
        readonly float radius;
        public int ProtectedCount {get;private set;}
        public MapData Map=>map;
        public bool IsProtected(int id){
            if(surroundings==null)return locked[id];
            var c=map.Cells[id];float w=Weight(c.X,c.Z);
            return (w>0&&locked[id])||(w<1&&surroundings.IsProtected(id));
        }

        public MapProtectedSurface(MapData map,PcgTerrainSurfaceProfile profile,IReadOnlyDictionary<int,float> landscapeDelta=null)
        {
            profile.Validate();
            if(map==null||map.Placement==null||map.Layout==null||map.Rows<2||map.Cols<2)
                throw new ArgumentException("需要已准备的完整地图、共享占地及最终线路净空。");
            this.landscapeDelta=landscapeDelta;hexBias=profile.hexFaceBias;maxCornerOffset=profile.maxHexCornerOffset;
            this.map=map;continuousRivers=profile.continuousRivers;radius=map.CellW/Mathf.Sqrt(3);locked=new bool[map.Cells.Length];
            if(Mathf.Abs(map.Cells[map.Cols].Z-map.Cells[0].Z-1.5f*radius)>.0001f)
                throw new ArgumentException("地形坡面需要规则odd-r六边网格。");
            var water=new HashSet<int>();
            foreach(var cell in map.Cells)if(cell.HasWater)water.Add(cell.Index);
            var frontier=new List<int>(water);
            for(int ring=0;ring<profile.shoreRings;ring++)
            {
                var next=new List<int>();
                foreach(int id in frontier)foreach(int n in map.Cells[id].Neighbours)if(water.Add(n))next.Add(n);
                frontier=next;
            }
            foreach(var cell in map.Cells)
            {
                // Circumradius conservatively includes every point of the hex in the existing mask.
                bool preserveWater=water.Contains(cell.Index)&&(!continuousRivers||!cell.HasWater||cell.IsLake);
                locked[cell.Index]=preserveWater||map.Placement.Blocks(cell.X,cell.Z,false,radius+profile.extraProtectionMargin);
                if(locked[cell.Index])ProtectedCount++;
            }
            if(landscapeDelta!=null)foreach(var p in landscapeDelta){
                if(p.Key<0||p.Key>=locked.Length||locked[p.Key]||map.Cells[p.Key].HasWater||float.IsNaN(p.Value)||float.IsInfinity(p.Value))
                    throw new ArgumentException("Height overlay touches a protected/invalid cell: "+p.Key);
            }
            if(profile.lakeBankWidth>0)lakeBankHeights=MapLakeBankShoulder.Build(map,locked,profile.lakeBankWidth,profile.lakeBankClearance);
            if(profile.surroundings){
                surroundings=new MapProtectedSurface(map,profile.surroundings,landscapeDelta);
                region=profile.regionCentre;inner=profile.regionInnerRadius;outer=profile.regionOuterRadius;
                ProtectedCount=0;foreach(var c in map.Cells)if(IsProtected(c.Index))ProtectedCount++;
            }
        }
        float Weight(float x,float z){
            float dx=x-region.x,dz=z-region.y,sq=dx*dx+dz*dz;
            if(sq>=outer*outer)return 0;if(sq<=inner*inner)return 1;
            float t=(outer-Mathf.Sqrt(sq))/(outer-inner);return t*t*(3-2*t);
        }

        float Height(int id){
            float h=lakeBankHeights!=null&&lakeBankHeights.TryGetValue(id,out float bank)?bank:MapContinuousSurface.Elevation(map.Cells[id]);
            return landscapeDelta!=null&&landscapeDelta.TryGetValue(id,out float delta)?h+delta:h;
        }
        public Vector3 Centre(int id){var c=map.Cells[id];float h=Height(id);
            if(surroundings!=null){float w=Weight(c.X,c.Z);if(w<1)h=Mathf.Lerp(surroundings.Height(id),h,w);}
            return new Vector3(c.X,h,c.Z);}
        public Vector3 Corner(int id,int k)
        {
            int row=id/map.Cols,col=id%map.Cols,x2=2*col+(row&1)+DX[k],z2=3*row+DZ[k];
            float y;
            if(locked[id])y=MapContinuousSurface.Elevation(map.Cells[id]);
            else
            {
                // At most three cells meet at a corner. Sort IDs before summing to make
                // adjacent chunks produce bit-identical coordinates and heights.
                int first=id,second=-1,third=-1;
                foreach(int n in map.Cells[id].Neighbours)
                {
                    int nr=n/map.Cols,nc=n%map.Cols,dx=Math.Abs(2*nc+(nr&1)-x2),dz=Math.Abs(3*nr-z2);
                    if(!((dx==1&&dz==1)||(dx==0&&dz==2)))continue;
                    if(second<0)second=n;else third=n;
                }
                if(second>=0&&second<first){int t=first;first=second;second=t;}
                if(third>=0&&third<first){int t=first;first=third;third=t;}
                if(third>=0&&third<second){int t=second;second=third;third=t;}
                float sum=0,pinnedSum=0,waterSum=0;int count=0,pinned=0,wet=0;
                Add(first);if(second>=0)Add(second);if(third>=0)Add(third);
                // Keep a river corner on the shared river slope rather than
                // averaging in the higher dry bank. All incident free faces use
                // the same ordered inputs, including the adjoining bank.
                y=pinned>0?pinnedSum/pinned:continuousRivers&&wet>0?waterSum/wet:sum/count;
                if(hexBias>0 && pinned==0 && wet==0)y+=Mathf.Clamp((Height(id)-y)*hexBias,-maxCornerOffset,maxCornerOffset);
                void Add(int n)
                {
                    var cell=map.Cells[n];float h=Height(n);sum+=h;count++;
                    if(locked[n]){pinnedSum+=h;pinned++;}
                    if(cell.HasWater){waterSum+=h;wet++;}
                }
            }
            var p=new Vector3(map.Cells[0].X+x2*(map.CellW*.5f),y,map.Cells[0].Z+z2*(radius*.5f));
            if(surroundings!=null){float w=Weight(p.x,p.z);if(w<1)p.y=Mathf.Lerp(surroundings.Corner(id,k).y,y,w);}
            return p;
        }
        public MapContinuousSurface.Triangle Face(int id,int k)=>new MapContinuousSurface.Triangle
        {aId=id,bId=id,cId=id,a=Centre(id),b=Corner(id,(k+1)%6),c=Corner(id,k)};

        public void GetTriangles(Rect bounds,List<MapContinuousSurface.Triangle> output)
        {
            output.Clear();
            int r0=Mathf.Max(0,Mathf.FloorToInt((bounds.yMin-map.Cells[0].Z-radius)/(1.5f*radius)));
            int r1=Mathf.Min(map.Rows-1,Mathf.CeilToInt((bounds.yMax-map.Cells[0].Z+radius)/(1.5f*radius)));
            int c0=Mathf.Max(0,Mathf.FloorToInt((bounds.xMin-map.Cells[0].X)/map.CellW)-1);
            int c1=Mathf.Min(map.Cols-1,Mathf.CeilToInt((bounds.xMax-map.Cells[0].X)/map.CellW)+1);
            for(int r=r0;r<=r1;r++)for(int c=c0;c<=c1;c++)for(int k=0;k<6;k++)
            {
                var f=Face(r*map.Cols+c,k);
                if(Mathf.Max(f.a.x,Mathf.Max(f.b.x,f.c.x))<bounds.xMin||Mathf.Min(f.a.x,Mathf.Min(f.b.x,f.c.x))>bounds.xMax
                    ||Mathf.Max(f.a.z,Mathf.Max(f.b.z,f.c.z))<bounds.yMin||Mathf.Min(f.a.z,Mathf.Min(f.b.z,f.c.z))>bounds.yMax)continue;
                output.Add(f);
            }
        }

        public int NeighbourAcross(int id,int k)
        {
            int row=id/map.Cols,col=id%map.Cols;
            int x2=2*col+(row&1)+DX[k]+DX[(k+1)%6],z2=3*row+DZ[k]+DZ[(k+1)%6];
            foreach(int n in map.Cells[id].Neighbours)
            {int nr=n/map.Cols,nc=n%map.Cols;if(2*nc+(nr&1)==x2&&3*nr==z2)return n;}
            return -1;
        }
        public bool TrySample(float x,float z,out float height)
        {
            height=0;if(float.IsNaN(x)||float.IsInfinity(x)||float.IsNaN(z)||float.IsInfinity(z))return false;
            int row=Mathf.Clamp(Mathf.RoundToInt((z-map.Cells[0].Z)/(1.5f*radius)),0,map.Rows-1);
            int col=Mathf.Clamp(Mathf.RoundToInt((x-map.Cells[0].X)/map.CellW-(row&1)*.5f),0,map.Cols-1);
            int id=row*map.Cols+col,seed=id;float best=Distance(id,x,z);
            foreach(int n in map.Cells[seed].Neighbours){float d=Distance(n,x,z);if(d<best){id=n;best=d;}}
            // Map centres arrive as float coordinates while canonical corners use an
            // integer lattice. Allow their float rounding at an inherited step edge;
            // nearest-cell ownership is retained instead of selecting another height.
            double tolerance=Math.Max(1e-5,2.4e-7*Math.Max(Math.Abs(x),Math.Abs(z))/radius);
            for(int k=0;k<6;k++)if(Face(id,k).TryHeight(x,z,out height,tolerance))return true;
            return false;
        }
        float Distance(int id,float x,float z){var c=map.Cells[id];return (x-c.X)*(x-c.X)+(z-c.Z)*(z-c.Z);}
    }
}

