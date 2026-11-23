using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Renders saved environment assets at both settlements; deliberately not a runtime performance test.</summary>
    public static class PcgWorldEnvironmentCapture
    {
        public static void Run()
        {
            const string output="Library/P1EnvironmentCapture";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent validation project.");
                foreach(int site in new[]{76851,460694})Capture(site,output);
                File.WriteAllText(output+"/verified.txt","PASS: reopened saved environment and rendered both persisted towns with local terrain, actual rail surfaces and filtered forest.\nStatic captures only; detail loaded synchronously for inspection. Not streaming performance or train traversal acceptance.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static void Capture(int site,string output)
        {
            EditorSceneManager.OpenScene(PcgWorldEnvironment.ScenePath);
            PcgWorldEnvironment.VerifyExisting();
            var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
            var appearance=profile.world.settings.siteAppearances.Single(a=>a.centerCell==site);
            Vector3 center=appearance.position+profile.world.mapSource.RootOffset;
            var camera=Camera.main;camera.orthographic=true;camera.orthographicSize=32;
            camera.transform.position=center+new Vector3(25,65,-45);camera.transform.LookAt(center);
            var temporary=new List<GameObject>();var meshes=new List<Mesh>();
            try
            {
                foreach(var stream in Object.FindObjectsOfType<MapStreamController>())
                {
                    stream.enabled=false;stream.detail.enabled=false;
                    foreach(var chunk in stream.chunks)
                    {
                        chunk.overview.enabled=true;
                        if(chunk.WorldBounds.SqrDistance(center)>85*85)continue;
                        var data=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile));
                        using(var upload=new MapMeshUpload(data,"Environment capture detail"))
                        {
                            while(!upload.Step()){}
                            var mesh=upload.Take();meshes.Add(mesh);
                            var go=new GameObject("Temporary capture detail");temporary.Add(go);go.transform.SetParent(chunk.transform,false);
                            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=chunk.material;
                            chunk.overview.enabled=false;
                        }
                    }
                }
                var target=RenderTexture.GetTemporary(1280,720,24);var active=RenderTexture.active;
                var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
                try
                {
                    camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(output+"/town-"+site+".png",image.EncodeToPNG());
                }
                finally{camera.targetTexture=null;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(image);}
            }
            finally{foreach(var go in temporary)Object.DestroyImmediate(go);foreach(var mesh in meshes)Object.DestroyImmediate(mesh);}
        }
    }
}
