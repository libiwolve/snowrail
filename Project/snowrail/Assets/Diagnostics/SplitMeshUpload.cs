using System;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;

// Candidate kept outside production until payload/render and measured A/B checks pass.
public sealed class SplitMeshUpload : IDisposable
{
    static readonly VertexAttributeDescriptor[] layout={
        new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3,0),
        new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3,1),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2,2),
        new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4,3)};
    static readonly VertexAttributeDescriptor[] interleavedLayout={
        new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
        new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3),
        new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2)};
    static readonly string[] names={"layout","vertices","normals","uv","colors","triangles","bounds","gpu upload"};
    const MeshUpdateFlags Flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
    readonly MapMeshFile data;readonly bool interleaved;Mesh mesh;int stage;
    public string NextStage=>stage<names.Length?names[stage]:"complete";
    public SplitMeshUpload(MapMeshFile data,string name,bool interleaved=false){this.data=data;this.interleaved=interleaved;mesh=new Mesh{name=name};}
    public bool Step()
    {
        switch(stage++)
        {
            case 0:mesh.SetVertexBufferParams(data.vertices.Length,interleaved?interleavedLayout:layout);mesh.SetIndexBufferParams(data.triangles.Length,IndexFormat.UInt32);break;
            case 1:if(interleaved)mesh.vertices=data.vertices;else mesh.SetVertexBufferData(data.vertices,0,0,data.vertices.Length,0,Flags);break;
            case 2:if(interleaved)mesh.normals=data.normals;else mesh.SetVertexBufferData(data.normals,0,0,data.normals.Length,1,Flags);break;
            case 3:if(interleaved)mesh.uv=data.uv;else mesh.SetVertexBufferData(data.uv,0,0,data.uv.Length,2,Flags);break;
            case 4:if(interleaved)mesh.colors32=data.colors;else mesh.SetVertexBufferData(data.colors,0,0,data.colors.Length,3,Flags);break;
            case 5:
                mesh.SetIndexBufferData(data.triangles,0,0,data.triangles.Length,Flags);mesh.subMeshCount=1;
                mesh.SetSubMesh(0,new SubMeshDescriptor(0,data.triangles.Length,MeshTopology.Triangles){firstVertex=0,vertexCount=data.vertices.Length},Flags);break;
            case 6:
                mesh.RecalculateBounds();var submesh=mesh.GetSubMesh(0);submesh.bounds=mesh.bounds;mesh.SetSubMesh(0,submesh,Flags);break;
            case 7:mesh.UploadMeshData(true);return true;
        }
        return false;
    }
    public Mesh Take(){var value=mesh;mesh=null;return value;}
    public void Dispose()
    {
        if(mesh){if(Application.isPlaying)UnityEngine.Object.Destroy(mesh);else UnityEngine.Object.DestroyImmediate(mesh);}
        mesh=null;
    }
}
