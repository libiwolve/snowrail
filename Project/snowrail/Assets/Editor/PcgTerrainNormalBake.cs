using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgTerrainNormalBake
    {
        [Serializable] public sealed class Result { public int chunks;public long nearBytes,farBytes,oldNearBytes,oldFarBytes; }
        public static Result Apply(MapStreamChunk[] chunks,int columns)
        {
            if(columns<1||chunks.Length<columns)throw new ArgumentException("完整按行排列的地形块必需。");
            string staging="Library/TerrainNormals-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(staging);
            var result=new Result();var source=new Dictionary<int,Mesh>();
            var files=chunks.Select(c=>Path.Combine(Application.streamingAssetsPath,"WildernessChunks",c.relativeFile)).ToArray();
            try
            {
                for(int id=0;id<chunks.Length;id++)
                {
                    int row=id/columns,col=id%columns;var neighbours=new List<Mesh>();
                    foreach(int old in source.Keys.Where(i=>i/columns<row-1).ToArray()){Object.DestroyImmediate(source[old]);source.Remove(old);}
                    for(int r=Math.Max(0,row-1);r<=row+1;r++)for(int c=Math.Max(0,col-1);c<=Math.Min(columns-1,col+1);c++)
                    {
                        int n=r*columns+c;if(n>=chunks.Length)continue;
                        if(!source.TryGetValue(n,out var mesh)){mesh=Read(files[n]);source.Add(n,mesh);}neighbours.Add(mesh);
                    }
                    var field=new PcgTerrainNormalField(neighbours);
                    var near=Object.Instantiate(source[id]);var far=chunks[id].overview.GetComponent<MeshFilter>().sharedMesh;
                    result.oldNearBytes+=chunks[id].meshBytes;result.oldFarBytes+=PcgTerrainMeshAppearance.Payload(far);
                    try
                    {
                        field.Apply(near);PcgTerrainMeshAppearance.Compact(near);
                        field.Apply(far);PcgTerrainMeshAppearance.Compact(far);
                        long size=MapMeshWriter.Write(near,staging+"/"+id+".bytes");
                        chunks[id].meshBytes=size;EditorUtility.SetDirty(chunks[id]);EditorUtility.SetDirty(far);
                        result.nearBytes+=size;result.farBytes+=PcgTerrainMeshAppearance.Payload(far);result.chunks++;
                    }
                    finally{Object.DestroyImmediate(near);}
                    if(id%100==99)Debug.Log("Shared terrain normals: "+(id+1));
                }
                // Do not replace any near file until every chunk has been processed.
                // Both persistent callers journal near files, assets and scene before
                // invoking this bake; failed publication is recovered before reopening.
                for(int id=0;id<chunks.Length;id++)File.Copy(staging+"/"+id+".bytes",files[id],true);
                return result;
            }
            finally{foreach(var mesh in source.Values)Object.DestroyImmediate(mesh);}
        }
        static Mesh Read(string path)
        {
            var data=MapMeshFile.Read(path);var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.vertices=data.vertices;mesh.normals=data.normals;mesh.colors32=data.colors;mesh.uv=data.uv;mesh.triangles=data.triangles;mesh.RecalculateBounds();return mesh;
        }
    }
}
