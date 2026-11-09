// =============================================================================
//  ExpeditionPCGDebugRender.cs —— 自动跑一次 PCG 并把 Game 视角 + 俯视图渲染到 PNG
//  仅调试用：Unity -projectPath ... -executeMethod ...Render -quit
// =============================================================================
using System.IO;
using System.Text;
using Snowrail.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class ExpeditionPCGDebugRender
    {
        private const string ScenePath = "Assets/Scenes/ExpeditionDiorama.unity";
        private const string OutDir = "/Users/zhouhongrui/Desktop/comp4122/雪国列车/工具/美术迭代/pcg_debug";

        /// <summary>批处理：先按当前美术目录重建场景（横版 25.46×16.26），再出图。</summary>
        public static void BuildThenRender()
        {
            ExpeditionDioramaBuilder.BuildScene();
            Render();
        }

        public static void Render()
        {
            var sb = new StringBuilder();
            try
            {
                Directory.CreateDirectory(OutDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                var gen = Object.FindObjectOfType<ExpeditionPCGGenerator>();
                if (gen == null) { Debug.LogError("[DBG] 找不到 PCG 生成器"); Finish(sb); return; }

                // 环境变量 PCG_SEED：临时指定种子出图（只改内存，不保存场景），用来多看几张构图
                string seedEnv = System.Environment.GetEnvironmentVariable("PCG_SEED");
                int seedOverride = 0;
                if (!string.IsNullOrEmpty(seedEnv) && int.TryParse(seedEnv, out seedOverride))
                {
                    var so = new SerializedObject(gen);
                    var useCtx = so.FindProperty("_useContextSeed");
                    var seedProp = so.FindProperty("_seed");
                    if (useCtx != null) useCtx.boolValue = false;
                    if (seedProp != null) seedProp.intValue = seedOverride;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    sb.AppendLine("seedOverride=" + seedOverride);
                }
                string suffix = seedOverride != 0 ? "_" + seedOverride : "";

                gen.EditorAutoBindArt();
                gen.GenerateAll();

                var report = gen.Report;
                sb.AppendLine("report=" + (report != null ? report.Summary() : "null"));

                // 找到地形层，打印关键渲染状态
                var layer = GameObject.Find("TerrainLayer_PCG");
                if (layer != null)
                {
                    var mr = layer.GetComponent<MeshRenderer>();
                    var mf = layer.GetComponent<MeshFilter>();
                    sb.AppendLine("terrainLayer: active=" + layer.activeInHierarchy
                        + " enabled=" + (mr != null && mr.enabled)
                        + " pos=" + layer.transform.position
                        + " scale=" + layer.transform.lossyScale
                        + " bounds=" + (mr != null ? mr.bounds.ToString() : "-")
                        + " meshBounds=" + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.ToString() : "-")
                        + " shader=" + (mr != null && mr.sharedMaterial != null ? mr.sharedMaterial.shader.name : "-")
                        + " queue=" + (mr != null && mr.sharedMaterial != null ? mr.sharedMaterial.renderQueue : -1)
                        + " tex=" + (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.GetTexture("_BaseMap") != null
                            ? mr.sharedMaterial.GetTexture("_BaseMap").name : "null"));
                }
                else sb.AppendLine("terrainLayer: NOT FOUND");

                // 纸面材质状态
                var plate = GameObject.Find("MapPlate_Parchment");
                if (plate != null)
                {
                    var pr = plate.GetComponent<Renderer>();
                    var mat = pr != null ? pr.sharedMaterial : null;
                    sb.AppendLine("paper: shader=" + (mat != null ? mat.shader.name : "-")
                        + " baseMap=" + (mat != null && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null
                            ? mat.GetTexture("_BaseMap").name : "null")
                        + " color=" + (mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").ToString() : "-"));
                }

                var cam = Camera.main ?? Object.FindObjectOfType<Camera>();
                if (cam == null) { sb.AppendLine("camera: NONE"); Finish(sb); return; }
                sb.AppendLine("camera=" + cam.name + " pos=" + cam.transform.position
                              + " rot=" + cam.transform.eulerAngles + " ortho=" + cam.orthographic
                              + " size=" + cam.orthographicSize + " clear=" + cam.clearFlags);

                RenderCamera(cam, 1600, 900, Path.Combine(OutDir, "game_view" + suffix + ".png"));

                // 迷雾视角：镜头对准起点（Play 时 _focusCameraOnStart 也是这个构图）
                var fog = Object.FindObjectOfType<ExpeditionFogOfWar>();
                var graph = Object.FindObjectOfType<ExplorationGraph>();
                if (fog != null && graph != null && !string.IsNullOrEmpty(graph.StartNodeId)
                    && graph.TryGetNode(graph.StartNodeId, out var startNode))
                {
                    var fgo = new GameObject("DBG_FogCam");
                    var fcam = fgo.AddComponent<Camera>();
                    fcam.CopyFrom(cam);
                    fcam.orthographic = false;
                    fcam.fieldOfView = 22f;
                    const float d = 31.1f;
                    fcam.transform.position = new Vector3(
                        startNode.Position.x,
                        d * Mathf.Sin(45f * Mathf.Deg2Rad),
                        startNode.Position.z - d * Mathf.Cos(45f * Mathf.Deg2Rad));
                    fcam.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
                    RenderCamera(fcam, 1600, 900, Path.Combine(OutDir, "fog_view" + suffix + ".png"));
                    Object.DestroyImmediate(fgo);
                }

                // 顶视 / 近景：先把迷雾揭开，否则整张图被雾盖住
                if (fog != null) fog.SetDebugRevealAll(true);

                // 额外一张：正上方正交，看整张图
                var go = new GameObject("DBG_TopCam");
                var top = go.AddComponent<Camera>();
                top.CopyFrom(cam);
                top.orthographic = true;
                top.orthographicSize = 8.5f;
                top.transform.position = new Vector3(0f, 30f, -1.6f);
                top.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                top.clearFlags = CameraClearFlags.SolidColor;
                top.backgroundColor = new Color(0.08f, 0.07f, 0.06f);
                RenderCamera(top, 1600, 1000, Path.Combine(OutDir, "top_view" + suffix + ".png"));
                Object.DestroyImmediate(go);

                // 第三张：拉近到最小缩放（3.2），检查烘焙分辨率够不够
                var zoomGo = new GameObject("DBG_ZoomCam");
                var zoom = zoomGo.AddComponent<Camera>();
                zoom.CopyFrom(cam);
                zoom.orthographic = true;
                zoom.orthographicSize = 3.2f;
                var focus = new Vector3(2.0f, 0f, -1.6f);
                zoom.transform.position = new Vector3(focus.x, 15.56f, focus.z - 15.56f);
                zoom.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
                zoom.clearFlags = CameraClearFlags.SolidColor;
                zoom.backgroundColor = new Color(0.08f, 0.07f, 0.06f);
                RenderCamera(zoom, 1600, 900, Path.Combine(OutDir, "zoom_view" + suffix + ".png"));
                Object.DestroyImmediate(zoomGo);

                if (fog != null) fog.SetDebugRevealAll(false);
            }
            catch (System.Exception e)
            {
                sb.AppendLine("EXCEPTION: " + e);
                Debug.LogError("[DBG] " + e);
            }
            Finish(sb);
        }

        private static void RenderCamera(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prev;
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Debug.Log("[DBG] rendered " + path);
        }

        private static void Finish(StringBuilder sb)
        {
            try
            {
                Directory.CreateDirectory(OutDir);
                File.WriteAllText(Path.Combine(OutDir, "debug.txt"), sb.ToString());
                Debug.Log("[DBG]\n" + sb);
            }
            catch { }
            EditorApplication.Exit(0);
        }
    }
}
