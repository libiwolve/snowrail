using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Snowrail.ArtTools
{
    // One already-built forest mesh. Compare motion at fixed camera angle with
    // exact pixel translations, plus the actual game's oblique overhead angle.
    public static class PcgForestMotionReview
    {
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_FOREST_MOTION");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                    throw new Exception("Independent editor required.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                bool shapes=Environment.GetEnvironmentVariable("P1_FOREST_SHAPES")=="1";
                var shader=Shader.Find(Environment.GetEnvironmentVariable("P1_FOREST_STAGGERED")=="1"?"Snowrail/Journey Forest Staggered Crowns":shapes?"Hidden/Snowrail/Forest shape transition":"Hidden/Snowrail/Forest motion candidate");
                var source=AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/ArtGuides/P1GroundForestOverview.mat");
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/LocalP1World/SharedSurface/Forest/Forest0279Overview.asset");
                if(!mesh||!source||!source.mainTexture||!shader||!shader.isSupported)throw new Exception("Expected saved forest, atlas and shaders.");
                var tree=new GameObject("One saved forest");tree.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=tree.AddComponent<MeshRenderer>();
                var candidate=new Material(shader);candidate.mainTexture=source.mainTexture;
                var camera=new GameObject("Motion camera").AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;
                camera.aspect=1280f/720;camera.farClipPlane=800;camera.allowMSAA=false;camera.allowHDR=false;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
                var target=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32);
                camera.targetTexture=target;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
                var prev=RenderTexture.active;
                foreach(bool zoom in shapes?new[]{false,true}:new[]{Environment.GetEnvironmentVariable("P1_FOREST_ZOOM")=="1"}){
                string sequence=shapes?Path.Combine(output,zoom?"zoom":"pan"):output;
                foreach(string arm in new[]{"old","new"})
                {
                    renderer.sharedMaterial=arm=="old"?source:candidate;
                    foreach(string view in new[]{"crossfade","sandbox","front"})
                    foreach(int size in new[]{24,80,220})
                    {
                        var v=view=="sandbox"?new Vector3(0,1.3f,-1).normalized:
                            view=="front"?new Vector3(0,.25f,-1).normalized:new Vector3(0,.57f,-Mathf.Sqrt(1-.57f*.57f));
                        camera.orthographicSize=size;camera.transform.rotation=Quaternion.LookRotation(-v,Vector3.up);
                        var start=mesh.bounds.center+v*300;
                        var folder=Path.Combine(sequence,arm,view+"-"+size);Directory.CreateDirectory(folder);
                        for(int n=0;n<=4;n++)
                        {
                            camera.transform.position=zoom?start:start+camera.transform.right*(n*(2f*size/720));
                            camera.orthographicSize=zoom?size*(1+.002f*n):size;
                            camera.Render();RenderTexture.active=target;
                            tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
                            File.WriteAllBytes(Path.Combine(folder,n+".png"),tex.EncodeToPNG());
                        }
                    }
                }
                File.WriteAllText(Path.Combine(sequence,"captured.txt"),"90 rendered frames on Forest0279: old and candidate, three angles/sizes, "+(zoom?"5 incremental centered zoom positions.":"5 exact horizontal pixel positions.")+" No scene saved; isolated forest only.");
                }
                camera.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(candidate);
                EditorApplication.Exit(0);
            }
            catch(Exception ex){if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(1);}
        }
    }
}

