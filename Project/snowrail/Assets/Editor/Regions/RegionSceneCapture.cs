using System.IO;
using UnityEngine;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    internal static class RegionSceneCapture
    {
        public const string Art="Assets/Art/RegionExpeditionV02";
        public const string ProfilePath=Art+"/TwoRegions.asset";
        internal static bool OnlyDeparture{get;private set;}
        public static void BuildDeparture(){
            OnlyDeparture=true;try{RegionAtlasScene.Build();}finally{OnlyDeparture=false;}
        }
        internal static void Frame(Camera camera,Vector3 focus,float size)
        {camera.orthographic=true;camera.aspect=16f/9;RegionAtlasView.FrameMap(camera,focus,size);}
        // Read the retained scene without generating terrain or advancing the train.
        public static void CaptureDeparture(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            CaptureDepartureInScene();
        }
        internal static void CaptureDepartureInScene(){
            var view=Object.FindObjectOfType<RegionAtlasView>();
            if(view.startInOverview||!view.follow)throw new System.InvalidOperationException("当前场景未使用跟车开局。");
            var camera=view.mapCamera;var center=view.journey.cars[0].position;
            var folder="../../美术/地区远征-开局视角/"+Path.GetFileName(Path.GetDirectoryName(EditorSceneManager.GetActiveScene().path));
            Directory.CreateDirectory(folder);
            Frame(camera,center,view.nearSize);
            Capture(camera,Path.Combine(folder,"发车沙盘.png"));
            Debug.Log("发车沙盘视角："+center+"；垂直半幅="+view.nearSize+"。");
        }
        internal static void Capture(Camera camera,string path)
        {
            var target=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32);var previous=camera.targetTexture;var active=RenderTexture.active;var rect=camera.rect;
            try{camera.rect=new Rect(0,0,1,1);camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());Object.DestroyImmediate(image);}
            finally{camera.targetTexture=previous;camera.rect=rect;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);}
        }
    }
}
