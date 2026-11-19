// =============================================================================
//  InteriorUiResolutionProbe.cs
//  【临时工具 · 2026-11-17 贴图分辨率专项 · 用完可整文件删除】
//
//  只读探针：不写任何 .prefab / .png / .meta，不改布局。
//    · 把 Assets/Prefabs/UI/InteriorUI.prefab 克隆到一个临时预览场景
//    · 挂临时 Camera，渲染到 RenderTexture，输出 1080p / 1440p / 4K 三张 PNG
//    · 同时导出「全部 Interior PNG 逐字段导入设置」和「节点 → 素材 → 显示尺寸」量测表
//
//  用法（二选一）：
//    菜单：Tools/Snowrail/UI/导出 InteriorUI 分辨率截图与量测表
//    命令行：-executeMethod Snowrail.UI.EditorTools.InteriorUiResolutionProbe.Run -quit -batchmode
//
//  前置：先退出 Prefab Mode（在 Prefab 编辑模式里跑会被拒绝），否则临时场景的
//        脏标记会落到正在编辑的 prefab 上。
//  产出：<仓库根>/tmp/ui-interior-res/
// =============================================================================
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    public static class InteriorUiResolutionProbe
    {
        private const string PrefabPath = "Assets/Prefabs/UI/InteriorUI.prefab";
        private const string ArtRoot = "Assets/Textures/UI/Interior";

        private static readonly string[] Resolutions =
        {
            "1920x1080",
            "2560x1440",
            "3840x2160"
        };

        [MenuItem("Tools/Snowrail/UI/导出 InteriorUI 分辨率截图与量测表")]
        public static void Run()
        {
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                Debug.LogError("[Probe] 请先退出 Prefab Mode，再运行本工具。");
                return;
            }

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "tmp", "ui-interior-res"));
            Directory.CreateDirectory(outDir);

            ExportImportSettings(outDir);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[Probe] 读不到预制体：" + PrefabPath);
                return;
            }

            // 用「临时 additive 场景 + 临时切 active」装实例：原场景从头到尾不被改，
            // 不会因为 Instantiate 而在用户正在编辑的场景上留下未保存标记。
            var previousScene = EditorSceneManager.GetActiveScene();
            var tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(tempScene);

            GameObject clone = null;
            GameObject cameraGo = null;

            try
            {
                clone = (GameObject)Object.Instantiate(prefab);

                cameraGo = new GameObject("ProbeCamera");

                var cam = cameraGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.07f, 0.08f, 0.09f, 1f);
                cam.cullingMask = 0;            // 只画 UI，场景里没有别的东西
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 1000f;
                cam.allowHDR = false;
                cam.allowMSAA = false;

                var canvas = clone.GetComponent<Canvas>();
                if (canvas == null)
                {
                    Debug.LogError("[Probe] 预制体根节点没有 Canvas。");
                    return;
                }
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;

                var scaler = clone.GetComponent<CanvasScaler>();
                var sbCanvas = new StringBuilder();
                sbCanvas.AppendLine("# Canvas / CanvasScaler 实测（来自预制体实例）");
                sbCanvas.AppendLine();
                sbCanvas.AppendLine("| 字段 | 值 |");
                sbCanvas.AppendLine("|---|---|");
                sbCanvas.AppendLine($"| Canvas.renderMode（原始） | {(int)RenderMode.ScreenSpaceOverlay} = ScreenSpaceOverlay（本工具只临时改成 ScreenSpaceCamera 才可渲到 RT） |");
                if (scaler != null)
                {
                    sbCanvas.AppendLine($"| UI Scale Mode | {scaler.uiScaleMode} |");
                    sbCanvas.AppendLine($"| Reference Resolution | {scaler.referenceResolution.x:0} x {scaler.referenceResolution.y:0} |");
                    sbCanvas.AppendLine($"| Screen Match Mode | {scaler.screenMatchMode} |");
                    sbCanvas.AppendLine($"| Match Width Or Height | {scaler.matchWidthOrHeight} |");
                    sbCanvas.AppendLine($"| Reference Pixels Per Unit | {scaler.referencePixelsPerUnit} |");
                }
                else
                {
                    sbCanvas.AppendLine("| CanvasScaler | **缺失** |");
                }
                sbCanvas.AppendLine();

                ExportUsageTable(outDir, clone.transform);

                sbCanvas.AppendLine("## 三档分辨率下的 scaleFactor 与「素材 px 实际被拉成多少屏幕 px」");
                sbCanvas.AppendLine();
                sbCanvas.AppendLine("| 分辨率 | Canvas.scaleFactor | 140px 素材 → 屏幕 px | 132 | 112 | 84 | 48 | 40 |");
                sbCanvas.AppendLine("|---|---|---|---|---|---|---|---|");

                foreach (var res in Resolutions)
                {
                    string[] wh = res.Split('x');
                    int w = int.Parse(wh[0]);
                    int h = int.Parse(wh[1]);

                    var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                    rt.antiAliasing = 1;
                    rt.Create();
                    cam.targetTexture = rt;

                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    Canvas.ForceUpdateCanvases();

                    float sf = canvas.scaleFactor;

                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;

                    string png = Path.Combine(outDir, $"interior-{res}.png");
                    File.WriteAllBytes(png, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);

                    sbCanvas.AppendLine($"| {res} | {sf:0.###} | {140f * sf:0.#} | {132f * sf:0.#} | {112f * sf:0.#} | {84f * sf:0.#} | {48f * sf:0.#} | {40f * sf:0.#} |");

                    cam.targetTexture = null;
                    rt.Release();
                    Object.DestroyImmediate(rt);

                    Debug.Log($"[Probe] 已渲染 {png}（scaleFactor {sf:0.###}）");
                }

                File.WriteAllText(Path.Combine(outDir, "canvas-and-scale.md"), sbCanvas.ToString(), new UTF8Encoding(false));
            }
            finally
            {
                if (clone != null) Object.DestroyImmediate(clone);
                if (cameraGo != null) Object.DestroyImmediate(cameraGo);

                if (previousScene.IsValid()) EditorSceneManager.SetActiveScene(previousScene);
                if (tempScene.IsValid()) EditorSceneManager.CloseScene(tempScene, true);
            }

            Debug.Log("[Probe] 全部产出在 " + outDir);
        }

        // ------------------------------------------------------------------
        //  导入设置表（逐字段，读 TextureImporter）
        // ------------------------------------------------------------------
        private static void ExportImportSettings(string outDir)
        {
            var md = new StringBuilder();
            var csv = new StringBuilder();
            md.AppendLine("# Interior UI 全部 PNG 导入设置（逐字段实测）");
            md.AppendLine();
            md.AppendLine("由 `InteriorUiResolutionProbe` 从 TextureImporter 读出；`Sprite` 列写 `null` 表示 `LoadAssetAtPath<Sprite>` 拿不到（不能当 Sprite 用）。");
            md.AppendLine();
            md.AppendLine("| 文件 | 纹理 px | Sprite rect | textureType | spriteMode | meshType | PPU | alphaIsTransparency | mip | filter | wrap | 压缩 | maxSize | readable | sRGB | border | Sprite |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");

            csv.AppendLine("file,textureW,textureH,spriteRectW,spriteRectH,textureType,spriteMode,meshType,ppu,alphaIsTransparency,mipmap,filter,wrap,compression,maxSize,readable,sRGB,border,spriteResolved");

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot });
            var paths = new List<string>();
            foreach (var g in guids)
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(g));
            }
            paths.Sort(System.StringComparer.Ordinal);

            foreach (string path in paths)
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);

                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);

                int tw = tex != null ? tex.width : 0;
                int th = tex != null ? tex.height : 0;
                string rect = sprite != null ? $"{sprite.rect.width:0} x {sprite.rect.height:0}" : "-";
                string spriteCell = sprite != null ? "ok" : "**null**";
                string border = $"{importer.spriteBorder.x:0},{importer.spriteBorder.y:0},{importer.spriteBorder.z:0},{importer.spriteBorder.w:0}";

                md.AppendLine($"| {Path.GetFileName(path)} | {tw} x {th} | {rect} | {importer.textureType} | {importer.spriteImportMode} | {settings.spriteMeshType} | " +
                              $"{importer.spritePixelsPerUnit:0} | {importer.alphaIsTransparency} | {importer.mipmapEnabled} | {importer.filterMode} | {importer.wrapMode} | " +
                              $"{importer.textureCompression} | {importer.maxTextureSize} | {importer.isReadable} | {importer.sRGBTexture} | {border} | {spriteCell} |");

                csv.AppendLine($"{Path.GetFileName(path)},{tw},{th},{(sprite != null ? sprite.rect.width.ToString("0") : "")},{(sprite != null ? sprite.rect.height.ToString("0") : "")}," +
                               $"{importer.textureType},{importer.spriteImportMode},{settings.spriteMeshType},{importer.spritePixelsPerUnit:0},{importer.alphaIsTransparency}," +
                               $"{importer.mipmapEnabled},{importer.filterMode},{importer.wrapMode},{importer.textureCompression},{importer.maxTextureSize}," +
                               $"{importer.isReadable},{importer.sRGBTexture},\"{border}\",{sprite != null}");
            }

            File.WriteAllText(Path.Combine(outDir, "import-settings.md"), md.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, "import-settings.csv"), csv.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------
        //  节点 → 素材 → 显示尺寸
        // ------------------------------------------------------------------
        private static void ExportUsageTable(string outDir, Transform root)
        {
            var md = new StringBuilder();
            var csv = new StringBuilder();
            md.AppendLine("# InteriorUI 节点 → 素材 → 显示尺寸（从预制体实例实测）");
            md.AppendLine();
            md.AppendLine("`显示 px` 是 UI 单位下 RectTransform 的实际宽高（1080p/scaleFactor=1 时等于屏幕像素）；`倍率` = 显示 px ÷ 素材 px。");
            md.AppendLine("`>=2x` 表示素材被强行放大 2 倍以上。`铺满` 列 = anchorMin(0,0)+anchorMax(1,1) 的拉伸节点。");
            md.AppendLine();
            md.AppendLine("| 节点 | 素材 | 素材 px | 显示 px | 倍率 | 铺满 | Image.type | Filled | preserveAspect |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|");

            csv.AppendLine("node,sprite,texW,texH,dispW,dispH,ratio,stretched,type,fill,preserveAspect");

            var images = root.GetComponentsInChildren<Image>(true);
            var rows = new List<(string node, string sprite, int tw, int th, float dw, float dh, bool stretched, string type, string fill, bool aspect)>();

            foreach (var img in images)
            {
                var rt = img.rectTransform;
                var sprite = img.sprite;
                string spriteName = sprite != null ? sprite.name : "(无 sprite)";
                int tw = sprite != null ? (int)sprite.rect.width : 0;
                int th = sprite != null ? (int)sprite.rect.height : 0;
                bool stretched = Vector2.Distance(rt.anchorMin, Vector2.zero) < 0.001f &&
                                 Vector2.Distance(rt.anchorMax, Vector2.one) < 0.001f;
                string fill = $"{img.type}" + (img.type == Image.Type.Filled ? $"({img.fillMethod}/{img.fillOrigin})" : "");
                rows.Add((NodePath(rt, root), spriteName, tw, th, rt.rect.width, rt.rect.height, stretched, img.type.ToString(), fill, img.preserveAspect));
            }

            rows.Sort((a, b) => string.CompareOrdinal(a.node, b.node));

            foreach (var r in rows)
            {
                string ratio = "-";
                if (r.tw > 0 && r.dw > 0)
                {
                    float ratioX = r.dw / r.tw;
                    float ratioY = r.dh / r.th;
                    ratio = Mathf.Approximately(ratioX, ratioY) ? $"{ratioX:0.##}x" : $"{ratioX:0.##}x/{ratioY:0.##}x";
                }

                string flag = "";
                if (r.tw > 0 && r.dw / r.tw >= 2f) flag = " **≥2x**";

                md.AppendLine($"| {r.node} | {r.sprite} | {(r.tw > 0 ? r.tw + "x" + r.th : "-")} | {r.dw:0.#} x {r.dh:0.#} | {ratio}{flag} | {(r.stretched ? "是" : "")} | {r.type} | {r.fill} | {r.aspect} |");
                csv.AppendLine($"{r.node},{r.sprite},{r.tw},{r.th},{r.dw:0.#},{r.dh:0.#},\"{ratio}\",{r.stretched},{r.type},\"{r.fill}\",{r.aspect}");
            }

            File.WriteAllText(Path.Combine(outDir, "usage-and-scale.md"), md.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, "usage-and-scale.csv"), csv.ToString(), new UTF8Encoding(false));
        }

        private static string NodePath(Transform t, Transform root)
        {
            var parts = new List<string>();
            var cur = t;
            while (cur != null)
            {
                parts.Insert(0, cur.name);
                if (cur == root) break;
                cur = cur.parent;
            }
            return string.Join("/", parts);
        }
    }
}
