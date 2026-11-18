using System;
using System.Collections.Generic;
using System.IO;
using Snowrail.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>只读生成探针：测量探险地图实际渲染高度，不保存共享场景。</summary>
    public static class ExpeditionCloudHeightProbe
    {
        [Serializable]
        private sealed class Entry
        {
            public string name;
            public float maxY;
            public Vector3 size;
        }

        [MenuItem("Snowrail/探险/测量云底所需高度")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity", OpenSceneMode.Single);
            var generator = UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if (generator == null) throw new InvalidOperationException("场景缺少 ExpeditionPCGGenerator");
            generator.EditorAutoBindArt();
            generator.GenerateAll();

            var entries = new List<Entry>();
            var renderers = generator.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null || renderer.transform.IsChildOf(generator.transform) == false) continue;
                if (renderer.name.StartsWith("FogOfWar_", StringComparison.Ordinal)) continue;
                entries.Add(new Entry
                {
                    name = Path(renderer.transform, generator.transform),
                    maxY = renderer.bounds.max.y,
                    size = renderer.bounds.size
                });
            }
            entries.Sort((a, b) => b.maxY.CompareTo(a.maxY));
            float ceiling = entries.Count > 0 ? entries[0].maxY : 0f;
            var camera = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            Debug.Log("[云层高度探针] 地图最高 Renderer Y=" + ceiling.ToString("F4")
                + "；对象=" + (entries.Count > 0 ? entries[0].name : "无")
                + "；相机=" + (camera != null ? camera.transform.position.ToString("F3") + " / " + camera.transform.eulerAngles.ToString("F1") : "无"));
            for (int i = 0; i < Math.Min(12, entries.Count); i++)
                Debug.Log("[云层高度探针] " + entries[i].maxY.ToString("F4") + " " + entries[i].name);

            string output = Environment.GetEnvironmentVariable("SNOWRAIL_CLOUD_OUTPUT");
            if (!string.IsNullOrEmpty(output))
            {
                Directory.CreateDirectory(output);
                File.WriteAllText(System.IO.Path.Combine(output, "height-probe.json"), JsonUtility.ToJson(new Wrapper
                {
                    ceiling = ceiling,
                    cameraPosition = camera != null ? camera.transform.position : Vector3.zero,
                    cameraEuler = camera != null ? camera.transform.eulerAngles : Vector3.zero,
                    renderers = entries.ToArray()
                }, true));
            }
        }

        [Serializable]
        private sealed class Wrapper
        {
            public float ceiling;
            public Vector3 cameraPosition;
            public Vector3 cameraEuler;
            public Entry[] renderers;
        }

        private static string Path(Transform target, Transform root)
        {
            string path = target.name;
            while (target.parent != null && target.parent != root)
            {
                target = target.parent;
                path = target.name + "/" + path;
            }
            return path;
        }
    }
}
