// =============================================================================
//  InteriorHudBuilder.cs —— 生成 / 补齐剖面 HUD 层级（Editor 工具，不进包）
//  归属：UI/Editor。
//
//  用法：菜单 Tools/Snowrail → 构建 / 补齐剖面 HUD（Interior）
//
//  ★ 非破坏式：**不删任何已有节点、不改你调好的位置尺寸**。
//      - 缺的节点补上、缺的组件补上；
//      - 所有 object 引用（_background / _bar / _art / _valueText / _panel / _label …）
//        每次都重新连一遍 —— 所以字段改名后重跑一次就能修好断掉的引用；
//      - 枚举 / 上限 / 文案 / 位置这些"数值"只在**新建节点**时写默认值，已有节点一律不动。
//    想彻底重来：先 Tools/Snowrail → 清除剖面 HUD，再点构建。
//    ★ 两个**刻意例外**（都不是"手调值"，而是结构/派生值）：
//      ① 删掉废弃的占位子节点 `Hint`；
//      ② 手牌面板高度不足 380 时抬到 380（装不下投放区条 + 卡牌）；
//         同时 `_startExpanded` 置 false（策划定：开局收起，点按钮才展开）——
//         收起位置不写死：`HandPanelToggleView` 会按面板实际高度自己算，保证整块移出屏幕下方。
//
//  ★ 布局默认**不用 LayoutGroup**（按钮/图标都是显式 anchor + anchoredPosition），
//    要改成别的排布方式，直接在 Editor 里拖 —— 重跑本工具不会覆盖。
//
//  ★ 前置条件：先 Window → TextMeshPro → Import TMP Essential Resources（否则本工具会拦你）。
//  ★ 文案一律英文：TMP 默认字体（LiberationSans SDF）**没有汉字**，中文会渲染成方块 □。
//    以后要中文，先做中文字体资产并挂到 TMP Settings 的 Fallback Font Assets 上，再改文案。
//
//  ★ 生成的只是**框架与占位**（白块、假文字）。美术/尺寸最终由 UI 同学在 Editor 里调，
//    调完记得把整块存成 Prefab。生成器保留的意义：场景冲突/写坏时可以"删了重建"。
// =============================================================================
using Snowrail.Cards;
using Snowrail.Core;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    public static class InteriorHudBuilder
    {
        private const string UndoLabel = "补齐剖面 HUD";

        private static readonly string[] GeneratedRootNames =
        {
            "StatusPanel", "HandCardHud", "HUD_Buttons", "DragLayer"
        };

        // 图标默认排布（新建时用；已有节点不动）
        private const float IconSize = 140f;
        private const float IconStepX = 160f;

        // 手牌面板：投放区条 74 + 间隙 12 + 卡牌 214 + 上下 padding 36 ≈ 336 → 给 380 留余量
        private const float MinHandPanelHeight = 380f;
        private const float DropZoneStripHeight = 74f;

        [MenuItem("Tools/Snowrail/构建 / 补齐剖面 HUD（Interior）")]
        public static void Build()
        {
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                EditorUtility.DisplayDialog("找不到 Canvas",
                    "当前场景里没有 Canvas。请先打开剖面场景（Assets/Scenes/Interior.unity）。", "好");
                return;
            }

            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("还没导入 TMP 字体",
                    "生成出来的文字会缺字体。\n\n" +
                    "请先 Window → TextMeshPro → Import TMP Essential Resources，然后再点一次本菜单。", "好");
                return;
            }

            ConfigureCanvasScaler(canvas);

            var statusPanel = BuildStatusPanel(canvas.transform);
            var handCardHud = BuildHandCardHud(canvas.transform);
            BuildButtons(canvas.transform, handCardHud);

            // 拖拽层最后建：它必须是 Canvas 的最后一个 sibling（同 Canvas 内靠后者画在上面）
            var dragLayer = EnsureDragLayer(canvas.transform);
            WireHandCardHud(handCardHud, dragLayer);

            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
                Debug.LogWarning("[UI] 场景里没有 EventSystem，按钮点不动。加一个：Hierarchy 右键 → UI → Event System。");

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = statusPanel.gameObject;
            SceneView.RepaintAll();

            Debug.Log("[UI] 剖面 HUD 已补齐/连线（可 Ctrl+Z 撤销）。已有节点的位置尺寸没有被改动。" +
                      "手牌：HandCardHud / Cards / DropZones / DragLayer 已建好并连线。");
        }

        [MenuItem("Tools/Snowrail/清除剖面 HUD（Interior）")]
        public static void RemoveGenerated()
        {
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null) return;

            int removed = 0;
            foreach (var name in GeneratedRootNames)
            {
                var t = canvas.transform.Find(name);
                if (t == null) continue;
                Undo.DestroyObjectImmediate(t.gameObject);
                removed++;
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[UI] 已清除 {removed} 个生成节点（可 Ctrl+Z 撤销）。");
        }

        // ---------------------------------------------------------------------
        //  各块
        // ---------------------------------------------------------------------

        private static void ConfigureCanvasScaler(Canvas canvas)
        {
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) return;

            Undo.RecordObject(scaler, UndoLabel);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        /// <summary>左上角：状态图标区（4 个图标，和按钮是同一种节点，只多了 StatIconView）。</summary>
        private static RectTransform BuildStatusPanel(Transform canvas)
        {
            var panel = Ensure(canvas, "StatusPanel", TopLeft, TopLeft, TopLeft,
                               new Vector2(40f, -40f), new Vector2(660f, 160f),
                               out _, typeof(InteriorHud));

            // ★ 不用 LayoutGroup：每个图标的 anchor + anchoredPosition 都是显式写死的，
            //   这样你在 Editor 里拖完，重跑本工具也不会被自动排布打乱。
            var kinds = new[]
            {
                ("Icon_BodyTemperature", HudStatKind.BodyTemperature, "\u00B0", 40f),
                ("Icon_Water", HudStatKind.Hydration, "", 100f),
                ("Icon_Hunger", HudStatKind.Satiety, "", 100f),
                ("Icon_Health", HudStatKind.Health, "", 100f)
            };

            for (int i = 0; i < kinds.Length; i++)
            {
                var (name, kind, suffix, maxValue) = kinds[i];
                MakeStatIcon(panel, name, kind, suffix, maxValue, i * IconStepX);
            }

            return panel;
        }

        private static void MakeStatIcon(Transform parent, string name,
                                         HudStatKind kind, string suffix, float maxValue, float offsetX)
        {
            // ★ 可交互元素 = UI Image 节点 + Button + HudInteractView；图标在此之上多挂 StatIconView
            var node = Ensure(parent, name, TopLeft, TopLeft, TopLeft,
                              new Vector2(offsetX, 0f), new Vector2(IconSize, IconSize), out bool created,
                              typeof(Image), typeof(Button), typeof(HudInteractView), typeof(StatIconView));

            if (created)
            {
                // 根节点自身的 Image = 透明点击区域（负责接收射线 + 承载 Button），不是美术层
                ConfigureImage(node.GetComponent<Image>(), new Color(1f, 1f, 1f, 0f), raycast: true, sliced: false);

                var so = new SerializedObject(node.GetComponent<StatIconView>());
                EnumInt(so, "_kind", (int)kind);
                Str(so, "_suffix", suffix);
                Float(so, "_maxValue", maxValue);
                Apply(so);
            }

            // ---- 四个部件（缺则建；Art 兼容旧名 Icon）----

            // 背景：常显，铺满一格。★ Button 的高亮打在它身上（targetGraphic 指它，不指 Art，
            //       否则低值变红会和 hover 变色互相覆盖）
            var bgRt = EnsureChild(node, "Background", null, Vector2.zero, Vector2.one, CenterMid,
                                   Vector2.zero, Vector2.zero, out bool bgCreated, typeof(Image));
            var background = bgRt.GetComponent<Image>();
            if (bgCreated)
            {
                ConfigureImage(background, new Color(1f, 1f, 1f, 0.07f), raycast: false, sliced: true);
                bgRt.SetSiblingIndex(0);   // 后加的子节点默认在最上层，背景必须压到底
            }
            if (created || bgCreated)
                ConfigureButton(node.GetComponent<Button>(), background, new Color(0.62f, 0.74f, 0.92f, 1f));

            // ---- 四个部件（缺则建；Art 兼容旧名 Icon）----
            var bar = EnsureChild(node, "Bar", null, CenterBottom, CenterBottom, CenterBottom,
                                  new Vector2(0f, 12f), new Vector2(124f, 16f), out bool barCreated, typeof(Image));
            var barImg = bar.GetComponent<Image>();
            if (barCreated)
            {
                ConfigureImage(barImg, new Color(0.95f, 0.93f, 0.85f, 1f), raycast: false, sliced: false);
                barImg.type = Image.Type.Filled;
                barImg.fillMethod = Image.FillMethod.Horizontal;
                barImg.fillOrigin = (int)Image.OriginHorizontal.Left;
                barImg.fillAmount = 1f;
            }

            var art = EnsureChild(node, "Art", "Icon", CenterMid, CenterMid, CenterMid,
                                  new Vector2(0f, 26f), new Vector2(84f, 84f), out bool artCreated, typeof(Image));
            var artImg = art.GetComponent<Image>();
            if (artCreated) ConfigureImage(artImg, Color.white, raycast: false, sliced: false);

            var valueRt = EnsureChild(node, "ValueText", null, CenterMid, CenterMid, CenterMid,
                                      new Vector2(0f, 26f), new Vector2(130f, 80f), out bool valueCreated,
                                      typeof(TextMeshProUGUI));
            var valueText = valueRt.GetComponent<TextMeshProUGUI>();
            if (valueCreated)
            {
                ConfigureLabel(valueText, "0", 46f, TextAlignmentOptions.Center);
                valueText.color = Color.white;
                valueRt.gameObject.SetActive(false);   // 普通状态看贴图，悬停才看数字
            }

            // ---- 连线（每次重连，字段改名后跑一次即可修好）----
            var statSo = new SerializedObject(node.GetComponent<StatIconView>());
            Ref(statSo, "_background", background);
            Ref(statSo, "_bar", barImg);
            Ref(statSo, "_art", artImg);
            Ref(statSo, "_valueText", valueText);
            Apply(statSo);
        }

        /// <summary>
        /// 底部中间：手牌区。★ 2026-09-29 起，这个节点同时是 `HandCardHud` 的宿主：
        /// 面板里装 `Cards`（卡牌容器，布局组挂它）+ `DropZones`（投放区条），拖拽层挂在 Canvas 下。
        /// </summary>
        private static RectTransform BuildHandCardHud(Transform canvas)
        {
            // 旧名 HandPanel → 新名 HandCardHud（复用现有节点，保留你调好的位置）
            var panel = EnsureChild(canvas, "HandCardHud", "HandPanel",
                                    BottomCenter, BottomCenter, new Vector2(0.5f, 0f),
                                    Vector2.zero, new Vector2(1400f, MinHandPanelHeight),
                                    out bool created, typeof(Image), typeof(HandCardHud));

            // ★ 面板矮了就把高度抬到 MinHandPanelHeight（只抬不降，不动你加得更高的值）
            if (panel.sizeDelta.y < MinHandPanelHeight)
            {
                var size = panel.sizeDelta;
                panel.sizeDelta = new Vector2(size.x, MinHandPanelHeight);
                Debug.Log($"[UI] 手牌面板高度从 {size.y} 抬到 {MinHandPanelHeight}（装不下投放区条 + 卡牌）。");
            }

            if (created)
                ConfigureImage(panel.GetComponent<Image>(), new Color(0f, 0f, 0f, 0.5f), raycast: true, sliced: true);

            // 废弃的占位提示：允许删（非破坏式生成器的例外之一）
            DeleteChild(panel, "Hint");

            // 卡牌容器：铺满面板下半部（上面给投放区条留 74+12），布局组挂它
            var cards = EnsureChild(panel, "Cards", null, Vector2.zero, Vector2.one, CenterMid,
                                    new Vector2(0f, -(DropZoneStripHeight + 12f) * 0.5f),
                                    new Vector2(0f, -(DropZoneStripHeight + 12f)), out _);
            EnsureHorizontalLayout(cards.gameObject, spacing: 18f, padding: new RectOffset(24, 24, 18, 18));

            // 投放区条：面板顶部一条（★ 必须在面板矩形内，否则收起时滑不干净）
            var zones = EnsureChild(panel, "DropZones", null, new Vector2(0f, 1f), new Vector2(1f, 1f),
                                    new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, DropZoneStripHeight), out _);

            MakeDropZone(zones, "PLAY CARD", HandCardDropAction.Play, -236f,
                         new Color(0.12f, 0.34f, 0.55f, 0.95f), new Color(0.22f, 0.56f, 0.84f, 1f));
            MakeDropZone(zones, "DISCARD", HandCardDropAction.Discard, 0f,
                         new Color(0.38f, 0.18f, 0.2f, 0.95f), new Color(0.7f, 0.28f, 0.3f, 1f));
            MakeDropZone(zones, "EQUIP", HandCardDropAction.Equip, 236f,
                         new Color(0.28f, 0.3f, 0.16f, 0.95f), new Color(0.55f, 0.62f, 0.25f, 1f));

            return panel;
        }

        /// <summary>拖拽层：Canvas 下、铺满全屏、保持在最后（拖拽中的卡牌会临时挂进来）。</summary>
        private static RectTransform EnsureDragLayer(Transform canvas)
        {
            var dragLayer = EnsureChild(canvas, "DragLayer", null, Vector2.zero, Vector2.one, CenterMid,
                                        Vector2.zero, Vector2.zero, out _);
            dragLayer.SetAsLastSibling();
            return dragLayer;
        }

        /// <summary>把一个投放区建好（Image + HandCardDropZone + TMP 文案）。</summary>
        private static void MakeDropZone(Transform parent, string name, HandCardDropAction action, float offsetX,
                                         Color normal, Color hover)
        {
            var zone = EnsureChild(parent, name, null, CenterMid, CenterMid, CenterMid,
                                   new Vector2(offsetX, 0f), new Vector2(220f, 64f), out bool created,
                                   typeof(Image), typeof(HandCardDropZone));

            if (created)
            {
                ConfigureImage(zone.GetComponent<Image>(), normal, raycast: true, sliced: true);

                var labelRt = EnsureChild(zone, "Label", null, Vector2.zero, Vector2.one, CenterMid,
                                          Vector2.zero, new Vector2(-16f, -12f), out bool labelCreated,
                                          typeof(TextMeshProUGUI));
                if (labelCreated)
                {
                    var tmp = labelRt.GetComponent<TextMeshProUGUI>();
                    ConfigureLabel(tmp, name, 22f, TextAlignmentOptions.Center);
                    tmp.color = new Color(1f, 1f, 1f, 0.92f);
                }

                // 竖排布局（文字在上 / 图标占满宽度 / 高度往上长）。图标节点由
                // InteriorArtApplier 建，所以这里只对已存在的子节点生效，跑一次套图菜单后会补齐。
                InteriorDropZoneLayout.ApplyZone(zone);

                var so = new SerializedObject(zone.GetComponent<HandCardDropZone>());
                EnumInt(so, "_action", (int)action);
                Col(so, "_normalColor", normal);
                Col(so, "_hoverColor", hover);
                Apply(so);
            }
        }

        /// <summary>手牌 HUD 的引用全部显式连好（字段改名后重跑一次就能修）。</summary>
        private static void WireHandCardHud(RectTransform panel, RectTransform dragLayer)
        {
            var so = new SerializedObject(panel.GetComponent<HandCardHud>());
            Ref(so, "_panel", panel);
            Ref(so, "_cardRoot", panel.Find("Cards") as RectTransform);
            Ref(so, "_dragLayer", dragLayer);

            var zonesProp = so.FindProperty("_dropZones");
            if (zonesProp != null)
            {
                var zones = panel.Find("DropZones");
                zonesProp.arraySize = 3;
                WireZone(zonesProp, 0, zones, "PLAY CARD");
                WireZone(zonesProp, 1, zones, "DISCARD");
                WireZone(zonesProp, 2, zones, "EQUIP");
            }
            else Warn(so, "_dropZones");

            Apply(so);
        }

        private static void WireZone(SerializedProperty arrayProp, int index, Transform zones, string zoneName)
        {
            var element = arrayProp.GetArrayElementAtIndex(index);
            var child = zones != null ? zones.Find(zoneName) : null;
            if (child == null)
            {
                Debug.LogWarning($"[UI] 找不到投放区 {zoneName}，_dropZones[{index}] 留空。");
                return;
            }
            element.objectReferenceValue = child.GetComponent<HandCardDropZone>();
        }

        /// <summary>删掉一个（废弃的）子节点 —— 非破坏式生成器的**唯一例外**，就为 Hint 一个占位块。</summary>
        private static void DeleteChild(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child == null) return;
            Undo.DestroyObjectImmediate(child.gameObject);
            Debug.Log($"[UI] 已删除废弃的占位子节点 {parent.name}/{name}。");
        }

        /// <summary>没有布局组就补一个；★ 场景里已经配好的不动（间距由美术定）。</summary>
        private static void EnsureHorizontalLayout(GameObject go, float spacing, RectOffset padding)
        {
            if (go.GetComponent<HorizontalLayoutGroup>() != null) return;

            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = padding;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }

        /// <summary>
        /// 右下角：两个按钮，和状态图标是同一种节点结构。
        /// ★ 不用 LayoutGroup —— 位置写在这两个按钮各自的 anchoredPosition 上，方便手动摆。
        /// </summary>
        private static void BuildButtons(Transform canvas, RectTransform handCardHud)
        {
            var root = Ensure(canvas, "HUD_Buttons", BottomRight, BottomRight, BottomRight,
                              new Vector2(-40f, 40f), new Vector2(560f, 110f), out _);

            // 第一个（贴右边），第二个在它左边 320px（= 300 + 20 间距）
            // ★ 文案用 "Show Hand"：开局是收起的（见下面的 _startExpanded）
            var toggle = MakeButton(root, "Btn_HandToggle", "Show Hand",
                                    new Vector2(0f, 0f), new Vector2(300f, 100f),
                                    typeof(HandPanelToggleView));

            var toggleSo = new SerializedObject(toggle.GetComponent<HandPanelToggleView>());
            Ref(toggleSo, "_interact", toggle.GetComponent<HudInteractView>());
            Ref(toggleSo, "_panel", handCardHud);
            Ref(toggleSo, "_label", FindLabel(toggle));
            Bool(toggleSo, "_startExpanded", false);                                  // ★ 开局收起（收起位置由脚本按面板高度自己算）
            Apply(toggleSo);

            var sceneSwitch = MakeButton(root, "Btn_SceneSwitch", "To Cabin",
                                         new Vector2(-320f, 0f), new Vector2(220f, 100f),
                                         typeof(SceneSwitchButtonView));

            var switchSo = new SerializedObject(sceneSwitch.GetComponent<SceneSwitchButtonView>());
            Ref(switchSo, "_interact", sceneSwitch.GetComponent<HudInteractView>());
            EnumInt(switchSo, "_sceneA", (int)GameSceneId.InteriorCutaway);
            EnumInt(switchSo, "_sceneB", (int)GameSceneId.IntroCabin);
            Apply(switchSo);
        }

        private static GameObject MakeButton(Transform parent, string name, string label,
                                             Vector2 anchoredPos, Vector2 size, System.Type behavior)
        {
            var node = Ensure(parent, name, BottomRight, BottomRight, BottomRight,
                              anchoredPos, size, out bool created,
                              typeof(Image), typeof(Button), typeof(HudInteractView), behavior);

            if (created)
            {
                var bg = node.GetComponent<Image>();
                ConfigureImage(bg, new Color(0.86f, 0.86f, 0.86f, 1f), raycast: true, sliced: true);
                ConfigureButton(node.GetComponent<Button>(), bg, new Color(0.86f, 0.86f, 0.86f, 1f));

                var labelRt = EnsureChild(node, "Label", null, Vector2.zero, Vector2.one, CenterMid,
                                          Vector2.zero, new Vector2(-24f, -20f), out bool labelCreated,
                                          typeof(TextMeshProUGUI));
                if (labelCreated)
                {
                    var tmp = labelRt.GetComponent<TextMeshProUGUI>();
                    ConfigureLabel(tmp, label, 30f, TextAlignmentOptions.Center);
                    tmp.color = new Color(0.13f, 0.11f, 0.09f, 1f);   // 深色字配浅底
                }
            }

            // 交互组件上的悬停信息也只在新建时填（不覆盖你的文案）
            if (created) ConfigureInteractHint(node.gameObject, DefaultTitleFor(name), DefaultHintFor(name));

            return node.gameObject;
        }

        private static string DefaultTitleFor(string nodeName)
        {
            if (nodeName == "Btn_HandToggle") return "Hand";
            if (nodeName == "Btn_SceneSwitch") return "Scene";
            return nodeName;
        }

        private static string DefaultHintFor(string nodeName)
        {
            if (nodeName == "Btn_HandToggle") return "Show / hide the hand area";
            if (nodeName == "Btn_SceneSwitch") return "Go to the intro cabin";
            return "";
        }

        /// <summary>给交互组件填悬停信息（只填数据，不负责显示）。★ 只在新建节点时调用。</summary>
        private static void ConfigureInteractHint(GameObject node, string title, string hint)
        {
            var interact = node.GetComponent<HudInteractView>();
            if (interact == null) return;

            var so = new SerializedObject(interact);
            Str(so, "_title", title);
            Str(so, "_hint", hint);
            Bool(so, "_appendValue", false);
            Apply(so);
        }

        private static TMP_Text FindLabel(GameObject button)
        {
            var t = button.transform.Find("Label");
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }

        // ---------------------------------------------------------------------
        //  建节点（不覆盖已有）
        // ---------------------------------------------------------------------

        private static readonly Vector2 CenterMid = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 CenterBottom = new Vector2(0.5f, 0f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 BottomCenter = new Vector2(0.5f, 0f);
        private static readonly Vector2 BottomRight = new Vector2(1f, 0f);

        /// <summary>按名字在 parent 里找子节点：有就复用（补组件、不动 RectTransform），没有才建。</summary>
        private static RectTransform Ensure(Transform parent, string name,
                                            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                            Vector2 anchoredPos, Vector2 size, out bool created,
                                            params System.Type[] extra)
            => EnsureChild(parent, name, null, anchorMin, anchorMax, pivot, anchoredPos, size, out created, extra);

        /// <summary>同上，但支持"旧名字"（例如 Art 以前叫 Icon）：找到旧名字会顺便改名。</summary>
        private static RectTransform EnsureChild(Transform parent, string name, string legacyName,
                                                 Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                                 Vector2 anchoredPos, Vector2 size, out bool created,
                                                 params System.Type[] extra)
        {
            Transform found = parent.Find(name);
            if (found == null && !string.IsNullOrEmpty(legacyName))
            {
                found = parent.Find(legacyName);
                if (found != null)
                {
                    Undo.RecordObject(found.gameObject, UndoLabel);
                    found.gameObject.name = name;   // 旧名迁移：改名但保留它的位置尺寸
                }
            }

            if (found != null)
            {
                created = false;
                AddMissingComponents(found.gameObject, extra);
                return (RectTransform)found;
            }

            created = true;
            return NewUI(name, parent, anchorMin, anchorMax, pivot, anchoredPos, size, extra);
        }

        private static void AddMissingComponents(GameObject go, System.Type[] comps)
        {
            if (comps == null) return;
            foreach (var t in comps)
            {
                if (t == null || t == typeof(RectTransform)) continue;
                if (go.GetComponent(t) != null) continue;

                Undo.AddComponent(go, t);
                Debug.Log($"[UI] {go.name} 补上缺少的组件 {t.Name}。");
            }
        }

        private static RectTransform NewUI(string name, Transform parent,
                                           Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                           Vector2 anchoredPos, Vector2 size, params System.Type[] extra)
        {
            var comps = new System.Type[extra.Length + 1];
            comps[0] = typeof(RectTransform);
            System.Array.Copy(extra, 0, comps, 1, extra.Length);

            var go = new GameObject(name, comps);
            Undo.RegisterCreatedObjectUndo(go, UndoLabel);
            go.transform.SetParent(parent, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        // ---------------------------------------------------------------------
        //  外观小工具
        // ---------------------------------------------------------------------

        private static void ConfigureButton(Button button, Image target, Color normalTint)
        {
            button.targetGraphic = target;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = TintColors(normalTint);
        }

        /// <summary>一套统一的高亮规格 —— 所有可交互元素都用它，改这里 = 全项目一起变。</summary>
        private static ColorBlock TintColors(Color normal)
        {
            var c = ColorBlock.defaultColorBlock;
            c.normalColor = normal;
            c.highlightedColor = Scale(normal, 1.35f);
            c.pressedColor = Scale(normal, 0.7f);
            c.selectedColor = Scale(normal, 1.1f);
            c.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.4f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0.08f;
            return c;
        }

        private static Color Scale(Color c, float k)
        {
            return new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);
        }

        private static void ConfigureImage(Image img, Color color, bool raycast, bool sliced)
        {
            if (img == null) return;
            img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
        }

        private static void ConfigureLabel(TMP_Text tmp, string text, float size, TextAlignmentOptions align)
        {
            if (tmp == null) return;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.raycastTarget = false;   // 文字不参与射线，点击统一落到父节点

            var font = TMP_Settings.defaultFontAsset;
            if (font != null) tmp.font = font;
        }

        // ---------------------------------------------------------------------
        //  连字段（私有 [SerializeField] 只能用 SerializedObject）
        // ---------------------------------------------------------------------

        private static void Ref(SerializedObject so, string field, Object value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.objectReferenceValue = value;
        }

        private static void EnumInt(SerializedObject so, string field, int enumIndex)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.enumValueIndex = enumIndex;
        }

        private static void Float(SerializedObject so, string field, float value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.floatValue = value;
        }

        private static void Str(SerializedObject so, string field, string value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.stringValue = value;
        }

        private static void Bool(SerializedObject so, string field, bool value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.boolValue = value;
        }

        private static void Col(SerializedObject so, string field, Color value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.colorValue = value;
        }

        private static void Apply(SerializedObject so) => so.ApplyModifiedProperties();

        private static void Warn(SerializedObject so, string field)
        {
            Debug.LogWarning($"[UI] {so.targetObject.GetType().Name} 上找不到字段 {field}，" +
                             "是不是改名了？改了就同步改 InteriorHudBuilder。");
        }
    }
}
