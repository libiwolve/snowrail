using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowrail.ArtTools
{
    /// <summary>Generation intermediates live with local caches, leaving Scenes for playable entry points.</summary>
    public static class PcgLocalScenePaths
    {
        public const string BuildStages="Assets/LocalP1World/BuildStages";
        public static void Ensure()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请在编辑状态准备本地生成场景。");
            if(!Directory.Exists(BuildStages)){Directory.CreateDirectory(BuildStages);AssetDatabase.Refresh();}
            foreach(string name in new[]{"P1TerrainReviewLocal","P1EnvironmentLocal","P1TrainJourneyLocal"})
            {
                string oldPath="Assets/Scenes/"+name+".unity",newPath=BuildStages+"/"+name+".unity";
                if(!File.Exists(oldPath))continue;
                if(File.Exists(newPath))throw new InvalidOperationException("生成中间场景同时存在新旧两份，请先核对，未覆盖："+name);
                if(SceneManager.GetSceneByPath(oldPath).isLoaded)throw new InvalidOperationException("请先保存并关闭旧生成中间场景，再打开当前长途沙盘："+name);
                string error=AssetDatabase.MoveAsset(oldPath,newPath);
                if(!string.IsNullOrEmpty(error))throw new IOException("无法归入本地生成缓存："+error);
            }
        }
    }
}
