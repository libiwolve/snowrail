using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    public static class PcgWorldRuntimeAssets
    {
        public const string Path = PcgP1WorldAssets.Folder + "/P1Runtime.prefab";
        const string Key = "PcgWorldRuntimeRejectValidation";
        static int frames;
        static PcgWorldRuntimeAssets() { if (SessionState.GetBool(Key, false)) EditorApplication.update += CheckRejected; }

        public static GameObject Ensure()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path); if (prefab) return prefab;
            var world = PcgP1WorldAssets.Ensure();
            var root = new GameObject("P1Runtime");
            try
            {
                var map = new GameObject("Shared P1 Map"); map.transform.SetParent(root.transform, false);
                map.transform.position = world.mapSource.RootOffset;
                var system = map.AddComponent<PcgMapSystem>(); system.enabled = false; system.mapSource = world.mapSource; system.generationSettings = world.settings;
                var consumers = new GameObject("World Consumers"); consumers.transform.SetParent(map.transform, false); consumers.SetActive(false);
                var bootstrap = root.AddComponent<PcgWorldBootstrap>(); bootstrap.world = world; bootstrap.mapSystem = system; bootstrap.consumers = consumers;
                return PrefabUtility.SaveAsPrefabAsset(root, Path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        public static void ValidateRejectedInput()
        {
            Directory.CreateDirectory("Library/P1WorldEvidence");
            var prefab = Ensure();
            var bootstrap = prefab.GetComponent<PcgWorldBootstrap>();
            string file = System.IO.Path.Combine(Application.streamingAssetsPath, bootstrap.world.curveFile);
            var curve = JsonUtility.FromJson<Snowrail.Train.RailCurveFile>(File.ReadAllText(file));
            if (!string.IsNullOrEmpty(curve.signature)) throw new InvalidOperationException("This negative test requires the unsigned preview fixture; do not replace a formal input to run it.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PrefabUtility.InstantiatePrefab(prefab);
            SessionState.SetBool(Key, true); SessionState.SetFloat(Key + "start", (float)EditorApplication.timeSinceStartup);
            EditorApplication.update -= CheckRejected; EditorApplication.update += CheckRejected;
            EditorApplication.isPlaying = true;
        }

        static void CheckRejected()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + "start", 0) > 120) throw new Exception("Bootstrap rejection test timed out");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || ++frames < 10) return;
                var bootstrap = UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();
                if (!bootstrap) throw new Exception("Runtime bootstrap missing");
                if (bootstrap.IsReady || string.IsNullOrEmpty(bootstrap.Failure) || bootstrap.consumers.activeSelf ||
                    bootstrap.mapSystem.enabled || bootstrap.mapSystem.IsReady)
                    throw new Exception("Unsigned rail input activated consumers or allowed fallback map loading");
                File.WriteAllText("Library/P1WorldEvidence/runtime-rejection.txt", "PASS: real Play rejected unsigned P1 curve; consumer root stayed inactive, map service disabled and no fallback world loaded.\nAccepted final input and train Awake ordering still require integrated validation.\n");
                Finish(0);
            }
            catch (Exception error)
            {
                File.WriteAllText("Library/P1WorldEvidence/runtime-rejection.txt", "FAIL\n" + error); Finish(1);
            }
        }

        static void Finish(int code)
        {
            SessionState.SetBool(Key, false); EditorApplication.update -= CheckRejected;
            EditorApplication.isPlaying = false; EditorApplication.Exit(code);
        }

        public static void ValidateConfiguration()
        {
            Directory.CreateDirectory("Library/P1WorldEvidence");
            try
            {
                var prefab = Ensure(); var bootstrap = prefab.GetComponent<PcgWorldBootstrap>();
                if (!bootstrap || !bootstrap.world || !bootstrap.mapSystem || !bootstrap.consumers || bootstrap.consumers.activeSelf ||
                    bootstrap.mapSystem.mapSource != bootstrap.world.mapSource || bootstrap.mapSystem.generationSettings != bootstrap.world.settings)
                    throw new Exception("Runtime prefab is not bound to one P1 world or consumers start active");
                File.WriteAllText("Library/P1WorldEvidence/runtime-prefab.txt", "PASS: actual runtime prefab binds one P1 source/settings; consumers remain inactive until bootstrap verification.\nPlay ordering and accepted final rail still require runtime integration validation.\n");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                File.WriteAllText("Library/P1WorldEvidence/runtime-prefab.txt", "FAIL\n" + error); EditorApplication.Exit(1);
            }
        }
    }
}
