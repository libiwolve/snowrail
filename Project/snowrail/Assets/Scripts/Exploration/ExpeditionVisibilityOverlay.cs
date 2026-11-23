using System;
using Snowrail.Map.Regions;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Snowrail.Exploration
{
    // Reuse the sandbox depth fog, with exploration knowledge as its mask.
    // No train/world dependency and no independent cloud geometry.
    public sealed class ExpeditionVisibilityOverlay : IDisposable
    {
        readonly Camera camera;
        readonly Material material;
        readonly Mesh triangle;
        readonly UniversalAdditionalCameraData cameraData;
        readonly CameraOverrideOption priorDepth;
        readonly int pass;
        public bool Enabled { get; set; } = true;

        public ExpeditionVisibilityOverlay(Camera camera, Texture2D coverage, Vector4 rect, float floor, Vector4 air)
        {
            this.camera = camera;
            var profile = Resources.Load<SandboxAtmosphereProfile>(SandboxAtmosphereProfile.ResourcePath);
            if (!camera || !profile || !profile.visibilityShader)
                throw new MissingReferenceException("探险需要相机和 Sandbox/Atmosphere 的同源雾着色器。");
            material = new Material(profile.visibilityShader) { name = "探险 · 沙盘同源深度雾" };
            pass = material.FindPass("DiscoveryFog");
            material.SetFloat("_CoverageMode", 1);
            material.SetTexture("_Coverage", coverage);
            material.SetVector("_CoverageRect", rect);
            material.SetVector("_CoverageAir", air);
            material.SetVector("_WorldRect", new Vector4(rect.x, rect.y, rect.x + rect.z, rect.y + rect.w));
            material.SetFloat("_Floor", floor);
            material.SetFloat("_ShowTable", 1);
            material.SetVector("_Train", new Vector4(0, floor, 0, 1));
            var tint = profile.dayHaze;
            material.SetColor("_Haze", QualitySettings.activeColorSpace == ColorSpace.Linear ? tint.linear : tint);
            material.SetVector("_Air", new Vector4(0, 0, 0, profile.airSaturation));
            material.SetVector("_Cloud", new Vector4(profile.cloudOpacity, profile.cloudScale, profile.cloudSpeed, 0));
            triangle = new Mesh { name = "探险深度雾全屏三角" };
            triangle.vertices = new[] { new Vector3(-1, -1), new Vector3(3, -1), new Vector3(-1, 3) };
            triangle.triangles = new[] { 0, 1, 2 };
            triangle.bounds = new Bounds(Vector3.zero, Vector3.one * 10000);
            cameraData = camera.GetUniversalAdditionalCameraData();
            priorDepth = cameraData.requiresDepthOption;
            cameraData.requiresDepthTexture = true;
            CameraCaptureBridge.AddCaptureAction(camera, Draw);
        }

        void Draw(RenderTargetIdentifier target, CommandBuffer cmd)
        {
            if (!Enabled || !camera) return;
            material.SetFloat("_MistTime", (float)(Time.realtimeSinceStartupAsDouble % 8192));
            material.SetVector("_Eye", camera.transform.position);
            material.SetMatrix("_InverseViewProjection", (GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix).inverse);
            cmd.SetRenderTarget(target, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            cmd.DrawMesh(triangle, Matrix4x4.identity, material, 0, pass);
        }

        public void Dispose()
        {
            if (!ReferenceEquals(camera, null)) CameraCaptureBridge.RemoveCaptureAction(camera, Draw);
            if (cameraData) cameraData.requiresDepthOption = priorDepth;
            Release(material); Release(triangle);
        }
        static void Release(UnityEngine.Object value)
        {
            if (!value) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
