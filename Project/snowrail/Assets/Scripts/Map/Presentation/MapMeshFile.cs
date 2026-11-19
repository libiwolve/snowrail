using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
namespace Snowrail.Map.Presentation
{
    /// <summary>Versioned local mesh payload. File reading is worker-safe; Unity objects are made on the main thread.</summary>
    public sealed class MapMeshFile
    {
        public const int Magic = 0x534E4D32;
        public Vector3[] vertices, normals;
        public Vector2[] uv;
        public Color32[] colors;
        public int[] triangles;
        public long Bytes => vertices.Length * 36L + triangles.Length * 4L;
        public static MapMeshFile Read(string path,long maxBytes=128L*1024*1024)
        {
            using(var file=MapStreamFile.OpenRead(path))
            {
                int first=file.ReadByte(),second=file.ReadByte();file.Position=0;
                if(first==0x1f&&second==0x8b)
                {
                    using(var compressed=new GZipStream(file,CompressionMode.Decompress))
                    using(var buffered=new BufferedStream(compressed,64*1024))
                    using(var reader=new BinaryReader(buffered))return ReadPayload(reader,maxBytes);
                }
                using(var reader=new BinaryReader(file))return ReadPayload(reader,maxBytes);
            }
        }
        static MapMeshFile ReadPayload(BinaryReader reader,long maxBytes)
        {
            if(reader.ReadInt32()!=Magic)throw new InvalidDataException("Invalid map mesh version");
            int n=reader.ReadInt32(),t=reader.ReadInt32();
            long bytes=n*36L+t*4L;
            if(n<=0||n>2000000||t<=0||t>12000000||t%3!=0||bytes>maxBytes)
                throw new InvalidDataException("Invalid map mesh size");
            if(reader.BaseStream.CanSeek&&reader.BaseStream.Length!=12L+bytes)throw new InvalidDataException("Invalid map mesh length");
            var data=new MapMeshFile{vertices=new Vector3[n],normals=new Vector3[n],uv=new Vector2[n],colors=new Color32[n],triangles=new int[t]};
            for(int i=0;i<n;i++)
            {
                data.vertices[i]=Vector(reader);data.normals[i]=Vector(reader);
                data.colors[i]=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
                data.uv[i]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                if(float.IsNaN(data.uv[i].x)||float.IsInfinity(data.uv[i].x)||float.IsNaN(data.uv[i].y)||float.IsInfinity(data.uv[i].y))throw new InvalidDataException("Nonfinite UV");
            }
            for(int i=0;i<t;i++){int index=reader.ReadInt32();if(index<0||index>=n)throw new InvalidDataException("Invalid mesh index");data.triangles[i]=index;}
            if(reader.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing map mesh data");
            return data;
        }
        static Vector3 Vector(BinaryReader r)
        {
            float x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle();
            if(float.IsNaN(x)||float.IsInfinity(x)||float.IsNaN(y)||float.IsInfinity(y)||float.IsNaN(z)||float.IsInfinity(z))throw new InvalidDataException("Nonfinite mesh");
            return new Vector3(x,y,z);
        }
    }

    /// <summary>Spread Unity mesh uploads over frames; owns the mesh until Take transfers it to the chunk.</summary>
    public sealed class MapMeshUpload : IDisposable
    {
        readonly MapMeshFile data;
        Mesh mesh;
        int stage;
        static readonly string[] stages={"layout","vertices","normals","uv","colors","triangles","bounds","gpu upload"};
#if UNITY_2020_2_OR_NEWER
        // One fixed interleaved stream avoids rebuilding the vertex layout for every attribute.
        static readonly VertexAttributeDescriptor[] layout={
            new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
            new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3),
            new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2)};
        const MeshUpdateFlags Flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
#endif
        public string NextStage => stage<stages.Length?stages[stage]:"complete";
        public MapMeshUpload(MapMeshFile data,string name)
        {
            this.data=data;mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
        }
        public bool Step()
        {
            switch(stage++)
            {
                case 0:
#if UNITY_2020_2_OR_NEWER
                    mesh.SetVertexBufferParams(data.vertices.Length,layout);
                    mesh.SetIndexBufferParams(data.triangles.Length,IndexFormat.UInt32);
#endif
                    break;
                case 1:mesh.vertices=data.vertices;break;
                case 2:mesh.normals=data.normals;break;
                case 3:mesh.uv=data.uv;break;
                case 4:mesh.colors32=data.colors;break;
                case 5:
#if UNITY_2020_2_OR_NEWER
                    // MapMeshFile.Read has already checked every index against the vertex range.
                    mesh.SetIndexBufferData(data.triangles,0,0,data.triangles.Length,Flags);mesh.subMeshCount=1;
                    mesh.SetSubMesh(0,new SubMeshDescriptor(0,data.triangles.Length,MeshTopology.Triangles)
                        {firstVertex=0,vertexCount=data.vertices.Length},Flags);
#else
                    mesh.triangles=data.triangles;
#endif
                    break;
                case 6:
                    mesh.RecalculateBounds();
#if UNITY_2020_2_OR_NEWER
                    var submesh=mesh.GetSubMesh(0);submesh.bounds=mesh.bounds;mesh.SetSubMesh(0,submesh,Flags);
#endif
                    break;
                case 7:mesh.UploadMeshData(true);return true;
            }
            return false;
        }
        public Mesh Take(){var value=mesh;mesh=null;return value;}
        public void Dispose()
        {
            if(mesh)
            {
                if(Application.isPlaying)UnityEngine.Object.Destroy(mesh);
                else UnityEngine.Object.DestroyImmediate(mesh);
            }
            mesh=null;
        }
    }
}
