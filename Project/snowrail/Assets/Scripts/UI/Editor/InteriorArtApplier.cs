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

                // 视觉改成图标按钮（位置保持 prefab 里的手工摆位）
                n += MakeIconButton(button);

                if (name == "Btn_HandToggle") n += ApplyHandToggleIcon(button);
                if (name == "Btn_SceneSwitch") n += ApplySceneSwitchIcon(button);
            }
            return n;
        }

        /// <summary>
        /// 把按钮改成「图标即按钮」：底图完全透明只留射线、图标铺满、文字不显示。
        /// ★ <b>尺寸 / 位置 / 锚点 / 轴心一概不碰</b> —— 这两个按钮在 Prefab 里手工摆位定尺寸，
        ///    重跑本菜单不会把手调的布局刷回默认值。
        /// </summary>
        private static int MakeIconButton(RectTransform button)
        {
            int n = 0;

            // ① 底图不再画东西，只保留挡点击
            var image = button.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = null;
                image.type = Image.Type.Simple;
                image.color = new Color(1f, 1f, 1f, 0f);
                image.raycastTarget = true;
                n++;
            }

            // ③ ★ 不做 ColorTint：图标是美术定死的颜色，乘任何颜色都会变暗
            var selectable = button.GetComponent<Button>();
            if (selectable != null) { selectable.transition = Selectable.Transition.None; n++; }

            // ④ 文字不显示（图标已经说明了功能）
            var label = button.Find("Label");
            if (label != null && label.gameObject.activeSelf)
            {
                label.gameObject.SetActive(false);
                n++;
            }

            // ⑤ 图标：铺满整个按钮
            var iconRt = EnsureRect(button, "Icon", typeof(CanvasRenderer), typeof(Image));
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            iconRt.SetAsFirstSibling();

            var iconImage = iconRt.GetComponent<Image>();
            iconImage.type = Image.Type.Simple;
            iconImage.color = Color.white;
            iconImage.raycastTarget = false;
            n++;

            return n;
        }

        /// <summary>
        /// 手牌展开 / 收起按钮：把双态图连到 HandPanelToggleView 上（图标节点由 MakeIconButton 建好）。
        /// ★ 图按“点了会做什么”选：展开中 → 叠齐的牌堆（Hide），收起时 → 扇形牌（Show），和文案一致。
        /// </summary>
        private static int ApplyHandToggleIcon(RectTransform button)
        {
            var iconRt = button.Find("Icon") as RectTransform;
            var image = iconRt != null ? iconRt.GetComponent<Image>() : null;
            if (image == null) { Debug.LogWarning("[美术] Btn_HandToggle 没有 Icon 节点。"); return 0; }

            image.sprite = Load("Button/UI_Icon_Hand_Show");   // 开局是收起的

            var view = button.GetComponent<HandPanelToggleView>();
            if (view != null)
            {
                var so = new SerializedObject(view);
                SetRef(so, "_icon", image);
                SetRef(so, "_iconWhenExpanded", Load("Button/UI_Icon_Hand_Hide"));    // 展开中 → 点了会收起
                SetRef(so, "_iconWhenCollapsed", Load("Button/UI_Icon_Hand_Show"));   // 收起中 → 点了会展开
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return 2;
        }

        /// <summary>场景切换按钮：双态图连到 SceneSwitchButtonView（图标节点由 MakeIconButton 建好）。</summary>
        private static int ApplySceneSwitchIcon(RectTransform button)
        {
            var iconRt = button.Find("Icon") as RectTransform;
            var image = iconRt != null ? iconRt.GetComponent<Image>() : null;
            if (image == null) { Debug.LogWarning("[美术] Btn_SceneSwitch 没有 Icon 节点。"); return 0; }

            image.sprite = Load("Button/UI_Icon_Scene_Sandbox");   // 在车厢时显示“去沙盘”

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
            string path = ArtRoot + relative + ".png";
            EnsureSpriteImport(path);

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogWarning($"[美术] 找不到贴图 {path}");
            return sprite;
        }

        /// <summary>
        /// 新交付的 png 在本工程（3D 模式）会按 Default 纹理导入，`Load&lt;Sprite&gt;` 会拿到 null。
        /// 这里把参数对齐到现有 Interior 图那套，唯一性只在第一次导入时生效，之后不再重导。
        /// </summary>
        private static void EnsureSpriteImport(string path)
        {
            if (!System.IO.File.Exists(path)) return;

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (importer == null || importer.textureType == TextureImporterType.Sprite) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            // ★ 再同步导一次，确保调用方紧接着的 LoadAssetAtPath<Sprite> 一定拿得到
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            Debug.Log($"[美术] {path} 原来是 Default 纹理，已改成 Sprite（UI 才能当 Sprite 引用）。");
        }
    }
}
