using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>The overhead icon is clipped to actual terrain faces. No sampled planar
    /// approximation across ridges; the standing silhouette keeps its original root.</summary>
    public static class PcgForestGroundProxy
    {
        public const float GroundLift=.12f; // Same lift as the legacy overhead shader.
        public static Mesh Build(IEnumerable<PcgForestTree> trees,IMapSurfaceGeometry surface,string name)
        {
            if(surface==null)throw new ArgumentNullException(nameof(surface));
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var sizes=new List<Vector2>();
            var ground=new List<Vector2>();var colors=new List<Color32>();var indices=new List<int>();
            var faces=new List<MapContinuousSurface.Triangle>();var polygon=new List<Vector3>(8);var scratch=new List<Vector3>(8);
            var corners=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            Bounds bounds=default;bool haveBounds=false;
            foreach(var tree in trees)
            {
                if(tree.height<=0||float.IsNaN(tree.height)||float.IsInfinity(tree.height)||tree.variant<0||tree.variant>2)throw new ArgumentException("Invalid tree proxy.");
                float width=tree.height*.72f,half=width*.5f;
                int front=vertices.Count;
                foreach(var corner in corners)Push(tree.position,corner,false);
                indices.AddRange(new[]{front,front+1,front+2,front,front+2,front+3});
                var rect=new Rect(tree.position.x-half,tree.position.z-half,width,width);
                surface.GetTriangles(rect,faces);double covered=0;
                foreach(var face in faces)
                {
                    polygon.Clear();polygon.Add(face.a);polygon.Add(face.b);polygon.Add(face.c);
                    Clip(0,rect.xMin,true);Clip(0,rect.xMax,false);Clip(2,rect.yMin,true);Clip(2,rect.yMax,false);
                    if(polygon.Count<3)continue;
                    double area=0;
                    for(int i=1;i<polygon.Count-1;i++)area+=Math.Abs(Cross(polygon[i]-polygon[0],polygon[i+1]-polygon[0]))*.5;
                    if(area<1e-9)continue;covered+=area;
                    int start=vertices.Count;
                    foreach(var point in polygon)
                        Push(point+Vector3.up*GroundLift,new Vector2((point.x-rect.xMin)/width,(point.z-rect.yMin)/width),true);
                    for(int i=1;i<polygon.Count-1;i++)
                        if(Math.Abs(Cross(polygon[i]-polygon[0],polygon[i+1]-polygon[0]))>1e-9)
                            indices.AddRange(new[]{start,start+i,start+i+1});
                }
                // A tree at the finite world's edge legitimately has part of its canopy
                // outside the map. Compare against the projected hex domain there;
                // missing coverage inside the world must still fail.
                double expected=width*width;
                if(Math.Abs(covered-expected)>Math.Max(.002,expected*.001)&&surface is MapProtectedSurface hex)
                {
                    expected=0;var map=hex.Map;float radius=map.CellW/Mathf.Sqrt(3);
                    int r0=Mathf.Max(0,Mathf.FloorToInt((rect.yMin-map.Cells[0].Z)/(1.5f*radius))-2);
                    int r1=Mathf.Min(map.Rows-1,Mathf.CeilToInt((rect.yMax-map.Cells[0].Z)/(1.5f*radius))+2);
                    int c0=Mathf.Max(0,Mathf.FloorToInt((rect.xMin-map.Cells[0].X)/map.CellW)-2);
                    int c1=Mathf.Min(map.Cols-1,Mathf.CeilToInt((rect.xMax-map.Cells[0].X)/map.CellW)+2);
                    for(int r=r0;r<=r1;r++)for(int c=c0;c<=c1;c++)
                    {
                        polygon.Clear();for(int k=0;k<6;k++)polygon.Add(hex.Corner(r*map.Cols+c,k));
                        Clip(0,rect.xMin,true);Clip(0,rect.xMax,false);Clip(2,rect.yMin,true);Clip(2,rect.yMax,false);
                        for(int i=1;i<polygon.Count-1;i++)expected+=Math.Abs(Cross(polygon[i]-polygon[0],polygon[i+1]-polygon[0]))*.5;
                    }
                }
                if(expected<=0||Math.Abs(covered-expected)>Math.Max(.002,expected*.001))
                    throw new InvalidOperationException("树冠贴片覆盖缺失或重叠："+name+", root="+tree.position+", covered="+covered+", expected="+expected);
                var extent=new Bounds(tree.position+Vector3.up*(tree.height*.5f),new Vector3(tree.height,tree.height,tree.height));
                if(!haveBounds){bounds=extent;haveBounds=true;}else bounds.Encapsulate(extent);
                void Push(Vector3 point,Vector2 tex,bool draped)
                {
                    vertices.Add(point);uv.Add(tex);sizes.Add(new Vector2(width,tree.height));
                    ground.Add(draped?new Vector2(1,tree.position.y):Vector2.zero);
                    colors.Add(new Color32(draped?(byte)255:(byte)0,(byte)tree.variant,(byte)(255-tree.palette),255));
                }
            }
            var mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,sizes);mesh.SetUVs(2,ground);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            mesh.RecalculateBounds();if(haveBounds){bounds.Encapsulate(mesh.bounds);bounds.Expand(.002f);mesh.bounds=bounds;}
            Compact(mesh);
            return mesh;

            void Clip(int axis,float edge,bool minimum)
            {
                if(polygon.Count==0)return;scratch.Clear();var previous=polygon[polygon.Count-1];bool prevInside=minimum?previous[axis]>=edge:previous[axis]<=edge;
                foreach(var current in polygon)
                {
                    bool inside=minimum?current[axis]>=edge:current[axis]<=edge;
                    if(inside!=prevInside)
                    {
                        float t=(edge-previous[axis])/(current[axis]-previous[axis]);var p=Vector3.LerpUnclamped(previous,current,t);p[axis]=edge;scratch.Add(p);
                    }
                    if(inside)scratch.Add(current);previous=current;prevInside=inside;
                }
                var swap=polygon;polygon=scratch;scratch=swap;
            }
        }
        readonly struct Vertex : IEquatable<Vertex>
        {
            public readonly Vector3 position;public readonly Vector2 uv,size,ground;public readonly Color32 color;
            public Vertex(Vector3 p,Vector2 t,Vector2 s,Vector2 g,Color32 c){position=p;uv=t;size=s;ground=g;color=c;}
            public bool Equals(Vertex other)=>position.Equals(other.position)&&uv.Equals(other.uv)&&size.Equals(other.size)&&ground.Equals(other.ground)&&color.Equals(other.color);
            public override bool Equals(object other)=>other is Vertex v&&Equals(v);
            public override int GetHashCode(){unchecked{return (((position.GetHashCode()*397^uv.GetHashCode())*397^size.GetHashCode())*397^ground.GetHashCode())*397^color.GetHashCode();}}
        }
        /// <summary>Lossless vertex sharing and 16-bit indices where possible. Never quantizes
        /// terrain positions, root identity, atlas UVs or shader attributes.</summary>
        public static void Compact(Mesh mesh)
        {
            var positions=mesh.vertices;var uv=mesh.uv;var sizes=mesh.uv2;var ground=new List<Vector2>();mesh.GetUVs(2,ground);var colors=mesh.colors32;
            if(mesh.subMeshCount!=1||uv.Length!=positions.Length||sizes.Length!=positions.Length||ground.Count!=positions.Length||colors.Length!=positions.Length)
                throw new ArgumentException("Expected a complete single-material ground proxy mesh.");
            var unique=new Dictionary<Vertex,int>();var vertices=new List<Vertex>();var remap=new int[positions.Length];
            for(int i=0;i<positions.Length;i++)
            {
                var vertex=new Vertex(positions[i],uv[i],sizes[i],ground[i],colors[i]);
                if(!unique.TryGetValue(vertex,out int id)){id=vertices.Count;unique.Add(vertex,id);vertices.Add(vertex);}remap[i]=id;
            }
            var indices=mesh.triangles;for(int i=0;i<indices.Length;i++)indices[i]=remap[indices[i]];
            var bounds=mesh.bounds;var p=new List<Vector3>();var t=new List<Vector2>();var s=new List<Vector2>();var g=new List<Vector2>();var c=new List<Color32>();
            foreach(var v in vertices){p.Add(v.position);t.Add(v.uv);s.Add(v.size);g.Add(v.ground);c.Add(v.color);}
            mesh.Clear();mesh.indexFormat=vertices.Count<65536?UnityEngine.Rendering.IndexFormat.UInt16:UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(p);mesh.SetUVs(0,t);mesh.SetUVs(1,s);mesh.SetUVs(2,g);mesh.SetColors(c);mesh.SetTriangles(indices,0);mesh.bounds=bounds;
        }
        static double Cross(Vector3 a,Vector3 b)=>(double)a.x*b.z-(double)a.z*b.x;
    }
}

