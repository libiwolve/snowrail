using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Checks actual SceneView pixels, including the first ready frame, through repeated LOD changes.</summary>
    public static class PcgSceneFlickerValidation
    {
        static string output,payload;
        static SceneView view;
        static GameObject marker;
        static Material nearMaterial,farMaterial;
        static MapDetailProfile detail;
        static MapStreamingProfile budget;
        static Mesh mesh;
        static StreamWriter frames;
        static byte[] sceneBytes;
        static double deadline;
        static int stage,settled,checkedFrames,badFrames,renderId,lastGui;
        static bool advance,finishing;
        static readonly float[] Sizes={18,1500,18,1500,18};
        public static void Run()
        {
            try
            {
                if(Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                    throw new InvalidOperationException("Use the independent interactive project.");
                var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-previewFlickerOutput");
                output=index>=0?args[index+1]:"Library/P1PreviewFlicker";Directory.CreateDirectory(output);
                PcgLandmarkScene.OpenCurrent();SessionState.SetBool("Snowrail.P1.EditDetail",true);
                sceneBytes=File.ReadAllBytes(PcgLandmarkScene.ScenePath);
                marker=GameObject.CreatePrimitive(PrimitiveType.Quad);marker.name="Transient preview pixel control";
                marker.transform.position=new Vector3(10000,10000,10000);
                marker.transform.localScale=Vector3.one*1000;
                Object.DestroyImmediate(marker.GetComponent<Collider>());
                mesh=Object.Instantiate(marker.GetComponent<MeshFilter>().sharedMesh);
                mesh.colors32=Enumerable.Repeat(new Color32(255,255,255,255),mesh.vertexCount).ToArray();
                nearMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")){hideFlags=HideFlags.HideAndDontSave};
                farMaterial=new Material(nearMaterial);nearMaterial.SetColor("_BaseColor",Color.red);farMaterial.SetColor("_BaseColor",Color.blue);
                var renderer=marker.GetComponent<MeshRenderer>();renderer.sharedMaterial=farMaterial;
                var chunk=marker.AddComponent<MapStreamChunk>();chunk.overview=renderer;chunk.material=nearMaterial;
                chunk.localBounds=mesh.bounds;chunk.relativeFile="EditorValidation/flicker-"+Guid.NewGuid().ToString("N")+".bytes";
                payload=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile);
                chunk.meshBytes=MapMeshWriter.Write(mesh,payload);
                detail=ScriptableObject.CreateInstance<MapDetailProfile>();detail.referenceTreeHeight=1.5f;detail.enterNearPixels=8;detail.leaveNearPixels=6;
                budget=ScriptableObject.CreateInstance<MapStreamingProfile>();budget.maxResidentChunks=1;budget.maxMeshMiB=1;
                var controller=marker.AddComponent<MapDetailController>();controller.profile=detail;
                var stream=marker.AddComponent<MapStreamController>();stream.profile=budget;stream.detail=controller;stream.chunks=new[]{chunk};
                EditorApplication.ExecuteMenuItem("Snowrail/编辑状态显示长途地图近景");
                EditorApplication.ExecuteMenuItem("Snowrail/编辑状态显示长途地图近景");
                view=EditorWindow.GetWindow<SceneView>();view.drawGizmos=false;view.sceneViewState.showFog=false;
                view.LookAt(marker.transform.position,Quaternion.identity,Sizes[0],true,true);
                frames=new StreamWriter(output+"/frames.csv"){AutoFlush=true};frames.WriteLine("render,stage,resident,loading,lastGuiRender,r,g,b,expected,pass");
                deadline=EditorApplication.timeSinceStartup+30;
                RenderPipelineManager.endCameraRendering+=Rendered;SceneView.duringSceneGui+=Gui;
                EditorApplication.update+=Tick;view.Repaint();
            }
            catch(Exception error){Finish(error.ToString());}
        }
        static void Gui(SceneView target){if(target==view && Event.current.type==EventType.Repaint)lastGui=renderId;}
        static void Rendered(ScriptableRenderContext context,Camera camera)
        {
            if(finishing || !view || camera!=view.camera || advance)return;
            try
            {
                renderId++;bool near=stage%2==0;
                bool ready=!PcgSceneDetailPreview.Loading && PcgSceneDetailPreview.ResidentCount==(near?1:0);
                if(!ready){if(renderId%30==0)frames.WriteLine($"{renderId},{stage},{PcgSceneDetailPreview.ResidentCount},{PcgSceneDetailPreview.Loading},{lastGui},waiting");return;}
                var target=camera.targetTexture;var previous=RenderTexture.active;
                var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
                Color color;
                try{RenderTexture.active=target;pixel.ReadPixels(new Rect(target.width/2,target.height/2,1,1),0,0);pixel.Apply();color=pixel.GetPixel(0,0);}
                finally{RenderTexture.active=previous;Object.DestroyImmediate(pixel);}
                bool pass=near?color.r>.7f && color.b<.3f:color.b>.7f && color.r<.3f;
                checkedFrames++;if(!pass)badFrames++;
                frames.WriteLine($"{renderId},{stage},{PcgSceneDetailPreview.ResidentCount},{PcgSceneDetailPreview.Loading},{lastGui},{color.r},{color.g},{color.b},{(near?"red":"blue")},{pass}");frames.Flush();
                if(settled==0 || (!pass && badFrames==1))
                {
                    var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                    try{RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(output+$"/stage-{stage}-{settled}.png",image.EncodeToPNG());}
                    finally{RenderTexture.active=previous;Object.DestroyImmediate(image);}
                }
                if(++settled>=20)advance=true;
            }
            catch(Exception error){Finish(error.ToString());}
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("SceneView pixel validation timed out.");
                if(Application.isPlaying)throw new Exception("Unexpected Play.");
                if(advance)
                {
                    advance=false;settled=0;stage++;
                    if(stage==Sizes.Length)
                    {
                        if(!sceneBytes.SequenceEqual(File.ReadAllBytes(PcgLandmarkScene.ScenePath)))throw new Exception("Saved scene changed.");
                        Finish(badFrames==0?null:$"Incorrect pixels in {badFrames}/{checkedFrames} ready renders.");return;
                    }
                    view.LookAt(marker.transform.position,Quaternion.identity,Sizes[stage],true,true);
                }
                view.Repaint();
            }
            catch(Exception error){Finish(error.ToString());}
        }
        static void Finish(string error)
        {
            if(finishing)return;finishing=true;
            EditorApplication.update-=Tick;RenderPipelineManager.endCameraRendering-=Rendered;SceneView.duringSceneGui-=Gui;
            frames?.Dispose();SessionState.SetBool("Snowrail.P1.EditDetail",false);
            foreach(var item in new Object[]{marker,mesh,nearMaterial,farMaterial,detail,budget})if(item)Object.DestroyImmediate(item);
            if(payload!=null){if(File.Exists(payload))File.Delete(payload);if(File.Exists(payload+".meta"))File.Delete(payload+".meta");}
            if(output!=null)File.WriteAllText(output+"/verified.txt",$"{(error==null?"PASS":"FAIL")}: {checkedFrames} checked actual SceneView frames; {badFrames} incorrect; no Play or scene save.\n"+error);
            EditorApplication.Exit(error==null?0:1);
        }
    }
}
