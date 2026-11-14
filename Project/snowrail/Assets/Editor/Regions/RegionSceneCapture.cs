using System.IO;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    internal static class RegionSceneCapture
    {
        public const string Art="Assets/Art/RegionExpeditionV02";
        public const string ProfilePath=Art+"/TwoRegions.asset";
        internal static void Frame(Camera camera,Vector3 focus,float size)
        {camera.orthographic=true;camera.orthographicSize=size;camera.aspect=16f/9;camera.transform.position=focus+new Vector3(0,1.5f,-1).normalized*size*3;camera.transform.LookAt(focus);}
        internal static void Capture(Camera camera,string path)
        {
            var target=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32);var previous=camera.targetTexture;var active=RenderTexture.active;var rect=camera.rect;
            try{camera.rect=new Rect(0,0,1,1);camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());Object.DestroyImmediate(image);}
            finally{camera.targetTexture=previous;camera.rect=rect;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);}
        }
    }
}
