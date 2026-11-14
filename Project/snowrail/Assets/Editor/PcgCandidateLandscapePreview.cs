using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Terrain-only comparison at world and regional scales; no saved scene or publication.</summary>
    internal static class PcgCandidateLandscapePreview
    {
        [Serializable] sealed class View {public string name;public Vector3 target,camera;public float size;}
        [Serializable] sealed class Report {public string scope;public int stride,chunks;public View[] views;}
        public static void Capture(MapData baseline,MapData candidate,PcgWorldPresentation profile,string output)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)throw new Exception("Landscape preview requires graphics.");
            string profilePath=AssetDatabase.GetAssetPath(profile);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(profilePath);
            var local=Object.Instantiate(profile);local.chunkCells=64;local.overviewStride=4;
            var camera=new GameObject("Landscape comparison camera").AddComponent<Camera>();
            camera.enabled=false;camera.orthographic=true;camera.nearClipPlane=.1f;camera.farClipPlane=5000;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.09f,.13f,.17f);
            var light=new GameObject("Landscape comparison sun").AddComponent<Light>();
            light.type=LightType.Directional;light.intensity=1.1f;light.transform.rotation=Quaternion.Euler(32,-30,0);
            var render=new RenderTexture(1920,1080,24);render.Create();camera.targetTexture=render;
            var previous=RenderTexture.active;var meshes=new List<Mesh>();var root=new GameObject("Unsaved candidate landscape");
            var views=new List<View>();
            float width=baseline.Cols*baseline.CellW,depth=baseline.Rows*1.5f;
            var center=new Vector3(width*.5f,10,depth*.5f);
            views.Add(new View{name="world",target=center,camera=center+new Vector3(0,1800,-600),size=Mathf.Max(depth*.65f,width*.32f)});
            for(int band=0;band<3;band++)
            {
                // Stable regional sampling: largest real added height in each third, not hand-selected scenery.
                int index=band;
                var peak=candidate.Cells.Where(c=>c.X>=width*index/3&&c.X<width*(index+1)/3&&!c.HasWater)
                    .OrderByDescending(c=>PcgWorldTerrainGeometry.Surface(c)-PcgWorldTerrainGeometry.Surface(baseline.Cells[c.Index])).First();
                var target=new Vector3(peak.X,PcgWorldTerrainGeometry.Surface(peak),peak.Z);
                views.Add(new View{name=new[]{"west","middle","east"}[band]+"-cell-"+peak.Index,target=target,camera=target+new Vector3(200,360,-420),size=245});
            }
            try
            {
                foreach(bool after in new[]{false,true})
                {
                    var map=after?candidate:baseline;
                    for(int row=0;row<map.Rows;row+=local.chunkCells)for(int col=0;col<map.Cols;col+=local.chunkCells)
                    {
                        var mesh=PcgWorldTerrainGeometry.Overview(map,local,col,row,"Landscape overview");meshes.Add(mesh);
                        var part=new GameObject("Terrain");part.transform.SetParent(root.transform,false);
                        part.AddComponent<MeshFilter>().sharedMesh=mesh;part.AddComponent<MeshRenderer>().sharedMaterial=profile.terrainMaterial;
                    }
                    foreach(var view in views)
                    {
                        camera.transform.position=view.camera;camera.transform.LookAt(view.target);camera.orthographicSize=view.size;
                        var picture=new Texture2D(1920,1080,TextureFormat.RGB24,false);
                        try
                        {
                            camera.Render();RenderTexture.active=render;picture.ReadPixels(new Rect(0,0,1920,1080),0,0);picture.Apply();
                            File.WriteAllBytes(Path.Combine(output,view.name+(after?"-after.png":"-before.png")),picture.EncodeToPNG());
                        }
                        finally{Object.DestroyImmediate(picture);}
                    }
                    foreach(var mesh in meshes)Object.DestroyImmediate(mesh);meshes.Clear();
                    foreach(Transform child in root.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                }
                File.WriteAllText(output+"/landscape-views.json",JsonUtility.ToJson(new Report{scope="Production overview terrain and material; identical before/after cameras. No trees, track, train, scene save or runtime streaming acceptance. Overview sampling can omit narrow features.",stride=local.overviewStride,
                    chunks=Mathf.CeilToInt(candidate.Cols/64f)*Mathf.CeilToInt(candidate.Rows/64f),views=views.ToArray()},true));
            }
            finally
            {
                RenderTexture.active=previous;camera.targetTexture=null;render.Release();Object.DestroyImmediate(render);
                foreach(var mesh in meshes)Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(root);Object.DestroyImmediate(local);Object.DestroyImmediate(light.gameObject);Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
