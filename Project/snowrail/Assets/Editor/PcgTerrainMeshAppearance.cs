using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Common world-space palette for both resolutions. Shares only exactly
    /// equal vertices, including normals, so compaction never smooths a rock edge.</summary>
    public static class PcgTerrainMeshAppearance
    {
        public static void Apply(Mesh mesh,MapData map,PcgWorldPresentation profile,PcgTerrainNormalField surfaceNormals=null)
        {
            if(profile.slopePalette)
            {
                profile.slopePalette.Validate();
                if(surfaceNormals==null)throw new System.InvalidOperationException("坡面积雪配色需要原始共同地表法线，不能使用简化远景或旧地图坡度。");
            }
            var positions=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;var indices=mesh.triangles;
            var unique=new Dictionary<(Vector3,Vector3,Vector2,Color32),int>();
            var points=new List<Vector3>();var directions=new List<Vector3>();
            var coords=new List<Vector2>();var colors=new List<Color32>();
            var remap=new int[positions.Length];
            var palette=new Dictionary<int,Color32>();
            for(int i=0;i<positions.Length;i++)
            {
                var p=positions[i];var cell=PcgWorldTerrainGeometry.SampleCell(map,p.x,p.z);
                if(!palette.TryGetValue(cell.Index,out var tint))
                {tint=PcgWorldTerrainGeometry.Tint(map,profile,cell,!profile.slopePalette);palette.Add(cell.Index,tint);}
                if(profile.slopePalette&&!cell.HasWater)
                {
                    var normal=normals[i].y>1e-5f?surfaceNormals.Sample(p):normals[i];
                    tint=PcgTerrainSlopeAppearance.Tint(tint,p,normal,profile.slopePalette);
                }
                var key=(p,normals[i],uv[i],tint);
                if(!unique.TryGetValue(key,out int id))
                {id=points.Count;unique.Add(key,id);points.Add(p);directions.Add(normals[i]);coords.Add(uv[i]);colors.Add(tint);}
                remap[i]=id;
            }
            for(int i=0;i<indices.Length;i++)indices[i]=remap[indices[i]];
            mesh.Clear();mesh.indexFormat=points.Count<65536?IndexFormat.UInt16:IndexFormat.UInt32;
            mesh.SetVertices(points);mesh.SetNormals(directions);mesh.SetUVs(0,coords);mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
        }
        public static long Payload(Mesh mesh)
        {
            long bytes=0;for(int i=0;i<mesh.vertexBufferCount;i++)bytes+=mesh.vertexCount*(long)mesh.GetVertexBufferStride(i);
            for(int i=0;i<mesh.subMeshCount;i++)bytes+=mesh.GetIndexCount(i)*(mesh.indexFormat==IndexFormat.UInt16?2L:4L);
            return bytes;
        }
        public static void PrepareOverview(Mesh mesh,Material material)
        {
            // This shader reads position/normal/color only. Keep UV for any custom
            // material; do not impose a layout restriction on plug-in renderers.
            if(material&&material.shader.name=="Snowrail/Journey Art")mesh.SetUVs(0,new List<Vector2>());
        }
        public static void Compact(Mesh mesh)
        {
            var positions=mesh.vertices;var normals=mesh.normals;var colors=mesh.colors32;var uv=mesh.uv;bool hasUv=uv.Length==positions.Length;
            var indices=mesh.triangles;var bounds=mesh.bounds;
            var unique=new Dictionary<(Vector3,Vector3,Color32,Vector2),int>();var remap=new int[positions.Length];
            var p=new List<Vector3>();var n=new List<Vector3>();var c=new List<Color32>();var u=new List<Vector2>();
            for(int i=0;i<positions.Length;i++)
            {
                var key=(positions[i],normals[i],colors[i],hasUv?uv[i]:Vector2.zero);
                if(!unique.TryGetValue(key,out int index))
                {index=p.Count;unique.Add(key,index);p.Add(key.Item1);n.Add(key.Item2);c.Add(key.Item3);if(hasUv)u.Add(key.Item4);}
                remap[i]=index;
            }
            for(int i=0;i<indices.Length;i++)indices[i]=remap[indices[i]];
            mesh.Clear();mesh.indexFormat=p.Count<65536?IndexFormat.UInt16:IndexFormat.UInt32;
            mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetColors(c);if(hasUv)mesh.SetUVs(0,u);mesh.SetTriangles(indices,0);mesh.bounds=bounds;
        }
    }
}
