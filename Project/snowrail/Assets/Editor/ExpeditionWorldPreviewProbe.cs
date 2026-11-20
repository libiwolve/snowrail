using System.IO;
using System.Linq;
using Snowrail.Exploration;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>在真实探险场景里用沙盘美术跑一遍生成器，渲前后对照图（不保存场景）。</summary>
    public static class ExpeditionWorldPreviewProbe
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        static string ContextPath => Path.Combine(Root, "Docs/Examples/ExplorationContextV1/timber-approach.json");
        static string OutputPath => Path.Combine(Root, "Docs/探险图沙盘化-林材镇-预览.png");
        static string FogPath => Path.Combine(Root, "Docs/探险图沙盘化-林材镇-迷雾.png");

        [MenuItem("Snowrail/探险/预览沙盘化地图（林材镇）")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity", OpenSceneMode.Single);
            var gen = Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if (gen == null) throw new System.InvalidOperationException("探险场景缺少 ExpeditionPCGGenerator");

            var context = PcgExplorationContext.FromJson(File.ReadAllText(ContextPath));
            ExpeditionContextSlot.Clear();

            var worldArt = AssetDatabase.LoadAssetAtPath<ExpeditionWorldArt>(ExpeditionWorldArtBuilder.Path);
            if (worldArt == null) { ExpeditionWorldArtBuilder.Build(); worldArt = AssetDatabase.LoadAssetAtPath<ExpeditionWorldArt>(ExpeditionWorldArtBuilder.Path); }

            var so = new SerializedObject(gen);
            so.FindProperty("_previewContext").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Art/ExpeditionTerrainContexts/TimberApproach.json");
            so.FindProperty("_worldArt").boolValue = true;
            so.FindProperty("_worldArtAsset").objectReferenceValue = worldArt;
            so.ApplyModifiedPropertiesWithoutUndo();
            gen.EditorAutoBindArt();
            gen.GenerateAll();

            var fog = Object.FindObjectOfType<ExpeditionFogOfWar>();
            if (fog != null) fog.SetDebugRevealAll(true);

            GameObject camGo = null;
            RenderTexture rt = null;
            try
            {
                var cam = Camera.main != null ? Camera.main : Object.FindObjectOfType<Camera>();
                if (cam == null)
                {
                    camGo = new GameObject("ProbeCamera");
                    cam = camGo.AddComponent<Camera>();
                }
                // Keep the fixed comparison framing wide enough for the complete 15x9 map.
                // Play mode uses ExpeditionMapCameraRig's zoom-dependent pitch.
                float fov = 22f;
                float dist = 42f;
                float pitchDeg = 48f;
                cam.orthographic = false;
                cam.fieldOfView = fov;
                cam.useOcclusionCulling = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.10f, 0.12f, 0.16f);
                Vector3 target = new Vector3(0f, 0f, -1.6f);
                float pitch = pitchDeg * Mathf.Deg2Rad;
                cam.transform.SetPositionAndRotation(
                    target + new Vector3(0f, Mathf.Sin(pitch) * dist, -Mathf.Cos(pitch) * dist),
                    Quaternion.Euler(48f, 0f, 0f));

                rt = new RenderTexture(1600, 1000, 24) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();

                Save(rt, OutputPath);

                if (fog != null)
                {
                    fog.SetDebugRevealAll(false);
                    cam.Render();
                    Save(rt, FogPath);
                    fog.SetDebugRevealAll(true);
                }

                // 两张近距离示意图：节点（台地+路标+地标）与起点车站。
                var anchors = new System.Collections.Generic.List<Transform>();
                foreach (var t in gen.GetComponentsInChildren<Transform>())
                    if (t.name.StartsWith("BP_N_")) anchors.Add(t);
                Transform nodeAnchor = anchors.Count > 1 ? anchors[1] : (anchors.Count > 0 ? anchors[0] : null);
                if (nodeAnchor != null)
                    Shoot(cam, rt, Path.Combine(Root, "Docs/探险图沙盘化-节点近景.png"),
                          nodeAnchor.position + Vector3.up * 0.3f, 42f, 13f);

                var station = GameObject.Find("StartStation");
                if (station != null)
                    Shoot(cam, rt, Path.Combine(Root, "Docs/探险图沙盘化-起点车站.png"),
                          station.transform.position + Vector3.up * 0.3f, 38f, 12f);

                int nodes = gen.NodeIds != null ? gen.NodeIds.Count() : 0;
                Debug.Log($"[探险世界] 预览已保存：{OutputPath}（节点 {nodes}，沙盘美术={so.FindProperty("_worldArt").boolValue}）");
            }
            finally
            {
                if (camGo != null) Object.DestroyImmediate(camGo);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
            }
        }

        [MenuItem("Snowrail/探险/预览地貌覆盖（四种上下文）")]
        public static void RunBiomes()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity", OpenSceneMode.Single);

            var gen = Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if (gen == null) throw new System.InvalidOperationException("探险场景缺少 ExpeditionPCGGenerator");
            var worldArt = AssetDatabase.LoadAssetAtPath<ExpeditionWorldArt>(ExpeditionWorldArtBuilder.Path);
            if (worldArt == null) { ExpeditionWorldArtBuilder.Build(); worldArt = AssetDatabase.LoadAssetAtPath<ExpeditionWorldArt>(ExpeditionWorldArtBuilder.Path); }

            var so = new SerializedObject(gen);
            var cam = Camera.main != null ? Camera.main : Object.FindObjectOfType<Camera>();
            if (cam == null) throw new System.InvalidOperationException("场景缺少相机");
            cam.orthographic = false;
            cam.fieldOfView = 22f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.16f);

            var rt = new RenderTexture(1600, 1000, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            try
            {
                var guids = AssetDatabase.FindAssets("t:TextAsset", new[] { "Assets/Art/ExpeditionTerrainContexts" });
                var names = new System.Collections.Generic.List<string>();
                foreach (var g in guids) names.Add(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)));
                names.Sort(System.StringComparer.Ordinal);
                foreach (string name in names)
                {
                    var ctx = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Art/ExpeditionTerrainContexts/" + name + ".json");
                    if (ctx == null) continue;
                    ExpeditionContextSlot.Clear();
                    so.FindProperty("_previewContext").objectReferenceValue = ctx;
                    so.FindProperty("_worldArt").boolValue = true;
                    so.FindProperty("_worldArtAsset").objectReferenceValue = worldArt;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    gen.EditorAutoBindArt();
                    gen.GenerateAll();
                    var fog = Object.FindObjectOfType<ExpeditionFogOfWar>();
                    if (fog != null) fog.SetDebugRevealAll(true);
                    Shoot(cam, rt, Path.Combine(Root, "Docs/探险图沙盘化-" + name + ".png"),
                          new Vector3(0f, 0f, -1.6f), 48f, 42f);
                    Debug.Log($"[探险世界] 地貌预览：{name}");
                }
            }
            finally
            {
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        static void Shoot(Camera cam, RenderTexture rt, string path, Vector3 target, float pitchDeg, float dist)
        {
            float pitch = pitchDeg * Mathf.Deg2Rad;
            cam.transform.SetPositionAndRotation(
                target + new Vector3(0f, Mathf.Sin(pitch) * dist, -Mathf.Cos(pitch) * dist),
                Quaternion.Euler(pitchDeg, 0f, 0f));
            cam.Render();
            Save(rt, path);
        }

        static void Save(RenderTexture rt, string path)
        {
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
