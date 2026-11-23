using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>The tracked scene is an entry/template; the ignored local scene owns the baked world.</summary>
    [InitializeOnLoad]
    public static class PcgLocalSandbox
    {
        public const string TemplatePath = "Assets/Scenes/SandboxMap.unity";
        public const string LocalPath = "Assets/Scenes/SandboxMapLocal.unity";
        public const string CacheFolder = "Assets/LocalSandboxCache";

        static PcgLocalSandbox() { EditorApplication.playModeStateChanged += BeforePlay; }

        static void BeforePlay(PlayModeStateChange state)
        {
            if (Application.isBatchMode || state != PlayModeStateChange.ExitingEditMode ||
                (SceneManager.GetActiveScene().path != TemplatePath && SceneManager.GetActiveScene().path != LocalPath)) return;
            // The formal entry owns its industrial-demo preparation, including an empty local cache.
            if(SceneManager.GetActiveScene().path==TemplatePath&&UnityEngine.Object.FindObjectOfType<Snowrail.Map.Regions.SandboxSceneEntry>())return;
            EditorApplication.isPlaying=false;
            EditorApplication.delayCall+=()=>{try{Regions.SandboxSceneInstaller.Prepare(()=>EditorApplication.isPlaying=true);}catch(Exception e){Debug.LogException(e);}};
        }

        [MenuItem("Snowrail/沙盘交付/打开或首次生成本地沙盘")]
        public static void OpenOrCreate()
        {
            RequireEditMode();
            var scene = SceneManager.GetActiveScene();
            if (scene.path == LocalPath) return;
            if (scene.path != TemplatePath)
                throw new InvalidOperationException("请先打开 SandboxMap 轻量入口场景。");
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene)) throw new IOException("入口场景保存失败。");
            if (File.Exists(LocalPath)) { EditorSceneManager.OpenScene(LocalPath); return; }
            BuildLocal(scene);
        }

        public static void BuildLocal(Scene scene)
        {
            RequireEditMode();
            if (scene.path != TemplatePath && scene.path != LocalPath)
                throw new InvalidOperationException("只能从 SandboxMap 或 SandboxMapLocal 生成本地沙盘。");
            var bootstrap = PcgSceneDeliveryTools.FindBootstrap(scene);
            if (!bootstrap.IsReady) bootstrap.Generate();
            foreach (var scatter in Scatters(scene))
            {
                if (!scatter.transform.Cast<Transform>().Any(t => t.name.StartsWith("Trees_"))) scatter.Rebuild();
                foreach (var child in scatter.transform.Cast<Transform>().Where(t => t.name.StartsWith("Trees_")))
                    child.gameObject.hideFlags = HideFlags.None;
                scatter.generateOnLoad = false;
            }
            foreach (var owner in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PcgGeneratedContent>(true)))
                owner.KeepInScene();
            SaveMeshCache(scene, bootstrap);
            if (!EditorSceneManager.SaveScene(scene, LocalPath)) throw new IOException("本地沙盘保存失败。");
            Debug.Log("LOCAL_SANDBOX_READY: " + LocalPath + "；已保存，进入和退出 Play 均复用现有地图。");
        }

        [MenuItem("Snowrail/沙盘交付/重新生成并保存本地沙盘")]
        public static void Regenerate()
        {
            RequireEditMode();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != LocalPath) throw new InvalidOperationException("请先打开本地沙盘。");
            Backup(scene);
            PcgSceneDeliveryTools.FindBootstrap(scene).Generate();
            foreach (var scatter in Scatters(scene)) { scatter.generateOnLoad = true; scatter.Rebuild(); }
            BuildLocal(scene);
        }

        [MenuItem("Snowrail/沙盘交付/从本地沙盘导出轻量入口")]
        public static void ExportTemplate()
        {
            RequireEditMode();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != LocalPath) throw new InvalidOperationException("请先打开本地沙盘。");
            var bootstrap = PcgSceneDeliveryTools.FindBootstrap(scene);
            if (!bootstrap.IsReady) throw new InvalidOperationException("本地地图未生成，不能导出。");
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("本地场景保存失败。");
            var excluded = new List<GameObject> { bootstrap.GeneratedRoot.gameObject };
            var scatters = Scatters(scene);
            foreach (var scatter in scatters)
                excluded.AddRange(scatter.transform.Cast<Transform>().Where(t => t.name.StartsWith("Trees_")).Select(t => t.gameObject));
            var flags = excluded.Select(g => g.hideFlags).ToArray();
            var auto = scatters.Select(s => s.generateOnLoad).ToArray();
            BackupTemplate();
            try
            {
                foreach (var go in excluded) go.hideFlags = HideFlags.DontSave;
                foreach (var scatter in scatters) scatter.generateOnLoad = true;
                if (!EditorSceneManager.SaveScene(scene, TemplatePath, true)) throw new IOException("轻量入口导出失败。");
            }
            finally
            {
                for (int i = 0; i < excluded.Count; i++) excluded[i].hideFlags = flags[i];
                for (int i = 0; i < scatters.Length; i++) scatters[i].generateOnLoad = auto[i];
            }
            Debug.Log("SANDBOX_TEMPLATE_EXPORTED: 相机、UI、列车和生成配置已导出；本地完整地图保留。");
        }

        static HexTreeScatter[] Scatters(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<HexTreeScatter>(true)).ToArray();

        static void SaveMeshCache(Scene scene, PcgSceneBootstrap bootstrap)
        {
            var roots = new[] { bootstrap.GeneratedRoot }.Concat(Scatters(scene).Select(s => s.transform));
            var meshes = roots.SelectMany(t => t.GetComponentsInChildren<MeshFilter>(true))
                .Select(f => f.sharedMesh).Where(m => m && !AssetDatabase.Contains(m)).Distinct().ToArray();
            if (meshes.Length == 0) return;
            if (!AssetDatabase.IsValidFolder(CacheFolder)) AssetDatabase.CreateFolder("Assets", "LocalSandboxCache");
            var cache = ScriptableObject.CreateInstance<PcgLocalMeshCache>();
            cache.meshes = meshes;
            // Keep previous caches: scene backups and another local scene may still reference them.
            AssetDatabase.CreateAsset(cache, CacheFolder + "/Meshes-" + Guid.NewGuid().ToString("N") + ".asset");
            foreach (var mesh in meshes)
            {
                mesh.hideFlags = HideFlags.None;
                AssetDatabase.AddObjectToAsset(mesh, cache);
            }
            EditorUtility.SetDirty(cache);
            AssetDatabase.SaveAssets();
        }

        static void RequireEditMode()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("请退出 Play 后保存本地沙盘。");
        }

        static void Backup(Scene scene)
        {
            Directory.CreateDirectory("Library/SandboxLocalBackups");
            if (!EditorSceneManager.SaveScene(scene, "Library/SandboxLocalBackups/BeforeRegenerate.unity", true))
                throw new IOException("重生成前备份失败。");
        }

        static void BackupTemplate()
        {
            Directory.CreateDirectory("Library/SandboxLocalBackups");
            if (File.Exists(TemplatePath)) File.Copy(TemplatePath, "Library/SandboxLocalBackups/BeforeExport.unity", true);
        }
    }
}
