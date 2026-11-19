using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.ArtTools
{
    /// <summary>Lighting field derived from original top faces, including neighbour
    /// chunks. Both LODs interpolate this field; vertical step walls retain hard normals.</summary>
    public sealed class PcgTerrainNormalField
    {
        struct Face { public Vector3 a,b,c; }
        const float BucketSize=4;
        readonly Dictionary<Vector3,Vector3> normals=new Dictionary<Vector3,Vector3>();
        readonly List<Face> faces=new List<Face>();
        readonly Dictionary<Vector2Int,List<int>> buckets=new Dictionary<Vector2Int,List<int>>();
        public PcgTerrainNormalField(IEnumerable<Mesh> source)
        {
            foreach(var mesh in source)
            {
                var points=mesh.vertices;var indices=mesh.triangles;
                for(int i=0;i<indices.Length;i+=3)
                {
                    var f=new Face{a=points[indices[i]],b=points[indices[i+1]],c=points[indices[i+2]]};
                    var area=Vector3.Cross(f.b-f.a,f.c-f.a);if(area.y<=1e-7f)continue;
                    Add(f.a,area);Add(f.b,area);Add(f.c,area);int index=faces.Count;faces.Add(f);
                    int x0=Cell(Mathf.Min(f.a.x,Mathf.Min(f.b.x,f.c.x))-.001f),x1=Cell(Mathf.Max(f.a.x,Mathf.Max(f.b.x,f.c.x))+.001f);
                    int z0=Cell(Mathf.Min(f.a.z,Mathf.Min(f.b.z,f.c.z))-.001f),z1=Cell(Mathf.Max(f.a.z,Mathf.Max(f.b.z,f.c.z))+.001f);
                    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                    {var key=new Vector2Int(x,z);if(!buckets.TryGetValue(key,out var list))buckets.Add(key,list=new List<int>());list.Add(index);}
                }
            }
            var keys=new List<Vector3>(normals.Keys);foreach(var key in keys)normals[key]=normals[key].normalized;
        }
        void Add(Vector3 p,Vector3 n){normals.TryGetValue(p,out var old);normals[p]=old+n;}
        static int Cell(float p)=>Mathf.FloorToInt(p/BucketSize);
        public Vector3 Sample(Vector3 p)
        {
            if(normals.TryGetValue(p,out var exact))return exact;
            if(!buckets.TryGetValue(new Vector2Int(Cell(p.x),Cell(p.z)),out var candidates))throw new InvalidOperationException("地表法线缺少邻块来源："+p);
            double best=double.PositiveInfinity;Vector3 result=Vector3.up;
            foreach(int index in candidates)
            {
                var f=faces[index];double ax=f.a.x-f.c.x,az=f.a.z-f.c.z,bx=f.b.x-f.c.x,bz=f.b.z-f.c.z;
                double px=p.x-f.c.x,pz=p.z-f.c.z,det=ax*bz-bx*az;
                double a=(px*bz-bx*pz)/det,b=(ax*pz-px*az)/det,c=1-a-b;
                if(a<-.0003||b<-.0003||c<-.0003)continue;
                double distance=Math.Abs(a*f.a.y+b*f.b.y+c*f.c.y-p.y);
                if(distance>=best)continue;
                best=distance;result=(normals[f.a]*(float)a+normals[f.b]*(float)b+normals[f.c]*(float)c).normalized;
            }
            if(best>.102)throw new InvalidOperationException("远景顶点偏离原地表，不能借用无关法线："+p+" delta="+best);
            return result;
        }
        public void Apply(Mesh mesh)
        {
            var vertices=mesh.vertices;var directions=mesh.normals;
            for(int i=0;i<vertices.Length;i++)if(directions[i].y>1e-5f)directions[i]=Sample(vertices[i]);
            mesh.normals=directions;
        }
    }
}
