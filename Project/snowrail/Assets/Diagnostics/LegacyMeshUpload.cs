using System;
using UnityEngine;
namespace Snowrail.Map.Presentation
{
    public sealed class LegacyMeshUpload : IDisposable
    {
        readonly MapMeshFile data;
        Mesh mesh;
        int stage;
        static readonly string[] stages={"vertices","normals","uv","colors","triangles","bounds","gpu upload"};
        public string NextStage => stage<stages.Length?stages[stage]:"complete";
        public LegacyMeshUpload(MapMeshFile data,string name)
        {
            this.data=data;mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
        }
        public bool Step()
        {
            switch(stage++)
            {
                case 0:mesh.vertices=data.vertices;break;
                case 1:mesh.normals=data.normals;break;
                case 2:mesh.uv=data.uv;break;
                case 3:mesh.colors32=data.colors;break;
                case 4:mesh.triangles=data.triangles;break;
                case 5:mesh.RecalculateBounds();break;
                case 6:mesh.UploadMeshData(true);return true;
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
