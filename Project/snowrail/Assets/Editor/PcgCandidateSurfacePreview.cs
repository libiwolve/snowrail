using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Unsaved, independent before/after patches using the production terrain builder and material.</summary>
    internal static class PcgCandidateSurfacePreview
    {
        public static void Capture(MapData baseline,MapData candidate,PcgWorldPresentation profile,int[] cells,string output)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new InvalidOperationException("Surface preview requires a graphics device.");
            string profilePath=AssetDatabase.GetAssetPath(profile);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(profilePath);
            var camera=new GameObject("Candidate comparison camera").AddComponent<Camera>();
            camera.enabled=false;camera.orthographic=true;camera.orthographicSize=16;camera.nearClipPlane=.1f;camera.farClipPlane=200;
            bool high=Array.IndexOf(Environment.GetCommandLineArgs(),"-surfacePreviewHigh")>=0;
            if(high)camera.orthographicSize=24;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.09f,.13f,.17f);
            var light=new GameObject("Candidate comparison light").AddComponent<Light>();
            light.type=LightType.Directional;light.intensity=1.1f;light.transform.rotation=Quaternion.Euler(48,-30,0);
            var render=new RenderTexture(1280,720,24);render.Create();camera.targetTexture=render;
            var patch=new GameObject("Candidate terrain patch");var filter=patch.AddComponent<MeshFilter>();
            patch.AddComponent<MeshRenderer>().sharedMaterial=profile.terrainMaterial;
            var local=Object.Instantiate(profile);local.chunkCells=32;
            var previous=RenderTexture.active;
            try
            {
                foreach(int id in cells)
                {
                    var cell=baseline.Cells[id];
                    var center=new Vector3(cell.X,PcgWorldTerrainGeometry.Surface(candidate.Cells[id]),cell.Z);
                    camera.transform.position=center+(high?new Vector3(12,90,-20):new Vector3(24,28,-32));camera.transform.LookAt(center);
                    int col=Mathf.Clamp(id%baseline.Cols-16,0,baseline.Cols-32),row=Mathf.Clamp(id/baseline.Cols-16,0,baseline.Rows-32);
                    foreach(bool after in new[]{false,true})
                    {
                        var mesh=PcgWorldTerrainGeometry.Detail(after?candidate:baseline,local,col,row,"Candidate comparison");
                        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
                        try
                        {
                            filter.sharedMesh=mesh;camera.Render();RenderTexture.active=render;
                            image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
                            File.WriteAllBytes(Path.Combine(output,$"cell-{id}-{(after?"after":"before")}.png"),image.EncodeToPNG());
                        }
                        finally{filter.sharedMesh=null;Object.DestroyImmediate(mesh);Object.DestroyImmediate(image);}
                    }
                }
            }
            finally
            {
                RenderTexture.active=previous;camera.targetTexture=null;render.Release();Object.DestroyImmediate(render);
                Object.DestroyImmediate(local);Object.DestroyImmediate(patch);Object.DestroyImmediate(light.gameObject);Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
