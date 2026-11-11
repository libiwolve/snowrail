// =============================================================================
//  InteriorArtApplier.cs —— 把美术图套到 InteriorUI 预制体上（Editor 工具，不进包）
//  归属：UI/Editor。
//
//  用法：菜单 Tools/Snowrail → 美术 / 套用 Interior 状态图标
//
//  ★ 只改 Assets/Prefabs/UI/InteriorUI.prefab **这个资源本身**：
//      - 不碰任何场景（场景里的实例会自动跟着 prefab 变）
//      - 不需要打开 Prefab Mode
//      - 不手写 YAML，走 PrefabUtility.LoadPrefabContents / SaveAsPrefabAsset
//  ★ 幂等：重复点只会把值刷成同一套，不会叠加节点。
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    public static class InteriorArtApplier
    {
        private const string PrefabPath = "Assets/Prefabs/UI/InteriorUI.prefab";
        private const string ArtRoot = "Assets/Textures/UI/Interior/";

        // 与美术约定好的尺寸（见 Docs/CleverXiaobai/InteriorUI美术资产清单.md §2.1）
        private const float BarSize = 132f;      // 水位圆，比 140 的底盘小一圈
        private const float ArtSize = 84f;       // 中间的图标
        private const float ValueWidth = 130f;
        private const float ValueHeight = 80f;

        /// <summary>节点名 → 美术文件名里那一段。</summary>
        private static readonly string[,] Stats =
        {
            { "Icon_BodyTemperature", "Temp" },
            { "Icon_Water", "Water" },
            { "Icon_Hunger", "Satiety" },
            { "Icon_Health", "Health" }
        };

        [MenuItem("Tools/Snowrail/美术 / 套用 Interior 状态图标")]
        public static void ApplyStatIcons()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
            {
                EditorUtility.DisplayDialog("打开失败", "读不到预制体：" + PrefabPath, "好");
                return;
            }

            int touched = 0;

            try
            {
                var panel = root.transform.Find("StatusPanel");
                if (panel == null)
                {
                    EditorUtility.DisplayDialog("结构不对", "预制体里没有 StatusPanel。", "好");
                    return;
                }

                for (int i = 0; i < Stats.GetLength(0); i++)
                {
                    string nodeName = Stats[i, 0];
                    string key = Stats[i, 1];

                    var icon = panel.Find(nodeName);
                    if (icon == null)
                    {
                        Debug.LogWarning($"[美术] StatusPanel 下找不到 {nodeName}，跳过。");
                        continue;
                    }

                    touched += ApplyDisk(icon, key);
                    touched += ApplyBar(icon, key);
                    touched += ApplyArt(icon, key);
                    touched += Recenter(icon, "ValueText", ValueWidth, ValueHeight);
                    touched += ClearPlaceholderBackground(icon);
                    touched += DisableLowWarning(icon);
                }
            }
            finally
            {
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[美术] 已把状态图标套用并保存到 {PrefabPath}（刷新了 {touched} 个部件）。" +
                      "场景里的实例会自动跟着 prefab 变，不需要手动改场景。");
        }

        /// <summary>
        /// 第二批：按钮底图 + 手牌面板去底 + 投放区（虚线框 / 图标 / 文案让位）+ 三档换图。
        /// 同样只改 prefab 资源，幂等。
        /// </summary>
        [MenuItem("Tools/Snowrail/美术 / 套用 Interior 按钮与投放区")]
        public static void ApplyButtonsAndDropZones()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
            {
                EditorUtility.DisplayDialog("打开失败", "读不到预制体：" + PrefabPath, "好");
                return;
            }

            int touched = 0;

            try
            {
                touched += ApplyButtons(root.transform);
                touched += ClearHandPanel(root.transform);
                touched += ApplyDropZones(root.transform);
                touched += ApplyStageSprites(root.transform);
            }
            finally
            {
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[美术] 已把按钮 / 面板 / 投放区 / 三档图套用并保存到 {PrefabPath}" +
                      $"（刷新了 {touched} 处）。场景里的实例会自动跟着 prefab 变。");
        }

        // ---------------------------------------------------------------------
        //  第二批
        // ---------------------------------------------------------------------

        private static int ApplyButtons(Transform root)
        {
            var bar = root.Find("HUD_Buttons");
            if (bar == null) { Debug.LogWarning("[美术] 找不到 HUD_Buttons。"); return 0; }

            int n = 0;
            foreach (var name in new[] { "Btn_HandToggle", "Btn_SceneSwitch" })
            {
                var button = bar.Find(name) as RectTransform;
                if (button == null) { Debug.LogWarning($"[美术] 找不到 {name}。"); continue; }

                var image = button.GetComponent<Image>();
                if (image != null)
                {
                    image.sprite = Load("Button/UI_Button_Base");
                    image.type = Image.Type.Sliced;
                    image.color = Color.white;          // 旧值是 0.86 灰，会把美术固定色乘暗
                    n++;
                }

                // ★ 不做 ColorTint：按钮底图是美术定死的颜色，乘任何颜色都会变暗
                var selectable = button.GetComponent<Button>();
                if (selectable != null) { selectable.transition = Selectable.Transition.None; n++; }

                if (name == "Btn_SceneSwitch") n += ApplySceneSwitchIcon(button);
            }
            return n;
        }

        /// <summary>场景切换按钮：加一个 Icon 子节点，并把双态图连到 SceneSwitchButtonView 上。</summary>
        private static int ApplySceneSwitchIcon(RectTransform button)
        {
            var iconRt = EnsureRect(button, "Icon", typeof(CanvasRenderer), typeof(Image));
            var image = iconRt.GetComponent<Image>();
            image.sprite = Load("Button/UI_Icon_Scene_Sandbox");
            image.type = Image.Type.Simple;
            image.color = Color.white;
            image.raycastTarget = false;
            LeftSide(iconRt, 48f, 24f);
            iconRt.SetAsFirstSibling();                 // 图标在文字下面，别压住 Label

            var labelRt = button.Find("Label") as RectTransform;
            if (labelRt != null)
            {
                labelRt.anchorMin = new Vector2(0.24f, 0f);   // 给左侧图标让位
                labelRt.anchorMax = Vector2.one;
            }

            var view = button.GetComponent<SceneSwitchButtonView>();
            if (view != null)
            {
                var so = new SerializedObject(view);
                SetRef(so, "_icon", image);
                SetRef(so, "_iconWhenInA", Load("Button/UI_Icon_Scene_Sandbox"));   // 在车厢 → 显示“去沙盘”
                SetRef(so, "_iconWhenInB", Load("Button/UI_Icon_Scene_Cabin"));     // 在沙盘 → 显示“去车厢”
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return 2;
        }

        /// <summary>手牌面板不出图：保留 Image 挡点击，但完全透明。</summary>
        private static int ClearHandPanel(Transform root)
        {
            var panel = root.Find("HandCardHud");
            var image = panel != null ? panel.GetComponent<Image>() : null;
            if (image == null) return 0;

            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            return 1;
        }

        /// <summary>三个投放区：底图透明 + 程序虚线框 + 左侧动作图标 + 文案右让。</summary>
        private static int ApplyDropZones(Transform root)
        {
            var zones = root.Find("HandCardHud/DropZones");
            if (zones == null) { Debug.LogWarning("[美术] 找不到 HandCardHud/DropZones。"); return 0; }

            string[,] map =
            {
                { "PLAY CARD", "UI_DropZone_Play" },
                { "DISCARD", "UI_DropZone_Discard" },
                { "EQUIP", "UI_DropZone_Equip" }
            };

            int n = 0;
            for (int i = 0; i < map.GetLength(0); i++)
            {
                var zone = zones.Find(map[i, 0]) as RectTransform;
                if (zone == null) { Debug.LogWarning($"[美术] 找不到投放区 {map[i, 0]}。"); continue; }

                // ① 射线层：只挡点击，不画
                var hit = zone.GetComponent<Image>();
                if (hit != null)
                {
                    hit.sprite = null;
                    hit.type = Image.Type.Simple;
                    hit.color = new Color(1f, 1f, 1f, 0f);
                    hit.raycastTarget = true;
                    n++;
                }

                // ② 虚线框（程序生成，颜色仍走 HandCardDropZone 的 _normalColor / _hoverColor）
                var frameRt = EnsureRect(zone, "Frame", typeof(CanvasRenderer));
                Stretch(frameRt);
                var frame = frameRt.GetComponent<DashedRectGraphic>();
                if (frame == null) frame = DashedRectGraphic.Attach(frameRt, Color.white);
                frameRt.SetAsFirstSibling();
                n++;

                // ③ 动作图标
                var iconRt = EnsureRect(zone, "Icon", typeof(CanvasRenderer), typeof(Image));
                var iconImage = iconRt.GetComponent<Image>();
                iconImage.sprite = Load("DropZone/" + map[i, 1]);
                iconImage.type = Image.Type.Simple;
                iconImage.color = Color.white;
                iconImage.raycastTarget = false;
                LeftSide(iconRt, 40f, 16f);
                iconRt.SetSiblingIndex(1);
                n++;

                // ④ 文案右让
                var labelRt = zone.Find("Label") as RectTransform;
                if (labelRt != null)
                {
                    labelRt.anchorMin = new Vector2(0.24f, 0f);
                    labelRt.anchorMax = Vector2.one;
                    labelRt.SetSiblingIndex(2);
                    n++;
                }

                // ⑤ 把虚线框连给运行时组件
                var dropZone = zone.GetComponent<Snowrail.Cards.HandCardDropZone>();
                if (dropZone != null)
                {
                    var so = new SerializedObject(dropZone);
                    SetRef(so, "_frame", frame);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    n++;
                }
            }
            return n;
        }

        /// <summary>三档图：按比例换 High / Med / Low（阈值 0.66 / 0.33）。</summary>
        private static int ApplyStageSprites(Transform root)
        {
            var panel = root.Find("StatusPanel");
            if (panel == null) return 0;

            int n = 0;
            for (int i = 0; i < Stats.GetLength(0); i++)
            {
                var icon = panel.Find(Stats[i, 0]);
                var view = icon != null ? icon.GetComponent<StatIconView>() : null;
                if (view == null) continue;

                var so = new SerializedObject(view);
                var stages = so.FindProperty("_artByStage");
                var thresholds = so.FindProperty("_stageThresholds");
                if (stages == null || thresholds == null) continue;

                string key = Stats[i, 1];
                stages.arraySize = 3;
                stages.GetArrayElementAtIndex(0).objectReferenceValue = Load($"Stat/UI_Icon_{key}_High");
                stages.GetArrayElementAtIndex(1).objectReferenceValue = Load($"Stat/UI_Icon_{key}_Med");
                stages.GetArrayElementAtIndex(2).objectReferenceValue = Load($"Stat/UI_Icon_{key}_Low");

                thresholds.arraySize = 3;
                thresholds.GetArrayElementAtIndex(0).floatValue = 0.66f;
                thresholds.GetArrayElementAtIndex(1).floatValue = 0.33f;
                thresholds.GetArrayElementAtIndex(2).floatValue = 0f;

                so.ApplyModifiedPropertiesWithoutUndo();
                n++;
            }
            return n;
        }

        // ---------------------------------------------------------------------
        //  建节点
        // ---------------------------------------------------------------------

        /// <summary>按名字找子节点，没有就建（带 RectTransform + 指定组件）。</summary>
        private static RectTransform EnsureRect(Transform parent, string name, params System.Type[] extra)
        {
            var existing = parent.Find(name) as RectTransform;
            if (existing != null)
            {
                foreach (var t in extra)
                    if (existing.GetComponent(t) == null) existing.gameObject.AddComponent(t);
                return existing;
            }

            var types = new System.Type[extra.Length + 1];
            types[0] = typeof(RectTransform);
            System.Array.Copy(extra, 0, types, 1, extra.Length);

            var go = new GameObject(name, types);
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>铺满父节点。</summary>
        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>贴父节点左侧、垂直居中。</summary>
        private static void LeftSide(RectTransform rt, float size, float x)
        {
            var leftMid = new Vector2(0f, 0.5f);
            rt.anchorMin = leftMid;
            rt.anchorMax = leftMid;
            rt.pivot = leftMid;
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(size, size);
        }

        private static void SetRef(SerializedObject so, string field, Object value)
        {
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[美术] {so.targetObject.GetType().Name} 上找不到字段 {field}。");
                return;
            }
            p.objectReferenceValue = value;
        }

        // ---------------------------------------------------------------------
        //  每个部件
        // ---------------------------------------------------------------------

        /// <summary>底盘：换成圆盘图，并且把原来 alpha 0.07 的占位色刷回不透明。</summary>
        private static int ApplyDisk(Transform icon, string key)
        {
            var image = Child(icon, "Background")?.GetComponent<Image>();
            if (image == null) return 0;

            image.sprite = Load($"Stat/UI_StatDisk_{key}");
            image.type = Image.Type.Simple;
            image.color = Color.white;      // ★ 关键：旧值是 alpha 0.07，不刷白圆盘几乎看不见
            image.raycastTarget = false;
            return 1;
        }

        /// <summary>水位：换成纯色实心圆，竖切从下往上长（上沿就是液面）。</summary>
        private static int ApplyBar(Transform icon, string key)
        {
            var rt = Child(icon, "Bar") as RectTransform;
            if (rt == null) return 0;

            var image = rt.GetComponent<Image>();
            if (image == null) return 0;

            image.sprite = Load($"Stat/UI_StatLevel_{key}");
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Vertical;
            image.fillOrigin = (int)Image.OriginVertical.Bottom;
            image.fillAmount = 1f;
            image.color = Color.white;
            image.raycastTarget = false;

            Center(rt, BarSize, BarSize);
            return 1;
        }

        /// <summary>中间图标：先只接 Med 一张（分档换图是下一步）。</summary>
        private static int ApplyArt(Transform icon, string key)
        {
            var rt = (Child(icon, "Art") ?? Child(icon, "Icon")) as RectTransform;   // 旧名字兼容
            if (rt == null) return 0;

            var image = rt.GetComponent<Image>();
            if (image == null) return 0;

            image.sprite = Load($"Stat/UI_Icon_{key}_Med");
            image.type = Image.Type.Simple;
            image.color = Color.white;
            image.raycastTarget = false;

            Center(rt, ArtSize, ArtSize);
            return 1;
        }

        /// <summary>数字也归到圆心（原来是给横条让位的 (0,26)）。</summary>
        private static int Recenter(Transform icon, string name, float w, float h)
        {
            var rt = Child(icon, name) as RectTransform;
            if (rt == null) return 0;

            Center(rt, w, h);
            return 1;
        }

        /// <summary>
        /// 根节点自己的 Image 只是“接射线的透明层”（承载 Button / 鼠标事件），不能画东西。
        /// 旧值是一个 alpha 0.07 的内置白块 ⇒ 在圆盘背后变成一个灰方块。
        /// </summary>
        private static int ClearPlaceholderBackground(Transform icon)
        {
            var image = icon.GetComponent<Image>();
            if (image == null) return 0;

            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = new Color(1f, 1f, 1f, 0f);   // 完全透明，但 raycastTarget 保留
            image.raycastTarget = true;
            return 1;
        }

        /// <summary>关掉“低值把图标 / 数字染红”（_lowRatio = 0 ⇒ 代码里视为关闭）。</summary>
        private static int DisableLowWarning(Transform icon)
        {
            var view = icon.GetComponent<StatIconView>();
            if (view == null) return 0;

            var so = new SerializedObject(view);
            var p = so.FindProperty("_lowRatio");
            if (p == null) return 0;

            p.floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return 1;
        }

        // ---------------------------------------------------------------------
        //  小工具
        // ---------------------------------------------------------------------

        private static void Center(RectTransform rt, float w, float h)
        {
            var center = new Vector2(0.5f, 0.5f);
            rt.anchorMin = center;
            rt.anchorMax = center;
            rt.pivot = center;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
        }

        private static Transform Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t == null) Debug.LogWarning($"[美术] {parent.name} 下找不到子节点 {name}。");
            return t;
        }

        private static Sprite Load(string relative)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + relative + ".png");
            if (sprite == null) Debug.LogWarning($"[美术] 找不到贴图 {ArtRoot}{relative}.png");
            return sprite;
        }
    }
}
