// =============================================================================
//  TrainControlBuilder.cs —— 生成 TrainControl 的**静态层级**（一次性）
//  归属：UI/Editor。
//
//  用法：Tools/Snowrail/UI/生成 TrainControl 静态层级（可拖版）
//
//  为什么要有它：工程里 StatusBar / HandCardBar 这些模块都是"节点全在 prefab 里、
//  脚本只绑定"的结构。TrainControl 从运行时生成改成同一套结构，需要把节点烘一次。
//  跑完这个菜单后，`TrainControlView` 只做绑定，节点位置/尺寸都能在 prefab 里直接拖。
//
//  ⚠️ 重复跑会**重建**整个 prefab，手动调过的位置会被覆盖（会提示确认）。
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Snowrail.Core;

namespace Snowrail.UI.EditorTools
{
    public static class TrainControlBuilder
    {
        private const string ModulePath = "Assets/Prefabs/UI/Modules/TrainControl.prefab";
        private const string IconDir = "Assets/Textures/UI/Sandbox/";
        private const string EventDir = "Assets/Textures/UI/EventUI/";
        private const string MaterialDir = "Assets/Materials/UI";
        private const string ThrottleMaterialPath = MaterialDir + "/Mat_SandboxThrottle.mat";

        // 布局（UI 单位，1920×1080 参考）
        // 两个控件都锚在**右侧**（和 StatusBar 锚在左上同理）：距右边缘固定，换分辨率不跑偏
        private const float ThrottleSize = 192f, ThrottleRight = 197f, ThrottleY = 0f;
        private const float DialSize = 256f;
        private const float ArmLength = 106f;
        private const float PanelW = 576f, PanelH = 264f, PanelRight = 488f, PanelY = -16f;
        private const float TitleH = 48f, NameH = 72f, TrackH = 32f, StatusH = 48f, HotkeyH = 24f;
        private const float NotchW = 160f, ArrowSize = 48f;

        [MenuItem("Tools/Snowrail/UI/生成 TrainControl 静态层级（可拖版）")]
        public static void Build()
        {
            if (!EditorUtility.DisplayDialog("重建 TrainControl",
                    "会重建 Modules/TrainControl.prefab 的整个层级，手动调过的位置会被覆盖。继续？", "重建", "取消"))
                return;

            var root = new GameObject("TrainControl", typeof(RectTransform));
            var rt = (RectTransform)root.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;      // 防止被误拖成 0（整块会消失）

            // 根 Canvas 只为了在 Prefab Mode 里看到 1920×1080；运行时嵌套在 UiRoot 下会自动失效
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = false;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            BuildThrottle(rt);
            BuildPanel(rt);

            root.AddComponent<TrainControlView>();

            var dir = System.IO.Path.GetDirectoryName(ModulePath);
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Prefabs/UI", "Modules");

            PrefabUtility.SaveAsPrefabAsset(root, ModulePath);
            Object.DestroyImmediate(root);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TrainControl] 静态层级已生成：打开 Modules/TrainControl.prefab 可以直接拖节点。");
        }

        // ------------------------------------------------------------------ 油门

        private static void BuildThrottle(RectTransform root)
        {
            var throttle = Rect("ThrottleQuadrant", root, new Vector2(ThrottleSize, ThrottleSize),
                new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-ThrottleRight, ThrottleY));

            // 4 张图共用一份可调饱和度/亮度的材质（改材质就实时生效）
            var throttleMat = EnsureThrottleMaterial();


            // 底座：贴图轴心在 (448,256)/512
            var dial = Rect("Dial", throttle, new Vector2(DialSize, DialSize),
                new Vector2(0.5f, 0.5f), new Vector2(448f / 512f, 0.5f), new Vector2(ThrottleSize * 0.5f, 0f));
            SpriteImage(dial, "UI_Sandbox_Quadrant.png", throttleMat);

            var needle = Rect("Needle", throttle, new Vector2(192f, 32f),
                new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(ThrottleSize * 0.5f, 0f));
            SpriteImage(needle, "UI_Sandbox_Needle.png", throttleMat);
            needle.gameObject.AddComponent<TrainLeverKnob>().Angular = true;

            var arm = Rect("Arm", throttle, new Vector2(192f, 32f),
                new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(ThrottleSize * 0.5f, 0f));
            SpriteImage(arm, "UI_Sandbox_LeverArm.png", throttleMat);
            arm.gameObject.AddComponent<TrainLeverKnob>().Angular = true;

