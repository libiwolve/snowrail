// =============================================================================
//  EventUiArtInstaller.cs —— 安装小牌桌 6 张贴图（导入设置 + 接进预制体）
//  归属：UI/Editor。
//
//  用法：Tools/Snowrail/UI/安装 EventUI 牌桌贴图（6 张）
//
//  做两件事，都可重复跑（幂等）：
//    ① 修正 6 张图的导入设置：Sprite/Single/FullRect/PPU100/mip 关/Bilinear/
//       Uncompressed/alphaIsTransparency 开/按表给 maxSize 与 border；
//       ★ 只有 UI_Table_Bg_Tile 用 Repeat，其余 5 张改 Clamp（交付的 .meta 里全是 Repeat）。
//    ② 接进 EventUI.prefab：Panel 底板(Sliced)、TitleBar(Sliced)、Btn_Close、
//       Btn_Confirm(Sliced)、Table 背景(Tiled，缺失就新建 Image)、Grip_Resize 把手。
//       只改 Image.sprite / type / color 与新增的 Image 组件，不动 RectTransform 尺寸、不动脚本字段。
//
//  ★ 只碰 Assets/Textures/UI/EventUI/ 与 EventUI.prefab，不手写 YAML。
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    public static class EventUiArtInstaller
    {
        private const string PrefabPath = "Assets/Prefabs/UI/EventUI.prefab";
        private const string ArtRoot = "Assets/Textures/UI/EventUI/";

        private sealed class ArtSpec
        {
            public string File;
            public int MaxSize;
            public int Border;
            public bool Repeat;

            public ArtSpec(string file, int maxSize, int border, bool repeat)
            {
                File = file; MaxSize = maxSize; Border = border; Repeat = repeat;
            }
        }

        // 与《UI贴图与分辨率-交接-2026-11-17》§2.2 一致
        private static readonly ArtSpec[] Specs =
        {
            new ArtSpec("UI_Window_Base",      4096, 64, false),
            new ArtSpec("UI_Window_TitleBar",  4096, 48, false),
            new ArtSpec("UI_Btn_Close",         128,  0, false),
            new ArtSpec("UI_Btn_Confirm",       512, 32, false),
            new ArtSpec("UI_Table_Bg_Tile",    1024,  0, true),
            new ArtSpec("UI_Grip_Resize",        64,  0, false),
        };

        [MenuItem("Tools/Snowrail/UI/安装 EventUI 牌桌贴图（6 张）")]
        public static void Run()
        {
            int imported = FixImporters();

            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == PrefabPath)
            {
                Debug.LogError("[EventUI 贴图] 请先关掉 EventUI 的 Prefab Mode 再跑（避免覆盖未保存改动）。导入设置已修好，Prefab 未动。");
                return;
            }

            int wired = WirePrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[EventUI 贴图] 完成：导入设置 {imported}/6，接线 {wired} 处。" +
                      "窗口底板/标题栏/按钮/牌桌背景/拉伸把手已换成贴图。");
        }

        // ------------------------------------------------------------------
        //  ① 导入设置
        // ------------------------------------------------------------------
        private static int FixImporters()
        {
            int done = 0;
            foreach (var spec in Specs)
            {
                string path = ArtRoot + spec.File + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogWarning("[EventUI 贴图] 找不到：" + path);
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                // ★ 2× 交付图必须 PPU 200：UI 的九宫格边/角按「图 px ÷ PPU × 参考 PPU」画，
                //   设成 100 等于把 2× 图当 1× 用，圆角/描线/平铺块会全部放大一倍。
                //   200 之后：图 3000px → 1500 单位、border 64px → 32 单位、平铺 1024px → 512 单位。
                importer.spritePixelsPerUnit = 200f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = spec.Repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = spec.MaxSize;
                importer.spriteBorder = new Vector4(spec.Border, spec.Border, spec.Border, spec.Border);

                // FullRect：九宫格必须，否则 Sliced 拉伸会跟着紧贴的空洞走
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);

                importer.SaveAndReimport();
                done++;
            }
            return done;
        }

        // ------------------------------------------------------------------
        //  ② 接进预制体
        // ------------------------------------------------------------------
        private static int WirePrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
            {
                Debug.LogError("[EventUI 贴图] 读不到预制体：" + PrefabPath);
                return 0;
            }

            int n = 0;
            try
            {
                // ★ 结构是 EventUI/[EventTableWindow]/Panel/...，不是根节点直接挂 Panel
                Transform windowRoot = FindWindowRoot(root.transform);
                if (windowRoot == null)
                {
                    Debug.LogError("[EventUI 贴图] 找不到 [EventTableWindow] 窗口根。");
                    return 0;
                }

                Transform panel = windowRoot.Find("Panel");
                if (panel == null) panel = FindDeep(windowRoot, "Panel");
                if (panel == null) { Debug.LogError("[EventUI 贴图] 在窗口根下找不到 Panel。"); return 0; }

                // 窗口底板：九宫格
                n += SetImage(panel, "UI_Window_Base", Image.Type.Sliced);

                // 标题栏：九宫格（只横向拉伸）
                var titleBar = panel.Find("TitleBar");
                if (titleBar != null) n += SetImage(titleBar, "UI_Window_TitleBar", Image.Type.Sliced);

                // 关闭 / 确认按钮
                var close = panel.Find("TitleBar/Btn_Close");
                if (close != null) n += SetImage(close, "UI_Btn_Close", Image.Type.Simple);

                var confirm = panel.Find("Footer/Btn_Confirm");
                if (confirm != null) n += SetImage(confirm, "UI_Btn_Confirm", Image.Type.Sliced);

                // 牌桌背景：Table 上补一层 Tiled Image，垫在最底下（跟着平移缩放一起动）
                var table = panel.Find("Viewport/Table");
                if (table != null)
                {
                    var image = table.GetComponent<Image>();
                    if (image == null)
                    {
                        image = table.gameObject.AddComponent<Image>();
                        var cr = table.GetComponent<CanvasRenderer>();
                        if (cr == null) table.gameObject.AddComponent<CanvasRenderer>();
                    }

                    image.sprite = Load("UI_Table_Bg_Tile");
                    image.type = Image.Type.Tiled;
                    image.color = Color.white;
                    image.raycastTarget = false;      // 命中仍由 Viewport 那层负责
                    table.SetAsFirstSibling();
                    n++;
                }

                // 拉伸把手：顺手写进预制体（运行时 EnsureResizeGrip 会复用这个节点）
                n += EnsureGrip(panel);
            }
            finally
            {
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                PrefabUtility.UnloadPrefabContents(root);
            }

            return n;
        }

        private static int EnsureGrip(Transform panel)
        {
            const string gripName = "Grip_Resize";
            var existing = panel.Find(gripName) as RectTransform;
            bool created = existing == null;
            RectTransform grip = existing;

            if (created)
            {
                var go = new GameObject(gripName, typeof(RectTransform), typeof(Image));
                grip = (RectTransform)go.transform;
                grip.SetParent(panel, false);
            }

            grip.anchorMin = grip.anchorMax = new Vector2(1f, 0f);
            grip.pivot = new Vector2(1f, 0f);
            grip.anchoredPosition = new Vector2(-2f, 2f);
            grip.sizeDelta = new Vector2(32f, 32f);
            grip.SetAsLastSibling();

            var image = grip.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = Load("UI_Grip_Resize");
                image.type = Image.Type.Simple;
                image.color = Color.white;
                image.raycastTarget = true;
            }

            if (grip.GetComponent<WindowResizeHandle>() == null)
                grip.gameObject.AddComponent<WindowResizeHandle>();

            return 1;
        }

        /// <summary>给节点上的 Image 换图；没 Image 就补一个。顺带把 ColorTint 的常态色调成白，免得把美术色乘暗。</summary>
        private static int SetImage(Transform node, string spriteName, Image.Type type)
        {
            var image = node.GetComponent<Image>();
            if (image == null) image = node.gameObject.AddComponent<Image>();

            image.sprite = Load(spriteName);
            image.type = type;
            image.color = Color.white;
            if (type == Image.Type.Simple) image.preserveAspect = false;

            var button = node.GetComponent<Button>();
            if (button != null && button.transition == Selectable.Transition.ColorTint)
            {
                var colors = button.colors;
                colors.normalColor = Color.white;
                button.colors = colors;
            }
            return 1;
        }

        private static Sprite Load(string name)
        {
            string path = ArtRoot + name + ".png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogWarning("[EventUI 贴图] 载入失败（导入不是 Sprite？）：" + path);
            return sprite;
        }

        /// <summary>窗口根：优先按组件找，其次按名字 [EventTableWindow]，最后退回预制体根。</summary>
        private static Transform FindWindowRoot(Transform root)
        {
            var view = root.GetComponentInChildren<EventTableWindowView>(true);
            if (view != null) return view.transform;

            var byName = root.Find("[EventTableWindow]");
            if (byName != null) return byName;

            var deep = FindDeep(root, "[EventTableWindow]");
            return deep != null ? deep : root;
        }

        /// <summary>按名字递归找子节点（含未激活）。</summary>
        private static Transform FindDeep(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child.name == name) return child;
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
