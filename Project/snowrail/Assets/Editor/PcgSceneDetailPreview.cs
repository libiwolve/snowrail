using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    public static class PcgSceneDetailPreview
    {
        const string Key="Snowrail.P1.EditDetail";
        const string Menu="Snowrail/编辑状态显示长途地图近景";
        static PcgScenePreviewSession session;
        static int sceneHandle;
        static double nextTick;
        internal static int ResidentCount=>session?.Count??0;
        internal static bool Loading=>session?.Loading??false;
        static PcgSceneDetailPreview()
        {
            if(Application.isBatchMode)return;
            EditorApplication.update+=Update;
            RenderPipelineManager.beginCameraRendering+=BeforeRender;
            RenderPipelineManager.endCameraRendering+=AfterRender;
            AssemblyReloadEvents.beforeAssemblyReload+=Clear;
            EditorApplication.quitting+=Clear;
            EditorApplication.playModeStateChanged+=state=>Clear();
            EditorSceneManager.sceneClosing+=(scene,removing)=>Clear();
        }
        [MenuItem(Menu)]
        static void Toggle(){SessionState.SetBool(Key,!SessionState.GetBool(Key,true));Clear();SceneView.RepaintAll();}
        [MenuItem(Menu,true)]
        static bool Check(){UnityEditor.Menu.SetChecked(Menu,SessionState.GetBool(Key,true));return !EditorApplication.isPlayingOrWillChangePlaymode;}
        static void Update()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !SessionState.GetBool(Key,true))
            {Clear();return;}
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=PcgLandmarkScene.ScenePath || SceneManager.sceneCount!=1){Clear();return;}
            if(EditorApplication.timeSinceStartup<nextTick)return;
            nextTick=EditorApplication.timeSinceStartup+.02;
            try
            {
                if(session==null || sceneHandle!=scene.handle)
                {
                    Clear();sceneHandle=scene.handle;
                    session=new PcgScenePreviewSession(scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MapStreamController>()));
                }
                var cameras=SceneView.sceneViews.Cast<SceneView>().Where(v=>v && v.camera).Select(v=>v.camera).ToArray();
                int before=session.Count;session.Tick(cameras);session.VerifyBudgets();
                if(before!=session.Count || session.Loading)SceneView.RepaintAll();
            }
            catch(Exception error){Clear();SessionState.SetBool(Key,false);Debug.LogException(error);}
        }
        static void BeforeRender(ScriptableRenderContext context,Camera camera){session?.BeforeRender(camera);}
        static void AfterRender(ScriptableRenderContext context,Camera camera){session?.Restore();}
        static void Clear(){session?.Dispose();session=null;}
    }
}
