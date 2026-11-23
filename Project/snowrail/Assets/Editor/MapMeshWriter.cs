using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class MapMeshWriter
    {
        public static long Write(Mesh mesh, string path)
        {
            var vertices = mesh.vertices; var normals = mesh.normals;
            var colors = mesh.colors32; var uv = mesh.uv; var triangles = mesh.triangles;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var file = File.Create(path))
            using (var compressed = new GZipStream(file, CompressionMode.Compress))
            using (var writer = new BinaryWriter(compressed))
            {
                writer.Write(MapMeshFile.Magic); writer.Write(vertices.Length); writer.Write(triangles.Length);
                for (int i = 0; i < vertices.Length; i++)
                {
                    writer.Write(vertices[i].x); writer.Write(vertices[i].y); writer.Write(vertices[i].z);
                    writer.Write(normals[i].x); writer.Write(normals[i].y); writer.Write(normals[i].z);
                    writer.Write(colors[i].r); writer.Write(colors[i].g); writer.Write(colors[i].b); writer.Write(colors[i].a);
                    writer.Write(uv[i].x); writer.Write(uv[i].y);
                }
                foreach (int index in triangles) writer.Write(index);
            }
            var data = MapMeshFile.Read(path);
            if (!data.vertices.SequenceEqual(vertices) || !data.triangles.SequenceEqual(triangles) ||
                !data.normals.SequenceEqual(normals) || !data.colors.SequenceEqual(colors) || !data.uv.SequenceEqual(uv))
                throw new InvalidDataException("Mesh roundtrip mismatch: " + path);
            return data.Bytes;
        }
    }
}
