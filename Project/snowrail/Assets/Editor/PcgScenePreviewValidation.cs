using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgScenePreviewValidation
    {
        const string Output="Library/P1EditorPreview";
        static PcgScenePreviewSession session;
        static Camera near,far;
        static RenderTexture target;
        static Renderer[] renderers;
        static bool[] enabledStates,forcedStates;
        static byte[] sceneBytes;
        static double deadline;
        static int stage,peakCount;
        static long peakBytes;
        static bool dirty;
        public static void Run()
        {
            Directory.CreateDirectory(Output);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent validation project.");
                PcgLandmarkScene.OpenCurrent();
                sceneBytes=File.ReadAllBytes(PcgLandmarkScene.ScenePath);
                near=Camera.main;near.orthographic=true;near.orthographicSize=14;near.enabled=false;
                var center=GameObject.Find("P1 Environment Focus").transform.position;
                near.transform.position=center+new Vector3(18,25,-24);near.transform.LookAt(center);
                var go=new GameObject("Editor preview far camera validation"){hideFlags=HideFlags.HideAndDontSave};
                far=go.AddComponent<Camera>();far.CopyFrom(near);far.orthographicSize=1000;
                far.transform.position=new Vector3(1039,1700,-700);far.transform.LookAt(new Vector3(1039,0,525));far.enabled=false;
                renderers=Object.FindObjectsOfType<Renderer>();enabledStates=renderers.Select(r=>r.enabled).ToArray();forcedStates=renderers.Select(r=>r.forceRenderingOff).ToArray();
                dirty=EditorSceneManager.GetActiveScene().isDirty;
                target=new RenderTexture(1280,720,24);target.Create();near.targetTexture=target;far.targetTexture=target;
                Capture(near,"near-before.png",false);
                session=new PcgScenePreviewSession(Object.FindObjectsOfType<MapStreamController>());
                stage=0;deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;
            }
            catch(Exception error){Finish(error.ToString());}
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Editor preview timed out.");
                if(Application.isPlaying)throw new Exception("Editor preview must not enter Play.");
                session.Tick(stage<2?new[]{near,far}:new[]{far});session.VerifyBudgets();
                peakCount=Math.Max(peakCount,session.Count);peakBytes=Math.Max(peakBytes,session.Bytes);
                if(session.Errors>0)throw new Exception("Editor preview load error.");
                if(stage==0 && !session.Loading && session.Count>0)
                {
                    Capture(near,"near-detail.png",true);CheckOriginals();stage=1;
                }
                else if(stage==1)
                {
                    session.BeforeRender(far);
                    if(renderers.Where((r,i)=>r.forceRenderingOff!=forcedStates[i]).Any())throw new Exception("Far camera hid overview because near camera loaded detail.");
                    session.Restore();Capture(far,"far-with-near-resident.png",true);stage=2;
                }
                else if(stage==2 && !session.Loading && session.Count==0)
                {
                    session.Dispose();session=null;CheckOriginals();
                    if(EditorSceneManager.GetActiveScene().isDirty!=dirty)throw new Exception("Preview changed scene dirty state.");
                    if(!sceneBytes.SequenceEqual(File.ReadAllBytes(PcgLandmarkScene.ScenePath)))throw new Exception("Preview changed saved scene bytes.");
                    File.WriteAllText(Output+"/verified.txt",$"PASS: editor-only async detail with disabled manually rendered cameras, shared LOD thresholds, per-stream budgets, near/far renders, far camera retains overview while near detail resides, complete release, renderer states restored, no Play, scene dirty flag and saved bytes unchanged.\nPeakResidentChunks={peakCount}\nPeakResidentBytes={peakBytes}\n");
                    Finish(null);
                }
            }
            catch(Exception error){Finish(error.ToString());}
        }
        static void CheckOriginals()
        {
            for(int i=0;i<renderers.Length;i++)
                if(renderers[i].enabled!=enabledStates[i] || renderers[i].forceRenderingOff!=forcedStates[i])throw new Exception("Preview left an original renderer changed.");
        }
        static void Capture(Camera camera,string name,bool detail)
        {
            var previous=RenderTexture.active;var texture=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                if(detail)session.BeforeRender(camera);
                camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1280,720),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name,texture.EncodeToPNG());
            }
            finally{session?.Restore();RenderTexture.active=previous;Object.DestroyImmediate(texture);}
        }
        static void Finish(string error)
        {
            EditorApplication.update-=Tick;session?.Dispose();session=null;
            if(error!=null)File.WriteAllText(Output+"/verified.txt","FAIL\n"+error);
            if(near)near.targetTexture=null;
            if(far){far.targetTexture=null;Object.DestroyImmediate(far.gameObject);}
            if(target){target.Release();Object.DestroyImmediate(target);}
            EditorApplication.Exit(error==null?0:1);
        }
    }
}
