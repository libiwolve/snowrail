using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Exercises actual SceneView callbacks in the independent interactive editor, without entering Play.</summary>
    public static class PcgSceneViewValidation
    {
        const string Output="Library/P1SceneViewPreview";
        static SceneView view;
        static double deadline;
        static int stage,renders,stableFrames,cycles;
        static Color32[] previousPixels;
        static byte[] bytes;
        static bool dirty;
        public static void Run()
        {
            Directory.CreateDirectory(Output);
            try
            {
                if(Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                    throw new InvalidOperationException("Use the independent interactive validation project.");
                PcgLandmarkScene.OpenCurrent();SessionState.SetBool("Snowrail.P1.EditDetail",true);
                bytes=File.ReadAllBytes(PcgLandmarkScene.ScenePath);dirty=EditorSceneManager.GetActiveScene().isDirty;
                view=EditorWindow.GetWindow<SceneView>();
                view.LookAt(GameObject.Find("P1 Environment Focus").transform.position,Quaternion.Euler(40,0,0),18,true,true);
                deadline=EditorApplication.timeSinceStartup+120;
                RenderPipelineManager.endCameraRendering+=Rendered;
                EditorApplication.update+=Tick;view.Repaint();
            }
            catch(Exception error){Finish(error.ToString());}
        }
        static void Rendered(ScriptableRenderContext context,Camera camera)
        {
            if(!view || camera!=view.camera)return;
            renders++;
            if(stage==0 && PcgSceneDetailPreview.ResidentCount>0 && !PcgSceneDetailPreview.Loading)
            {
                try
                {
                    var target=camera.targetTexture;
                    if(!target)throw new Exception("SceneView render target unavailable.");
                    var previous=RenderTexture.active;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                    try
                    {
                        RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();
                        var pixels=image.GetPixels32();
                        if(previousPixels!=null && !pixels.SequenceEqual(previousPixels))throw new Exception("Stationary SceneView changed pixels after detail finished loading.");
                        previousPixels=pixels;
                        if(stableFrames==0)File.WriteAllBytes(Output+$"/scene-view-near-{cycles}.png",image.EncodeToPNG());
                    }
                    finally{RenderTexture.active=previous;Object.DestroyImmediate(image);}
                    File.WriteAllText(Output+"/near.txt","Actual SceneView renders="+renders+"; resident="+PcgSceneDetailPreview.ResidentCount);
                    if(++stableFrames==20)stage=1;
                }
                catch(Exception error){Finish(error.ToString());}
            }
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Actual SceneView preview timed out.");
                if(Application.isPlaying)throw new Exception("Preview entered Play.");
                if(stage==1){view.LookAt(new Vector3(1039,0,525),Quaternion.Euler(55,0,0),1500,true,true);stage=2;}
                if(stage==2 && PcgSceneDetailPreview.ResidentCount==0 && !PcgSceneDetailPreview.Loading)
                {
                    if(EditorSceneManager.GetActiveScene().isDirty!=dirty || !bytes.SequenceEqual(File.ReadAllBytes(PcgLandmarkScene.ScenePath)))throw new Exception("SceneView preview changed the saved scene or dirty state.");
                    if(++cycles<3)
                    {
                        stage=0;stableFrames=0;previousPixels=null;
                        view.LookAt(GameObject.Find("P1 Environment Focus").transform.position,Quaternion.Euler(40,cycles*35,0),18,true,true);return;
                    }
                    File.WriteAllText(Output+"/verified.txt","PASS: actual non-Play SceneView, 3 near/far cycles at different angles, 60 ready near frames with identical stationary pixels, all meshes released at far; saved scene bytes and dirty state unchanged.\n");Finish(null);return;
                }
                view.Repaint();
            }
            catch(Exception error){Finish(error.ToString());}
        }
        static void Finish(string error)
        {
            EditorApplication.update-=Tick;RenderPipelineManager.endCameraRendering-=Rendered;
            if(error!=null)File.WriteAllText(Output+"/verified.txt","FAIL\n"+error);
            SessionState.SetBool("Snowrail.P1.EditDetail",false);EditorApplication.Exit(error==null?0:1);
        }
    }
}
