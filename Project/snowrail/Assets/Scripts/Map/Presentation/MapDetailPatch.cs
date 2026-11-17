using UnityEngine;

namespace Snowrail.Map.Presentation
{
    public sealed class MapDetailPatch : MonoBehaviour
    {
        public Renderer nearRenderer;
        public Renderer farRenderer;
        public MapStreamChunk stream;
        public bool IsNear { get; private set; }
        public bool IsVisible { get; private set; }
        public Bounds WorldBounds => stream ? stream.WorldBounds : nearRenderer.bounds;

        public void Show(bool visible, bool near)
        {
            IsVisible = visible;
            IsNear = visible && near;
            if (stream) { stream.Request(visible, near); return; }
            if (nearRenderer) nearRenderer.enabled = IsNear;
            if (farRenderer) farRenderer.enabled = visible && !near;
        }
        public void RenderForCamera(bool near, Camera camera=null)
        {
            if(stream){stream.RenderForCamera(near,camera);return;}
            if(nearRenderer)nearRenderer.enabled=IsVisible&&near;
            if(farRenderer)farRenderer.enabled=IsVisible&&!near;
        }
    }
}
