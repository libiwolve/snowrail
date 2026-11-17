using UnityEngine;

namespace Snowrail.Map.Presentation
{
    /// <summary>One camera snapshot per synchronous chunk traversal, including custom
    /// projection matrices. Does not cache across camera movement or render callbacks.</summary>
    public readonly struct MapCameraProjection
    {
#if UNITY_EDITOR
        public static bool UseNativeForAudit;
#endif
        readonly Camera camera;
        readonly Matrix4x4 view,worldToClip;
        public MapCameraProjection(Camera camera)
        {this.camera=camera;view=camera.worldToCameraMatrix;worldToClip=camera.projectionMatrix*view;}
        internal bool SameAs(MapCameraProjection other) => ReferenceEquals(camera,other.camera) &&
            view.Equals(other.view) && worldToClip.Equals(other.worldToClip);
        public Vector3 Viewport(Vector3 world)
        {
#if UNITY_EDITOR
            if(UseNativeForAudit)return camera.WorldToViewportPoint(world);
#endif
            var p=view.MultiplyPoint3x4(world);
            var clip=worldToClip*new Vector4(world.x,world.y,world.z,1);
            // Native behavior at the projection singularity is platform-dependent.
            if(Mathf.Abs(p.z)<2f||Mathf.Abs(clip.w)<1e-6f)return camera.WorldToViewportPoint(world);
            return new Vector3(.5f*(clip.x/clip.w+1),.5f*(clip.y/clip.w+1),-p.z);
        }
    }
}
