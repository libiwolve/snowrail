using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    internal static class WinterTurnoutDrive
    {
        const string Run="Snowrail.TurnoutDrive",Return="Snowrail.TurnoutReturn";
        const string Grain="Assets/LocalWinterFoodWorldV01/GrainDelivery.unity";
        static WinterTurnoutDrive(){EditorApplication.playModeStateChanged+=Changed;
            EditorApplication.update+=()=>{if(EditorApplication.isPlaying&&!string.IsNullOrEmpty(SessionState.GetString(Run,"")))EditorApplication.QueuePlayerLoopUpdate();};}
        [MenuItem("Snowrail/实车验证粮运岔口",false,6)]
        static void Start(){
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||SceneManager.sceneCount!=1||string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("请在单个已保存场景的编辑模式启动粮运行车。");
            var original=scene.path;var delivery=EditorSceneManager.OpenScene(Grain);PcgSavedWorldScene.Verify(delivery);
            var layer=UnityEngine.Object.FindObjectOfType<Snowrail.Map.Presentation.PcgBranchExteriorLayer>();
            if(!layer.transform.Find(WinterTurnoutPlacement.RootName))throw new InvalidOperationException("请先接入道岔外观。");
            var dir=Path.GetFullPath("../../美术/主项目集成-2026-11-12/turnout/drive-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(dir);SessionState.SetString(Return,original);SessionState.SetString(Run,dir);EditorApplication.EnterPlaymode();
        }
        static void Changed(PlayModeStateChange mode){
            if(mode!=PlayModeStateChange.EnteredEditMode||string.IsNullOrEmpty(SessionState.GetString(Run,"")))return;
            var original=SessionState.GetString(Return,"");SessionState.EraseString(Run);SessionState.EraseString(Return);
            EditorApplication.delayCall+=()=>{if(!Application.isPlaying&&SceneManager.GetActiveScene().path==Grain&&!SceneManager.GetActiveScene().isDirty&&File.Exists(original))EditorSceneManager.OpenScene(original);};
        }
    }
}
