using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class PcgEngineeringForestClearance
    {
        [Serializable] public sealed class Conflict
        {public string mesh;public int cell;public Vector3 position;public float crownRadius,distanceToGeometry;}
        sealed class Geometry {public string name;public Bounds bounds;public Vector3[] vertices;public int[] triangles;}
        public static Conflict[] Find(MapData map,PcgWorldPresentation world,IEnumerable<Mesh> meshes)
        {
            var geometry=meshes.Select(m=>new Geometry{name=m.name,bounds=m.bounds,vertices=m.vertices,triangles=m.triangles}).ToArray();
            var profile=world.vegetation;var conflicts=new List<Conflict>();
            var trees=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,world.world.settings.biome,profile,0,0,map.Cols,map.Rows),profile);
            foreach(var tree in trees)
            {
                var bounds=profile.Model(tree).bounds;
                float crown=new Vector2(Mathf.Max(Mathf.Abs(bounds.min.x),Mathf.Abs(bounds.max.x)),Mathf.Max(Mathf.Abs(bounds.min.z),Mathf.Abs(bounds.max.z))).magnitude*tree.height/profile.referenceHeight;
                foreach(var mesh in geometry)
                {
                    float dx=Mathf.Max(0,Mathf.Max(mesh.bounds.min.x-tree.position.x,tree.position.x-mesh.bounds.max.x));
                    float dz=Mathf.Max(0,Mathf.Max(mesh.bounds.min.z-tree.position.z,tree.position.z-mesh.bounds.max.z));
                    if(dx*dx+dz*dz>=crown*crown)continue;
                    float minimum=float.PositiveInfinity;
                    for(int i=0;i<mesh.triangles.Length;i+=3)
                    {
                        var va=mesh.vertices[mesh.triangles[i]]-tree.position;var vb=mesh.vertices[mesh.triangles[i+1]]-tree.position;var vc=mesh.vertices[mesh.triangles[i+2]]-tree.position;
                        minimum=Mathf.Min(minimum,TriangleDistanceSquared(new Vector2(va.x,va.z),new Vector2(vb.x,vb.z),new Vector2(vc.x,vc.z)));
                    }
                    if(minimum<crown*crown)conflicts.Add(new Conflict{mesh=mesh.name,cell=tree.cellId,position=tree.position,crownRadius=crown,distanceToGeometry=Mathf.Sqrt(minimum)});
                }
            }
            return conflicts.ToArray();
        }
        internal static float TriangleDistanceSquared(Vector2 a,Vector2 b,Vector2 c)
        {
            float ab=Cross(a,b),bc=Cross(b,c),ca=Cross(c,a),area=Cross(b-a,c-a);
            if(Mathf.Abs(area)>1e-8f&&((ab>=0&&bc>=0&&ca>=0)||(ab<=0&&bc<=0&&ca<=0)))return 0;
            return Mathf.Min(SegmentDistanceSquared(a,b),Mathf.Min(SegmentDistanceSquared(b,c),SegmentDistanceSquared(c,a)));
        }
        static float SegmentDistanceSquared(Vector2 a,Vector2 b)
        {var d=b-a;return (a+d*(d.sqrMagnitude<1e-12f?0:Mathf.Clamp01(-Vector2.Dot(a,d)/d.sqrMagnitude))).sqrMagnitude;}
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
    }
}
