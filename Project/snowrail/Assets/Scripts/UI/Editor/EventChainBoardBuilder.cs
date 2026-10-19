// =============================================================================
//  EventChainBoardBuilder.cs —— 把「事件链看板」补进当前场景（Editor 工具，非破坏式）
//  归属：UI / 编辑器工具（不进构建）。
//
//  【做什么】照 UI/Editor/InteriorHudBuilder.cs / EventCardPopupBuilder.cs 的规矩，
//    把看板**跑起来需要的一整套对象**补进当前场景，并把字段连好。可反复跑，不会造出第二份：
//      Canvas（缺则建）
//        ├─ EventChainBoard        ← EventChainBoardView（看板本体）
//        │    ├─ Title             ← 顶部状态行
//        │    └─ Board             ← 卡片容器 ★ 同时是投放区（HandCardDropZone）
//        ├─ HandCardHud            ← 手牌面板（HandCardHud）
//        │    ├─ Cards             ← 卡牌容器
//        │    └─ DropZones         ← PLAY CARD / DISCARD / EQUIP
//        ├─ HandCardDemoSeeder     ← 开局发一张能推进测试链的牌
//        ├─ EventChainTestButton   ← 「开始事件链」（开发期入口）
//        └─ DragLayer              ← 拖拽层，必须是 Canvas 最后一个子节点
//
//  【★ 2026-10-13 修了一处"自测通过但实际没法用"的设计错误】
//    上一版把投放区做成 root 下一个独立的 `DropZone` 兄弟节点、并插在 Board **前面**（画在卡片下面）。
//    当时以为"卡片 raycastTarget = false，射线会穿过卡片落到投放区"，但漏了 Unity 的一条规则：
//      UI 的 IDropHandler 不是按"射线命中的对象"，而是从命中对象**沿父链向上**找（ExecuteEvents.GetEventHandler）。
//    卡片挂在 Board 下、投放区是 Board 的**兄弟** —— 拖到卡片上放，父链 Board → EventChainBoard → Canvas
//    里根本没有投放区，OnDrop 不会触发。也就是"除了看板空白处，别的地方都放不进去"。
//    现在把 HandCardDropZone 挪到 **Board 自己**身上：Board 是所有卡片的共同父节点，
//    从任意一张卡片往上冒泡都必然先到它 —— 整块看板（含卡片上方）都能投放，且不会挡住奖励卡的点击
//    （奖励卡的 Image 是开启 raycastTarget 的，它画在 Board 之上，点击先命中奖励卡）。
//
//  【为什么文案用旧版 UI.Text】与 EventCardSlideInView / HandCardHud 一致：
//    TMP 默认字体（LiberationSans SDF）没有汉字，中文会渲染成方块 □。
//
//  【为什么这里要写 _cardSize / _gap 这些"数值"】
//    Unity 不会把改过的 C# 字段初始值回填到**已经序列化过**的场景实例上。
//    SampleScene 里 EventChainBoardView 存的是放大前的旧值（150×88），
//    所以脚本默认值改成 210×123 之后，场景里跑的还是 150×88 —— 只能由构建脚本显式写一遍。
// =============================================================================
using Snowrail.Cards;
using Snowrail.UI;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    /// <summary>事件链看板的场景构建器（菜单 Tools / Snowrail / …）。</summary>
    public static class EventChainBoardBuilder
    {
        private const string RootName = "EventChainBoard";
        private const string BoardName = "Board";
        private const string TitleName = "Title";
        private const string TestButtonName = "EventChainTestButton";
        private const string TestButtonLabel = "开始事件链";

        /// <summary>上一版建过的独立投放区节点名；现在投放区改挂在 Board 上，见到就清掉。</summary>
        private const string StaleDropZoneName = "DropZone";

        // ---- 手牌宿主（与 InteriorHudBuilder 造出来的是同一套层级与名字）----
        private const string HandHudName = "HandCardHud";
        private const string CardsName = "Cards";
        private const string DropZonesName = "DropZones";
        private const string DragLayerName = "DragLayer";
        private const string SeederName = "HandCardDemoSeeder";

        /// <summary>开局发到手里、正好能推进示例链的那张牌（Assets/Data/Cards/Card_TestAction1.asset，Id = action1）。</summary>
        private const string SeedCardPath = "Assets/Data/Cards/Card_TestAction1.asset";

        // ★ 卡片放大到 210 宽后，一排 6 张连间距要 ~1370px，容器得跟着放宽。
        private const float BoardWidth = 1720f;
        private const float BoardHeight = 900f;

        // 手牌面板：投放区条 74 + 间隙 12 + 卡牌 214 + 上下 padding 36 ≈ 336 → 给 380 留余量
        private const float HandPanelWidth = 1400f;
        private const float HandPanelHeight = 380f;
        private const float DropZoneStripHeight = 74f;

        private static readonly Vector2 TestButtonSize = new Vector2(170f, 44f);
        private static readonly Vector2 TestButtonMargin = new Vector2(28f, 28f);
        private static readonly Color TestButtonColor = new Color(0.22f, 0.62f, 0.86f, 0.94f);
        private static readonly Color TitleColor = new Color(0.94f, 0.94f, 0.94f, 1f);

        /// <summary>投放区常态底色（几乎看不见，但要能接住射线）。同一份值会写进 HandCardDropZone._normalColor。</summary>
        private static readonly Color DropNormal = new Color(0.35f, 0.55f, 0.85f, 0.06f);

        /// <summary>拖拽悬停时的底色。同一份值会写进 HandCardDropZone._hoverColor。</summary>
        private static readonly Color DropHover = new Color(1f, 0.78f, 0.35f, 0.14f);

        // ─────────────────────────────────────────────────────────────────────
        //  菜单
        // ─────────────────────────────────────────────────────────────────────

        [MenuItem("Tools/Snowrail/构建 / 补齐事件链看板（当前场景）")]
        public static void Build()
        {
            Canvas canvas = EnsureCanvas();
            EventChainBoardView view = BuildInto(canvas);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = view.gameObject;
            SceneView.RepaintAll();

            Debug.Log($"[UI] 事件链看板已补齐：Canvas/{RootName}（投放区 = 它的 Board 子节点）；"
                      + $"手牌宿主：Canvas/{HandHudName}；起链按钮：Canvas/{TestButtonName}。");
        }

        [MenuItem("Tools/Snowrail/清除事件链看板（当前场景）")]
        public static void RemoveGenerated()
        {
            Canvas canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null) return;

            bool removed = RemoveIfExists(canvas.transform, RootName);
            removed |= RemoveIfExists(canvas.transform, TestButtonName);
            removed |= RemoveIfExists(canvas.transform, SeederName);

            // ★ 手牌那一套只在 SampleScene 是由本脚本建的；Interior 里是 InteriorHudBuilder 建的，
            //   所以这里**不删** HandCardHud / DragLayer —— 免得在剖面场景误删别人摆好的 UI。
            if (removed)
            {
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                Debug.Log($"[UI] 已清除 {RootName} / {TestButtonName} / {SeederName}"
                          + $"，并保留 Canvas 与 {HandHudName}（手牌宿主不归本工具管）。");
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  构建
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>把看板补进指定 Canvas（非破坏式，可反复跑）。</summary>
        public static EventChainBoardView BuildInto(Canvas canvas)
        {
            // ── 根：铺满全屏，只是个容器（没有 Image，不吃射线）────────────
            RectTransform root = EnsureRect(canvas.transform, RootName, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = Vector2.zero;

            // ── 标题：贴屏幕顶边 ───────────────────────────────────────────
            RectTransform title = EnsureRect(root, TitleName, false);
            title.anchorMin = new Vector2(0f, 1f);
            title.anchorMax = new Vector2(1f, 1f);
            title.pivot = new Vector2(0.5f, 1f);
            title.anchoredPosition = new Vector2(0f, -18f);
            title.sizeDelta = new Vector2(0f, 36f);
            Text titleText = EnsureText(title, 18, TitleColor, TextAnchor.MiddleCenter);

            // ── 卡片容器：看板脚本把自己的卡片都挂在这下面 ──────────────────
            RectTransform board = EnsureRect(root, BoardName, false);
            board.anchorMin = new Vector2(0.5f, 1f);
            board.anchorMax = new Vector2(0.5f, 1f);
            board.pivot = new Vector2(0.5f, 1f);
            board.anchoredPosition = new Vector2(0f, -60f);
            board.sizeDelta = new Vector2(BoardWidth, BoardHeight);

            // ── 投放区：就挂在 Board 上（见文件头的 ★ 说明）─────────────────
            //  HandCardDropZone.Awake 会把 _normalColor 刷到这张 Image 上，
            //  所以这里的 Image 颜色必须和写进去的 _normalColor 是同一个值。
            Image boardImage = EnsureComponent<Image>(board.gameObject);
            ConfigureSlicedImage(boardImage, DropNormal, raycast: true);

            HandCardDropZone dropZone = EnsureComponent<HandCardDropZone>(board.gameObject);
            var zoneSo = new SerializedObject(dropZone);
            EnumInt(zoneSo, "_action", (int)HandCardDropAction.Custom);
            Col(zoneSo, "_normalColor", DropNormal);
            Col(zoneSo, "_hoverColor", DropHover);
            Apply(zoneSo);

            // 上一版建在 root 下的独立 DropZone 兄弟节点：留着会是个不吃射线的空壳，清掉。
            if (RemoveIfExists(root, StaleDropZoneName))
                Debug.Log($"[UI] 已删除上一版遗留的独立投放区 {RootName}/{StaleDropZoneName}"
                          + "（投放区现在挂在 Board 上，才能接住落在卡片上的拖放）。");

            // ── 连线 ───────────────────────────────────────────────────────
            var view = EnsureComponent<EventChainBoardView>(root.gameObject);
            var so = new SerializedObject(view);
            Ref(so, "_board", board);
            Ref(so, "_title", titleText);
            Ref(so, "_dropZone", dropZone);
            Ref(so, "_cardSprite", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));

            // ★ 场景里存的是放大前的旧值；字段改名/默认值改了对已序列化的实例没有影响，必须显式写。
            Vec2(so, "_cardSize", new Vector2(210f, 123f));
            Vec2(so, "_smallSize", new Vector2(196f, 112f));
            Float(so, "_gap", 64f);
            Float(so, "_rowGap", 72f);
            Bool(so, "_autoStartOnPlay", true);   // 进 Play 直接起链
            Apply(so);

            // ── 手牌宿主 + 发牌器 + 起链按钮 ───────────────────────────────
            RectTransform handHud = BuildHandCardHud(canvas.transform, out RectTransform dragLayer);
            BuildSeeder(canvas.transform);
            Button testButton = BuildTestButton(canvas.transform, view);

            // 按钮要点得动、卡的拖拽要有射线。Canvas 是复用别人那份时，这些可能缺。
            EnsureComponent<GraphicRaycaster>(canvas.gameObject);
            EnsureEventSystem();

            // ── 画序（同一 Canvas 内靠后者画在**上面**）─────────────────────
            //  看板在最底 → 手牌面板压在它上面（否则手牌被全屏看板挡住，根本点不到）
            //  → 按钮 → 拖拽层最后（拖拽中的卡永远在最上，且它 blocksRaycasts = false，不挡射线）
            root.SetAsFirstSibling();
            handHud.SetAsLastSibling();
            testButton.transform.SetAsLastSibling();
            dragLayer.SetAsLastSibling();

            Debug.Log($"[UI] 事件链看板已补进 {GetPath(root)}（卡片容器 {board.sizeDelta}，"
                      + $"投放区在 {GetPath(board)} 上）；手牌宿主 {GetPath(handHud)}；"
                      + $"起链按钮：{GetPath(canvas.transform)}/{TestButtonName}。");
            return view;
        }

        /// <summary>
        /// 手牌面板那一套（HandCardHud / Cards / DropZones / DragLayer）—— 与
        /// InteriorHudBuilder.BuildHandCardHud 建的是同一结构。
        /// ★ 拖拽是由 HandCardHud 驱动的（HandCardView 自己只发事件）；
        ///   场景里没有 HandCardHud，手牌就拖不动，投放区永远收不到东西。
        /// </summary>
        private static RectTransform BuildHandCardHud(Transform canvas, out RectTransform dragLayer)
        {
            RectTransform panel = EnsureRect(canvas, HandHudName, false);
            panel.anchorMin = new Vector2(0.5f, 0f);
            panel.anchorMax = new Vector2(0.5f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(HandPanelWidth, HandPanelHeight);

            EnsureComponent<HandCardHud>(panel.gameObject);
            ConfigureSlicedImage(EnsureComponent<Image>(panel.gameObject),
                                 new Color(0f, 0f, 0f, 0.5f), raycast: true);

            // 卡牌容器：铺满面板下半部（上面给投放区条留 74 + 12）
            RectTransform cards = EnsureRect(panel, CardsName, false);
            cards.anchorMin = Vector2.zero;
            cards.anchorMax = Vector2.one;
            cards.pivot = new Vector2(0.5f, 0.5f);
            cards.anchoredPosition = new Vector2(0f, -(DropZoneStripHeight + 12f) * 0.5f);
            cards.sizeDelta = new Vector2(0f, -(DropZoneStripHeight + 12f));
            EnsureHorizontalLayout(cards.gameObject);

            // 投放区条：面板顶部一条
            RectTransform zones = EnsureRect(panel, DropZonesName, false);
            zones.anchorMin = new Vector2(0f, 1f);
            zones.anchorMax = new Vector2(1f, 1f);
            zones.pivot = new Vector2(0.5f, 1f);
            zones.anchoredPosition = Vector2.zero;
            zones.sizeDelta = new Vector2(0f, DropZoneStripHeight);

            MakeDropZone(zones, "PLAY CARD", HandCardDropAction.Play, -236f,
                         new Color(0.12f, 0.34f, 0.55f, 0.95f), new Color(0.22f, 0.56f, 0.84f, 1f));
            MakeDropZone(zones, "DISCARD", HandCardDropAction.Discard, 0f,
                         new Color(0.38f, 0.18f, 0.2f, 0.95f), new Color(0.7f, 0.28f, 0.3f, 1f));
            MakeDropZone(zones, "EQUIP", HandCardDropAction.Equip, 236f,
                         new Color(0.28f, 0.3f, 0.16f, 0.95f), new Color(0.55f, 0.62f, 0.25f, 1f));

            // 拖拽层：Canvas 下、铺满全屏（拖拽中的卡会临时挂进来）
            dragLayer = EnsureRect(canvas, DragLayerName, false);
            dragLayer.anchorMin = Vector2.zero;
            dragLayer.anchorMax = Vector2.one;
            dragLayer.pivot = new Vector2(0.5f, 0.5f);
            dragLayer.anchoredPosition = Vector2.zero;
            dragLayer.sizeDelta = Vector2.zero;

            // 连线（每次重连，字段改名后跑一次就能修好断掉的引用）
            var so = new SerializedObject(panel.GetComponent<HandCardHud>());
            Ref(so, "_panel", panel);
            Ref(so, "_cardRoot", cards);
            Ref(so, "_dragLayer", dragLayer);

            var zonesProp = so.FindProperty("_dropZones");
            if (zonesProp != null)
            {
                // 三个投放区按名字回找，顺序与上面 MakeDropZone 的调用顺序一致。
                string[] zoneNames = { "PLAY CARD", "DISCARD", "EQUIP" };
                zonesProp.arraySize = zoneNames.Length;
                for (int i = 0; i < zoneNames.Length; i++)
                {
                    Transform zone = zones.Find(zoneNames[i]);
                    HandCardDropZone dropZone = zone != null ? zone.GetComponent<HandCardDropZone>() : null;
                    if (dropZone == null)
                    {
                        Debug.LogWarning($"[UI] 找不到投放区 {zoneNames[i]}（{GetPath(zones)}），"
                                         + $"HandCardHud._dropZones[{i}] 会留空。");
                        continue;
                    }

                    zonesProp.GetArrayElementAtIndex(i).objectReferenceValue = dropZone;
                }
            }
            else Warn(so, "_dropZones");

            Apply(so);
            return panel;
        }

        /// <summary>把一个投放区建好（Image + HandCardDropZone + 旧版 Text 文案）。</summary>
        private static void MakeDropZone(Transform parent, string name, HandCardDropAction action, float offsetX,
                                         Color normal, Color hover)
        {
            RectTransform zone = EnsureRect(parent, name, false);
            zone.anchorMin = new Vector2(0.5f, 0.5f);
            zone.anchorMax = new Vector2(0.5f, 0.5f);
            zone.pivot = new Vector2(0.5f, 0.5f);
            zone.anchoredPosition = new Vector2(offsetX, 0f);
            zone.sizeDelta = new Vector2(220f, 64f);

            ConfigureSlicedImage(EnsureComponent<Image>(zone.gameObject), normal, raycast: true);

            HandCardDropZone dropZone = EnsureComponent<HandCardDropZone>(zone.gameObject);
            var so = new SerializedObject(dropZone);
            EnumInt(so, "_action", (int)action);
            Col(so, "_normalColor", normal);
            Col(so, "_hoverColor", hover);
            Apply(so);

            RectTransform label = EnsureRect(zone, "Label", false);
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.pivot = new Vector2(0.5f, 0.5f);
            label.anchoredPosition = Vector2.zero;
            label.sizeDelta = new Vector2(-16f, -12f);
            Text text = EnsureText(label, 20, new Color(1f, 1f, 1f, 0.92f), TextAnchor.MiddleCenter);
            text.text = name;
        }

        /// <summary>
        /// 开局发牌：挂一个 HandCardDemoSeeder，让它把手牌发到手里。
        /// ★ 不放这个，手牌是空的，玩家没有牌可以往看板里拖 —— 整条流程走不起来。
        /// </summary>
        private static void BuildSeeder(Transform canvas)
        {
            RectTransform host = EnsureRect(canvas, SeederName, false);
            host.anchorMin = new Vector2(0.5f, 0f);
            host.anchorMax = new Vector2(0.5f, 0f);
            host.pivot = new Vector2(0.5f, 0f);
            host.anchoredPosition = Vector2.zero;
            host.sizeDelta = new Vector2(1f, 1f);

            var seeder = EnsureComponent<HandCardDemoSeeder>(host.gameObject);
            var so = new SerializedObject(seeder);

            // ★ CardData 在 Snowrail.Core，不在 Snowrail.Cards（本文件 using 的是后者）。
            var seed = AssetDatabase.LoadAssetAtPath<Snowrail.Core.CardData>(SeedCardPath);
            var cardsProp = so.FindProperty("_startingCards");
            if (cardsProp == null)
            {
                Warn(so, "_startingCards");
            }
            else if (seed == null)
            {
                Debug.LogWarning($"[UI] 找不到发牌用的卡资产 {SeedCardPath}，手牌会是空的，拖拽演示走不起来。");
            }
            else
            {
                cardsProp.arraySize = 1;
                cardsProp.GetArrayElementAtIndex(0).objectReferenceValue = seed;
            }

            Str(so, "_ownerId", string.Empty);
            Bool(so, "_onlyWhenHandIsEmpty", true);
            Apply(so);
        }

        /// <summary>左上角那颗「点一下开一条链」的按钮（开发期入口；进 Play 也会自动起一条）。</summary>
        private static Button BuildTestButton(Transform canvas, EventChainBoardView view)
        {
            RectTransform root = EnsureRect(canvas, TestButtonName, false);
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(0f, 1f);
            root.anchoredPosition = new Vector2(TestButtonMargin.x, -TestButtonMargin.y);
            root.sizeDelta = TestButtonSize;

            ConfigureSlicedImage(EnsureComponent<Image>(root.gameObject), TestButtonColor, raycast: true);

            Button button = EnsureComponent<Button>(root.gameObject);
            button.targetGraphic = root.GetComponent<Image>();

            RectTransform label = EnsureRect(root, "Label", false);
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.pivot = new Vector2(0.5f, 0.5f);
            label.anchoredPosition = Vector2.zero;
            label.sizeDelta = Vector2.zero;
            Text text = EnsureText(label, 18, Color.white, TextAnchor.MiddleCenter);
            text.text = TestButtonLabel;

            // ★ 重连而不是追加：反复跑这个菜单，不会在 onClick 上挂出一串重复回调。
            button.onClick.RemoveAllListeners();
            UnityEventTools.AddPersistentListener(button.onClick, view.TestChain);
            EditorUtility.SetDirty(button);

            return button;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  场景基础设施（缺才建，已有就复用）
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>拿当前场景的 Canvas；没有就建一个。</summary>
        private static Canvas EnsureCanvas()
        {
            Canvas canvas = Object.FindObjectOfType<Canvas>();
            if (canvas != null) return canvas;

            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(go, "创建 Canvas");

            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            EnsureEventSystem();
            Debug.Log("[UI] 当前场景没有 Canvas，已新建一个（Screen Space - Overlay，1920×1080 自适应）。");
            return canvas;
        }

        /// <summary>投放区和按钮都靠它吃射线；没有的话点哪儿都没反应。</summary>
        private static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Undo.RegisterCreatedObjectUndo(go, "创建 EventSystem");
            Debug.Log("[UI] 当前场景没有 EventSystem，已新建一个（StandaloneInputModule，旧版 Input）。");
        }

        // ─────────────────────────────────────────────────────────────────────
        //  小工具（非破坏式）
        // ─────────────────────────────────────────────────────────────────────

        private static bool RemoveIfExists(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing == null) return false;

            Undo.DestroyObjectImmediate(existing.gameObject);
            return true;
        }

        private static RectTransform EnsureRect(Transform parent, string name, bool addImage)
        {
            Transform existing = parent.Find(name);
            GameObject go;

            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                Undo.RegisterCreatedObjectUndo(go, $"创建 {name}");
            }

            if (addImage) EnsureComponent<Image>(go);
            return (RectTransform)go.transform;
        }

        private static T EnsureComponent<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }

        /// <summary>没有布局组就补一个（间距由本工具定，卡牌是等宽等高的）。</summary>
        private static void EnsureHorizontalLayout(GameObject go)
        {
            var layout = EnsureComponent<HorizontalLayoutGroup>(go);
            layout.spacing = 18f;
            layout.padding = new RectOffset(24, 24, 18, 18);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }

        private static void ConfigureSlicedImage(Image img, Color color, bool raycast)
        {
            if (img == null) return;
            if (img.sprite == null) img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = raycast;
        }

        /// <summary>
        /// ★ 与上一版不同：字号/颜色/对齐**每次都写**。
        ///   旧版写的是 `if (text.fontSize <= 0)` —— 但 AddComponent 出来的 Text 默认 fontSize 就是 14（&gt; 0），
        ///   于是传进来的 18 永远写不进去，标题一直是 14px。生成物本来就以本工具为准，直接覆盖。
        /// </summary>
        private static Text EnsureText(RectTransform rect, int fontSize, Color color, TextAnchor anchor)
        {
            Text text = EnsureComponent<Text>(rect.gameObject);

            // Unity 2022.3 的内置 UI 字体已更名；写 Arial.ttf 会抛异常。
            if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            text.fontSize = fontSize;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static string GetPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }

            return path;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  连字段（私有 [SerializeField] 只能用 SerializedObject）
        //  ★ 每个都判空 + 报警：字段改名时给一行清楚的警告，而不是 NullReferenceException。
        // ─────────────────────────────────────────────────────────────────────

        private static void Ref(SerializedObject so, string field, Object value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.objectReferenceValue = value;
        }

        private static void Vec2(SerializedObject so, string field, Vector2 value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.vector2Value = value;
        }

        private static void Float(SerializedObject so, string field, float value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.floatValue = value;
        }

        private static void Bool(SerializedObject so, string field, bool value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.boolValue = value;
        }

        private static void Str(SerializedObject so, string field, string value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.stringValue = value;
        }

        private static void Col(SerializedObject so, string field, Color value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.colorValue = value;
        }

        private static void EnumInt(SerializedObject so, string field, int enumIndex)
        {
            var p = so.FindProperty(field);
            if (p == null) { Warn(so, field); return; }
            p.enumValueIndex = enumIndex;
        }

        private static void Apply(SerializedObject so) => so.ApplyModifiedPropertiesWithoutUndo();

        private static void Warn(SerializedObject so, string field)
        {
            Debug.LogWarning($"[UI] {so.targetObject.GetType().Name} 上找不到字段 {field}，"
                             + "是不是改名了？改了就同步改 EventChainBoardBuilder。");
        }
    }
}
