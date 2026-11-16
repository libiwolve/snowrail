using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
namespace Snowrail.Map.Regions
{
    // Reuses the existing depth veil. Only reads region discovery; never reveals facts.
    internal sealed class AtlasDiscoveryOverlay:IDisposable
    {
        readonly RegionAtlasWorld world;readonly Camera camera;
        readonly Material material;readonly Mesh triangle;readonly Texture2D known,elevation;
        readonly byte[] pixels;readonly bool[] visited;
        readonly UniversalAdditionalCameraData cameraData;readonly CameraOverrideOption priorDepth;
        bool first=true;
        public AtlasDiscoveryOverlay(RegionAtlasWorld world,Camera camera,AtlasDiscoveryProfile profile){
            profile.Validate();this.world=world;this.camera=camera;var p=world.Plan;
            int width=p.regionColumns*p.cellColumns,height=p.regionRows*p.cellRows;
            pixels=new byte[width*height];visited=new bool[p.regions.Length];
            known=new Texture2D(width,height,TextureFormat.R8,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            material=new Material(profile.overlayShader){name="地区发现遮挡（运行）"};
            material.SetTexture("_Known",known);material.SetColor("_Unknown",profile.unknownColor);
            material.SetVector("_Grid",new Vector4(0,0,Mathf.Sqrt(3)*p.hexRadius,1.5f*p.hexRadius));
            material.SetVector("_Size",new Vector4(width,height,0,0));
            elevation=AtlasDiscoverySurface.Build(p,material);
            triangle=new Mesh{name="地区发现全屏遮挡"};triangle.vertices=new[]{new Vector3(-1,-1),new Vector3(3,-1),new Vector3(-1,3)};
            triangle.triangles=new[]{0,1,2};triangle.bounds=new Bounds(Vector3.zero,Vector3.one*10000);
            cameraData=camera.GetUniversalAdditionalCameraData();priorDepth=cameraData.requiresDepthOption;cameraData.requiresDepthTexture=true;
            CameraCaptureBridge.AddCaptureAction(camera,Draw);
        }
        void Draw(RenderTargetIdentifier color,CommandBuffer commands){
            if(!world||!world.profile.discoveryFog)return;
            var p=world.Plan;bool changed=first;
            for(int i=0;i<visited.Length;i++)if(visited[i]!=world.Memory.visited[i])changed=true;
            if(changed){
                int width=p.regionColumns*p.cellColumns;
                for(int row=0;row<p.regionRows*p.cellRows;row++)for(int col=0;col<width;col++)
                    pixels[row*width+col]=world.Memory.visited[row/p.cellRows*p.regionColumns+col/p.cellColumns]?(byte)255:(byte)0;
                Array.Copy(world.Memory.visited,visited,visited.Length);known.LoadRawTextureData(pixels);known.Apply(false,false);first=false;
            }
            material.SetMatrix("_WorldToMap",Matrix4x4.identity);
            commands.SetRenderTarget(color,RenderBufferLoadAction.Load,RenderBufferStoreAction.Store);
            commands.DrawMesh(triangle,Matrix4x4.identity,material,0,0);
        }
        public void Dispose(){
            if(camera)CameraCaptureBridge.RemoveCaptureAction(camera,Draw);
            if(cameraData)cameraData.requiresDepthOption=priorDepth;
            Release(triangle);Release(material);Release(known);Release(elevation);
        }
        static void Release(Object item){if(Application.isPlaying)Object.Destroy(item);else Object.DestroyImmediate(item);}
    }
}
