using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Temporary local integration relay. Removed after this authorized delivery.
[InitializeOnLoad]
public static class CodexThirdTownBridge
{
    const string Folder="E:/Desktop/my-project/snowrail/美术/第三城镇-v01";
    static double next;
    static CodexThirdTownBridge(){EditorApplication.update+=Tick;}
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<next || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        next=EditorApplication.timeSinceStartup+2;
        var path=Folder+"/editor-request.txt";if(!File.Exists(path))return;
        var command=File.ReadAllText(path).Trim();File.Delete(path);
        try
        {
            if(command=="status")
                File.WriteAllText(Folder+"/editor-status.txt","playing="+EditorApplication.isPlaying+"\n"+string.Join("\n",Enumerable.Range(0,SceneManager.sceneCount).Select(i=>{var s=SceneManager.GetSceneAt(i);return s.path+" dirty="+s.isDirty;})));
            else if(command=="integrate")
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play mode before settlement integration.");
                var type=typeof(CodexThirdTownBridge).Assembly.GetType("Snowrail.ArtTools.ThirdTownSceneIntegration");
                type.GetMethod("Apply").Invoke(null,null);
                File.WriteAllText(Folder+"/editor-integration.txt","SUCCESS");
            }
            else throw new InvalidOperationException("Unknown integration command.");
        }
        catch(Exception e){File.WriteAllText(Folder+"/editor-error.txt",e.ToString());Debug.LogException(e);}
    }
}
