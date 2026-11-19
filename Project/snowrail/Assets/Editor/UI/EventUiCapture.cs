// =============================================================================
//  EventUiCapture.cs —— 把 EventUI.prefab 真渲染成 1080p / 1440p / 4K 三张 PNG
//  归属：UI/Editor。【临时工具，用完可删】
//
//  用法：菜单 Tools/Snowrail/UI/导出 EventUI 牌桌截图
//        或 -executeMethod Snowrail.UI.EditorTools.EventUiCapture.Run -quit -batchmode
//  产出：<仓库根>/tmp/ui-interior-res/eventui-{1920x1080,2560x1440,3840x2160}.png
//
//  只读：不写 prefab / png / meta；临时对象用完即删。
// =============================================================================
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    public static class EventUiCapture
    {
        private const string PrefabPath = "Assets/Prefabs/UI/EventUI.prefab";
        private static readonly string[] Resolutions = { "1920x1080", "2560x1440", "3840x2160" };

        [MenuItem("Tools/Snowrail/UI/导出 EventUI 牌桌截图")]
        public static void Run()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "tmp", "ui-interior-res"));
            Directory.CreateDirectory(outDir);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Debug.LogError("[Capture] 读不到 " + PrefabPath); return; }

            var previous = EditorSceneManager.GetActiveScene();

            // 批量模式启动时是「未命名的空场景」，此时不能再 NewScene(Additive)：
            // Unity 会抛 "Cannot create a new scene additively with an untitled scene unsaved"。
            bool useTempScene = !string.IsNullOrEmpty(previous.path);
            UnityEngine.SceneManagement.Scene temp = default;
            if (useTempScene)
            {
                temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SetActiveScene(temp);
            }

            GameObject clone = null, camGo = null;
            try
            {
                clone = (GameObject)Object.Instantiate(prefab);

                // 预制体里窗口默认是关着的（[EventTableWindow] active=0，运行时 Open() 才打开），
                // 截图前必须显式打开，否则只能拍到背景。
                var windowView = clone.GetComponentInChildren<EventTableWindowView>(true);
                if (windowView != null) windowView.gameObject.SetActive(true);
                else
                {
                    var byName = clone.transform.Find("[EventTableWindow]");
                    if (byName != null) byName.gameObject.SetActive(true);
                }

                camGo = new GameObject("CaptureCamera");
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.72f, 0.76f, 0.80f, 1f);   // 近似雪地背景，便于看深色窗口
                cam.cullingMask = 0;
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                cam.allowHDR = false;
                cam.allowMSAA = false;

                var canvas = clone.GetComponent<Canvas>();
                if (canvas == null) { Debug.LogError("[Capture] 根节点没有 Canvas"); return; }
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;

                foreach (string res in Resolutions)
                {
                    string[] wh = res.Split('x');
                    int w = int.Parse(wh[0]), h = int.Parse(wh[1]);

                    var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                    rt.antiAliasing = 1;
                    rt.Create();
                    cam.targetTexture = rt;

                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    Canvas.ForceUpdateCanvases();

                    if (res == "1920x1080")
                    {
                        var win = clone.GetComponentInChildren<EventTableWindowView>(true);
                        int graphics = 0;
                        foreach (var g in clone.GetComponentsInChildren<Graphic>(true))
                            if (g != null && g.enabled && g.color.a > 0.01f) graphics++;
                        Debug.Log($"[Capture][诊断] canvas rect={((RectTransform)canvas.transform).rect.size} " +
                                  $"window={(win != null ? win.name : "null")} active={(win != null && win.gameObject.activeInHierarchy)} " +
                                  $"winRect={(win != null ? ((RectTransform)win.transform).rect.size.ToString() : "-")} " +
                                  $"winPos={(win != null ? ((RectTransform)win.transform).anchoredPosition.ToString() : "-")} " +
                                  $"可见Graphic={graphics} rendering={canvas.renderMode}");
                    }

                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;

                    string png = Path.Combine(outDir, $"eventui-{res}.png");
                    File.WriteAllBytes(png, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);

                    cam.targetTexture = null;
                    rt.Release();
                    Object.DestroyImmediate(rt);

                    Debug.Log($"[Capture] {png}（scaleFactor {canvas.scaleFactor:0.###}）");
                }
            }
            finally
            {
                if (clone != null) Object.DestroyImmediate(clone);
                if (camGo != null) Object.DestroyImmediate(camGo);
                if (useTempScene && temp.IsValid())
                {
                    if (previous.IsValid()) EditorSceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(temp, true);
                }
            }
        }
    }
}