            var grip = Rect("Grip", arm, new Vector2(96f, 96f),
                new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-(ArmLength - 12f), 0f));
            SpriteImage(grip, "UI_Sandbox_LeverGrip.png", throttleMat);
            grip.gameObject.AddComponent<TrainLeverKnob>().Angular = true;

            var label = TextNode("Label", throttle, "行驶中", 20,
                new Color(0.91f, 0.85f, 0.73f, 1f), TextAnchor.MiddleCenter);
            var lrt = label.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.sizeDelta = new Vector2(ThrottleSize, 32f);
            lrt.anchoredPosition = new Vector2(0f, -4f);
        }

        // ------------------------------------------------------------------ 选路面板

        private static void BuildPanel(RectTransform root)
        {
            var panel = Rect("SwitchPanel", root, new Vector2(PanelW, PanelH),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-PanelRight, PanelY));

            var canvas = panel.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = UISortingOrder.RouteChoice;
            panel.gameObject.AddComponent<GraphicRaycaster>();

            var bg = panel.gameObject.AddComponent<Image>();
            bg.sprite = Load("UI_Window_Base.png", EventDir);
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.06f, 0.07f, 0.09f, 0.96f);

            // ---- 标题行 ----
            var titleRow = Rect("TitleRow", panel, new Vector2(0f, TitleH),
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), Vector2.zero);
            titleRow.anchorMax = new Vector2(1f, 1f);

            var junction = Rect("Junction", titleRow, new Vector2(32f, 32f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f));
            SpriteImage(junction, "UI_Sandbox_Junction.png");

            var title = TextNode("Title", titleRow, "前方岔路", 24,
                new Color(0.91f, 0.85f, 0.73f, 1f), TextAnchor.MiddleLeft);
            Stretch(title, new Vector2(56f, 0f), new Vector2(-160f, 0f));

            var countdown = TextNode("Countdown", titleRow, "", 18,
                new Color(0.54f, 0.58f, 0.65f, 1f), TextAnchor.MiddleRight);
            Stretch(countdown, new Vector2(PanelW - 200f, 0f), new Vector2(-16f, 0f));

            // ---- 轨道 ----
            var track = Rect("Track", panel, new Vector2(512f, TrackH),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(TitleH + NameH)));
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.sprite = Load("UI_Sandbox_LeverTrack.png", IconDir);
            trackImage.type = Image.Type.Sliced;
            trackImage.color = new Color(0.10f, 0.11f, 0.13f, 1f);
            track.gameObject.AddComponent<TrainLeverKnob>().Horizontal = true;

            var knob = Rect("Knob", track, new Vector2(96f, 96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            SpriteImage(knob, "UI_Sandbox_LeverKnob.png");
            knob.gameObject.AddComponent<TrainLeverKnob>().Horizontal = true;

            // ---- 4 个档位模板（运行时按岔口方向数显隐） ----
            for (int i = 0; i < 4; i++)
                BuildNotch(panel, i);
        }

        private static void BuildNotch(RectTransform panel, int index)
        {
            var notch = Rect($"Notch{index}", panel, new Vector2(NotchW, NameH + TrackH + StatusH + HotkeyH),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -TitleH));

            var arrow = Rect("Arrow", notch, new Vector2(ArrowSize, ArrowSize),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero);
            var arrowImage = arrow.gameObject.AddComponent<Image>();
            arrowImage.sprite = Load("UI_Sandbox_Dir_Straight.png", IconDir);
            arrowImage.raycastTarget = false;

            var name = TextNode("Name", notch, "", 18,
                new Color(0.91f, 0.85f, 0.73f, 1f), TextAnchor.UpperCenter);
            var nrt = name.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 1f);
            nrt.pivot = new Vector2(0.5f, 1f);
            nrt.sizeDelta = new Vector2(NotchW, NameH - ArrowSize);
            nrt.anchoredPosition = new Vector2(0f, -ArrowSize);

            var status = TextNode("Status", notch, "", 16,
                new Color(0.54f, 0.58f, 0.65f, 1f), TextAnchor.MiddleCenter);
            var srt = status.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 1f);
            srt.pivot = new Vector2(0.5f, 1f);
            srt.sizeDelta = new Vector2(NotchW, StatusH);
            srt.anchoredPosition = new Vector2(0f, -(NameH + TrackH));

            var hotkey = TextNode("Hotkey", notch, "", 16,
                new Color(0.54f, 0.58f, 0.65f, 1f), TextAnchor.MiddleCenter);
            var hrt = hotkey.rectTransform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.sizeDelta = new Vector2(NotchW, HotkeyH);
            hrt.anchoredPosition = new Vector2(0f, -(NameH + TrackH + StatusH));

            notch.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ 工具

        private static RectTransform Rect(string name, Transform parent, Vector2 size,
            Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static void SpriteImage(RectTransform rt, string file, Material material = null)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Load(file, IconDir);
            image.raycastTarget = true;
            if (material != null) image.material = material;
        }

        /// <summary>确保油门共用材质存在（Snowrail/UI/SpriteTint）；已存在就复用，不重置用户调过的值。</summary>
        private static Material EnsureThrottleMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(ThrottleMaterialPath);
            if (existing != null) return existing;

            var shader = Shader.Find("Snowrail/UI/SpriteTint");
            if (shader == null)
            {
                Debug.LogWarning("[TrainControl] 找不到 Shader Snowrail/UI/SpriteTint，油门会退回默认 UI 材质（不能调饱和度）。");
                return null;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialDir))
                AssetDatabase.CreateFolder("Assets/Materials", "UI");

            var mat = new Material(shader) { name = "Mat_SandboxThrottle" };
            mat.SetFloat("_Saturation", 1f);
            mat.SetFloat("_Brightness", 1f);
            AssetDatabase.CreateAsset(mat, ThrottleMaterialPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[TrainControl] 已创建 " + ThrottleMaterialPath + "（可在 Inspector 里调 Saturation / Brightness）");
            return mat;
        }

        private static Text TextNode(string name, Transform parent, string content, int size,
            Color color, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;

            var text = go.AddComponent<Text>();
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return text;
        }

        private static void Stretch(Text text, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        private static Sprite Load(string file, string dir)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(dir + file);
            if (sprite == null) Debug.LogWarning("[TrainControl] 载入失败：" + dir + file);
            return sprite;
        }
    }
}
