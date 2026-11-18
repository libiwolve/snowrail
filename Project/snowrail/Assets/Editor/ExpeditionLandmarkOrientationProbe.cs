using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Exploration;

namespace Snowrail.EditorTools
{
    /// <summary>
    /// 朝向/表现探针：打开探险场景、生成一次、打印 3D 地标的 up 与包围盒，并渲染一张 PNG。
    /// 只用于手动/批处理检查；**不保存场景**。菜单：Snowrail/探险/探针：地标朝向与渲染。
    /// </summary>
    public static class ExpeditionLandmarkOrientationProbe
    {
        [MenuItem("Snowrail/探险/探针：地标朝向与渲染")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity");
            var gen = UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if (gen == null) { Debug.LogError("[朝向探针] 没有 ExpeditionPCGGenerator。"); return; }
            gen.EditorAutoBindArt();
            gen.GenerateAll();

            int count = 0;
            foreach (var t in gen.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Poi3D_")) continue;
                if (count++ >= 3) break;
                var bounds = new Bounds(t.position, Vector3.zero);
                bool has = false;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (!has) { bounds = r.bounds; has = true; } else bounds.Encapsulate(r.bounds);
                }
                Debug.Log($"[朝向探针] {t.name}: up={t.up} fwd={t.forward} " +
                          $"世界包围盒 y=[{bounds.min.y:F3},{bounds.max.y:F3}] 尺寸={bounds.size}");
            }
            Debug.Log("[朝向探针] 3D 地标总数=" + count);

            var fog = UnityEngine.Object.FindObjectOfType<ExpeditionFogOfWar>();
            if (fog != null && fog.CloudVisual != null)
            {
                var visual = fog.CloudVisual;
                Debug.Log($"[朝向探针] 云层高度：BaseY={visual.BaseY:F3} CeilingY={visual.CeilingY:F3} " +
                          $"最高模型={visual.CeilingRenderer} 云块={visual.CloudCount} 分块={visual.ChunkCount}");
            }

            RenderTo("Docs/探险地标朝向检查.png");
        }

        private static void RenderTo(string relativePath)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("ProbeCam");
                cam = go.AddComponent<Camera>();
                go.transform.position = new Vector3(0f, 22f, -28f);
                go.transform.LookAt(new Vector3(0f, 0f, -1.6f));
                cam.fieldOfView = 30f;
            }
            int w = 1280, h = 800;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prev;
            // Assets → Project/snowrail → Project → 仓库根
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../", relativePath));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Debug.Log("[朝向探针] 渲染已保存：" + full);
        }
    }
}
