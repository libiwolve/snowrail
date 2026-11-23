using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    // Runs the existing route selector against the live driver; never saves runtime changes.
    [InitializeOnLoad]
    internal static class GrainRouteControlsReview
    {
        const string Key="Snowrail.RouteControlsReview", Return=Key+".Return";
        const string Grain="Assets/LocalWinterFoodWorldV01/GrainDelivery.unity";
        static double began;
        static bool selected, background, held;
        static GrainRouteControlsReview(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}

        [MenuItem("Snowrail/开发诊断/核对基础选路反馈")]
        static void Start(){
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||SceneManager.sceneCount!=1||string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("请先保存当前场景并退出运行。");
            string original=scene.path;
            EditorSceneManager.OpenScene(Grain);
            string dir=Path.GetFullPath("../../美术/主项目集成-2026-11-12/route-controls/"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(dir);
            SessionState.SetString(Return,original);SessionState.SetString(Key,dir);EditorApplication.EnterPlaymode();
        }
        static void Changed(PlayModeStateChange state){
            if(string.IsNullOrEmpty(SessionState.GetString(Key,"")))return;
            if(state==PlayModeStateChange.EnteredPlayMode){began=EditorApplication.timeSinceStartup;selected=false;background=Application.runInBackground;held=true;Application.runInBackground=true;}
            if(state==PlayModeStateChange.ExitingPlayMode&&held){Application.runInBackground=background;held=false;}
            if(state!=PlayModeStateChange.EnteredEditMode)return;
            string original=SessionState.GetString(Return,"");SessionState.EraseString(Key);SessionState.EraseString(Return);
            EditorApplication.delayCall+=()=>{if(!Application.isPlaying&&!SceneManager.GetActiveScene().isDirty&&SceneManager.GetActiveScene().path==Grain&&File.Exists(original))EditorSceneManager.OpenScene(original);};
        }
        static string Feedback(PcgGrainJunction j)=>(string)typeof(PcgGrainJunction).GetField("selectionFeedback",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(j);
        static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        static void Tick(){
            string dir=SessionState.GetString(Key,"");
            if(string.IsNullOrEmpty(dir)||!EditorApplication.isPlaying||began==0)return;
            try{
                if(EditorApplication.timeSinceStartup-began>90)throw new TimeoutException("等待实际列车越过改选点超时。");
                EditorApplication.QueuePlayerLoopUpdate();
                var j=UnityEngine.Object.FindObjectOfType<PcgGrainJunction>();
                if(!j||!j.Ready||!j.train||!j.train.Ready)return;
                var train=j.train;
                if(!selected){
                    Require(j.showRouteControls,"基础面板未启用");
                    Require(j.TrySelect(false)&&!train.RouteToBranch&&Feedback(j)=="已选继续干线","干线改选或反馈失败");
                    Require(j.TrySelect(true)&&train.RouteToBranch&&Feedback(j)=="已选支线","支线改选或反馈失败");
                    File.WriteAllText(Path.Combine(dir,"selection.txt"),"Live GrainDelivery: main and branch accepted through TrySelect; matching feedback. Three cars: "+train.CarCount+". Start head: "+train.HeadS+"; commit: "+train.LastSwitchHeadS+"\n");
                    selected=true;return;
                }
                if(train.HeadS>train.LastSwitchHeadS)return;
                Require(!j.TrySelect(false)&&train.RouteToBranch&&Feedback(j)=="已过改选点，本趟线路已锁定","越过改选点后拒绝或反馈失败");
                File.AppendAllText(Path.Combine(dir,"selection.txt"),"PASS: normal Update drove past commit; late main request rejected; branch retained; locked feedback matched. Head: "+train.HeadS+". No seek/speed/route edits. API/state check only, not physical key/button or GUI pixel verification.\n");
                EditorApplication.ExitPlaymode();
            }catch(Exception e){File.WriteAllText(Path.Combine(dir,"error.txt"),e.ToString());Debug.LogException(e);EditorApplication.ExitPlaymode();}
        }
    }
}
