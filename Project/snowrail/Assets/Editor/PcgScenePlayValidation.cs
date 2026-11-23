using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    public static class PcgScenePlayValidation
    {
        static int frames;
        static float start;
        static readonly System.Collections.Generic.List<string> errors = new System.Collections.Generic.List<string>();
        static PcgScenePlayValidation()
        {
            if(SessionState.GetBool("SandboxDelivery.PlayTest",false)) Attach();
        }
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SandboxMap.unity");
            SessionState.SetBool("SandboxDelivery.PlayTest",true);
            SessionState.SetFloat("SandboxDelivery.StartTime",(float)EditorApplication.timeSinceStartup);
            Attach();
            EditorApplication.isPlaying=true;
        }
        static void Attach()
        {
            EditorApplication.update-=Tick;EditorApplication.update+=Tick;
            Application.logMessageReceived-=Log;Application.logMessageReceived+=Log;
        }
        static void Log(string condition,string stack,LogType type)
        {
            if(type==LogType.Exception || type==LogType.Error || type==LogType.Assert) errors.Add(condition);
        }
        static void Tick()
        {
            if(EditorApplication.timeSinceStartup-SessionState.GetFloat("SandboxDelivery.StartTime",0)>180) { Finish("FAIL timeout",1);return; }
            if(!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            frames++;
            if(frames<5)return;
            var roots=SceneManager.GetActiveScene().GetRootGameObjects();
            var bootstrap=roots.SelectMany(g=>g.GetComponentsInChildren<PcgSceneBootstrap>(true)).Single();
            var train=roots.SelectMany(g=>g.GetComponentsInChildren<TrainConvoy>(true)).Single();
            if(frames==5)start=train.Progress;
            if(frames<80)return;
            var scatter=roots.SelectMany(g=>g.GetComponentsInChildren<HexTreeScatter>(true)).Single();
            var map=roots.SelectMany(g=>g.GetComponentsInChildren<PcgMapSystem>(true)).Single();
            bool pass=bootstrap.IsReady && scatter.transform.childCount>0 && map.IsReady &&
                map.Root==bootstrap.transform && train.Progress>start && errors.Count==0;
            Finish((pass?"PASS":"FAIL")+" runtime generation, map root, legacy trees and moving train.\n"+
                "MapReady="+map.IsReady+" trees="+scatter.transform.childCount+" trainProgress="+start+" -> "+train.Progress+"\n"+
                string.Join("\n",errors),pass?0:1);
        }
        static void Finish(string message,int code)
        {
            SessionState.SetBool("SandboxDelivery.PlayTest",false);
            Directory.CreateDirectory("Library/SandboxDelivery");
            File.WriteAllText("Library/SandboxDelivery/play-verified.txt",message);
            Debug.Log(message);EditorApplication.Exit(code);
        }
    }
}
