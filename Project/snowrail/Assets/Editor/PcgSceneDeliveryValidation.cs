using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Train;
using Object = UnityEngine.Object;
using Debug = UnityEngine.Debug;

namespace Snowrail.ArtTools
{
    public static class PcgSceneDeliveryValidation
    {
        const string ScenePath = "Assets/Scenes/SandboxMap.unity";
        static string Output
        {
            get
            {
                var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-sandboxReport");
                var path = i >= 0 ? args[i + 1] : "Library/SandboxDelivery";
                Directory.CreateDirectory(path); return path;
            }
        }

        public static void ConvertAndVerify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var rootNames = scene.GetRootGameObjects().Select(g => g.name).OrderBy(n => n).ToArray();
            var train = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TrainConvoy>(true)).Single();
            var trainBefore = EditorJsonUtility.ToJson(train);
            var timer = Stopwatch.StartNew();
            PcgSceneDeliveryTools.Convert(scene, ScenePath);
            if (EditorJsonUtility.ToJson(train) != trainBefore) throw new Exception("列车配置被改变。");
            if (!rootNames.SequenceEqual(scene.GetRootGameObjects().Select(g => g.name).OrderBy(n => n))) throw new Exception("场景根对象被改变。");
            File.WriteAllText(Path.Combine(Output,"conversion.txt"),"PASS: authored roots and train component preserved; conversion seconds=" + timer.Elapsed.TotalSeconds);
            Verify();
        }

        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var bootstrap = PcgSceneDeliveryTools.FindBootstrap(scene);
            if (bootstrap.IsReady) throw new Exception("生成结果被保存进了场景。");
            var bytes = new FileInfo(ScenePath).Length;
            if (bytes > 5 * 1024 * 1024) throw new Exception("轻量场景仍超过 5 MiB。");
            var timer = Stopwatch.StartNew(); bootstrap.Generate(); timer.Stop();
            var count = VerifyWorld(bootstrap);
            var first = Fingerprint(bootstrap.GeneratedRoot);
            var marker = new GameObject("Authored-marker"); marker.transform.SetParent(bootstrap.transform, false);
            var oldMeshes = bootstrap.GeneratedRoot.GetComponentsInChildren<MeshFilter>(true)
                .Select(f => f.sharedMesh).Where(m => m && !AssetDatabase.Contains(m)).Distinct().ToArray();
            bootstrap.Generate();
            if (oldMeshes.Any(m => m)) throw new Exception("重生成泄漏临时网格。");
            if (!marker || VerifyWorld(bootstrap) != count || Fingerprint(bootstrap.GeneratedRoot) != first)
                throw new Exception("重生成改变了输入无关的地图结果或删除了手工对象。");
            var savedRecipe = bootstrap.recipe; bootstrap.recipe = null;
            bool rejected = false;
            try { bootstrap.Generate(); } catch (InvalidOperationException) { rejected = true; }
            finally { bootstrap.recipe = savedRecipe; }
            if (!rejected || !bootstrap.IsReady || Fingerprint(bootstrap.GeneratedRoot) != first)
                throw new Exception("失败生成没有保留旧预览。");
            Object.DestroyImmediate(marker);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存测试失败。");
            if (new FileInfo(ScenePath).Length > 5 * 1024 * 1024) throw new Exception("预览保存后场景膨胀。");
            var deps = AssetDatabase.GetDependencies(ScenePath, true).Where(File.Exists).OrderBy(p => p).ToArray();
            File.WriteAllLines(Path.Combine(Output,"scene-dependencies.txt"), deps);
            var large = deps.Where(p => new FileInfo(p).Length >= 100L * 1024 * 1024).ToArray();
            if (large.Length > 0) throw new Exception("依赖超过普通 GitHub 文件限制：" + string.Join(",",large));
            var missing = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (missing != 0) throw new Exception("存在缺失脚本。");
            EditorSceneManager.OpenScene(ScenePath);
            if (PcgSceneDeliveryTools.FindBootstrap(SceneManager.GetActiveScene()).IsReady) throw new Exception("预览不应持久化。");
            File.WriteAllText(Path.Combine(Output,"verified.txt"),
                "PASS: generate twice, deterministic geometry, old transient meshes released, authored child preserved, failure rollback, save/reopen stays lightweight, 3 towns and railway, no missing scripts.\n"+
                "Scene bytes="+new FileInfo(ScenePath).Length+"\nGenerate seconds="+timer.Elapsed.TotalSeconds+"\nMesh filters="+count+"\nDependencies="+deps.Length+"\nDependency bytes="+deps.Sum(p=>new FileInfo(p).Length)+"\nFingerprint="+first+"\n");
            Debug.Log("SANDBOX_DELIVERY_VERIFIED");
        }

        static int VerifyWorld(PcgSceneBootstrap bootstrap)
        {
            var root = bootstrap.GeneratedRoot;
            if (!root || !root.Find("[PCG地形]") || !root.Find("[PCG树]") || !root.Find("[PCG铁轨-河湾样式]")) throw new Exception("生成层缺失。");
            var towns = root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("[Town")).ToArray();
            foreach (int id in new[]{12941,9445,18974})
                if (towns.Count(t=>t.name.StartsWith("[Town"+id+"]"))!=1) throw new Exception("城镇缺失或重复："+id);
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.sharedMaterials.Any(m=>!m || !m.shader)) throw new Exception("生成物材质缺失："+renderer.name);
            return root.GetComponentsInChildren<MeshFilter>(true).Length;
        }

        static string Fingerprint(Transform root)
        {
            using (var hash = System.Security.Cryptography.SHA256.Create())
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
                foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    writer.Write(f.name); writer.Write(f.transform.localToWorldMatrix.ToString("R"));
                    foreach (var v in f.sharedMesh.vertices) { writer.Write(v.x);writer.Write(v.y);writer.Write(v.z); }
                    foreach (var t in f.sharedMesh.triangles) writer.Write(t);
                }
                return BitConverter.ToString(hash.ComputeHash(stream.ToArray())).Replace("-", "");
            }
        }
    }
}
