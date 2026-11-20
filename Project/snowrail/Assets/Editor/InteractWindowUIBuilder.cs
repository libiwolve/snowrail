using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Snowrail.Core;
using Snowrail.UI;

namespace Snowrail.EditorTools
{
    /// <summary>生成空设施窗口 prefab：仅 Canvas + 标题 + 右上角关闭按钮。</summary>
    public static class InteractWindowUIBuilder
    {
        public const string PrefabPath = "Assets/Prefabs/UI/InteractWindowUI.prefab";
        private const string EventUiTextureFolder = "Assets/Textures/UI/EventUI/";

        private static readonly Color PanelFallback = new Color(0.16f, 0.17f, 0.20f, 0.98f);
        private static readonly Color TitleColor = new Color(0.96f, 0.94f, 0.88f, 1f);

        [MenuItem("Tools/Snowrail/生成 InteractWindowUI 预制体", false, 60)]
        public static void Build()
        {
            var go = new GameObject("InteractWindowUI", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = UISortingOrder.FacilityWindow;

            go.AddComponent<GraphicRaycaster>();
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            scaler.scaleFactor = 1f;

            var host = go.AddComponent<InteractWindowHost>();

            var shell = new GameObject("WindowShell", typeof(RectTransform), typeof(Image));
            var shellRt = (RectTransform)shell.transform;
            shellRt.SetParent(go.transform, false);
            shellRt.anchorMin = shellRt.anchorMax = new Vector2(0.5f, 0.5f);
            shellRt.pivot = new Vector2(0.5f, 0.5f);
            shellRt.sizeDelta = new Vector2(900f, 600f);
            shellRt.anchoredPosition = Vector2.zero;
            var bg = shell.GetComponent<Image>();
            var panelSprite = LoadEventSprite("UI_Window_Base.png");
            bg.sprite = panelSprite;
            bg.type = Image.Type.Sliced;
            bg.color = panelSprite != null ? Color.white : PanelFallback;
            bg.raycastTarget = true;
            if (panelSprite == null)
                Debug.LogWarning("[Facilities][UI] 找不到 UI_Window_Base.png，窗口使用纯色后备。");

            var view = shell.AddComponent<FacilityWindowShellView>();

            var header = NewRect("TitleBar", shellRt);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, 64f);
            header.anchoredPosition = Vector2.zero;
            var headerBg = header.gameObject.AddComponent<Image>();
            var titleBarSprite = LoadEventSprite("UI_Window_TitleBar.png");
            headerBg.sprite = titleBarSprite;
            headerBg.type = Image.Type.Sliced;
            headerBg.color = titleBarSprite != null ? Color.white : new Color(1f, 1f, 1f, 0.04f);
            headerBg.raycastTarget = false;

            var titleRt = NewRect("Title", header);
            titleRt.anchorMin = new Vector2(0f, 0f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.offsetMin = new Vector2(24f, 0f);
            titleRt.offsetMax = new Vector2(-80f, 0f);
            var title = AddText(titleRt, "设施", 30, TitleColor, TextAnchor.MiddleLeft);

            var closeRt = NewRect("Btn_Close", header);
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-12f, -8f);
            closeRt.sizeDelta = new Vector2(48f, 48f);
            var closeImg = closeRt.gameObject.AddComponent<Image>();
            var closeSprite = LoadEventSprite("UI_Btn_Close.png");
            closeImg.sprite = closeSprite;
            closeImg.type = Image.Type.Sliced;
            closeImg.color = closeSprite != null ? Color.white : new Color(0.78f, 0.30f, 0.28f, 0.95f);
            var closeBtn = closeRt.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;

            var xRt = NewRect("Label", closeRt);
            xRt.anchorMin = Vector2.zero;
            xRt.anchorMax = Vector2.one;
            xRt.offsetMin = xRt.offsetMax = Vector2.zero;
            AddText(xRt, "×", 34, Color.white, TextAnchor.MiddleCenter);

            var bodyRt = NewRect("Body", shellRt);
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(24f, 24f);
            bodyRt.offsetMax = new Vector2(-24f, -72f);

            var bodyBgRt = NewRect("BodyBg", bodyRt);
            bodyBgRt.anchorMin = Vector2.zero;
            bodyBgRt.anchorMax = Vector2.one;
            bodyBgRt.offsetMin = bodyBgRt.offsetMax = Vector2.zero;
            var bodyBg = bodyBgRt.gameObject.AddComponent<Image>();
            var tableBgSprite = LoadEventSprite("UI_Table_Bg_Tile.png");
            bodyBg.sprite = tableBgSprite;
            bodyBg.type = Image.Type.Tiled;
            bodyBg.color = tableBgSprite != null ? Color.white : new Color(1f, 1f, 1f, 0.03f);
            bodyBg.raycastTarget = false;
            bodyBgRt.SetAsFirstSibling();

            var warehouseRt = NewRect("WarehouseWindow", bodyRt);
            warehouseRt.anchorMin = Vector2.zero;
            warehouseRt.anchorMax = Vector2.one;
            warehouseRt.offsetMin = warehouseRt.offsetMax = Vector2.zero;
            var warehouse = warehouseRt.gameObject.AddComponent<WarehouseWindowView>();
            warehouseRt.gameObject.SetActive(false);

            var warehouseSo = new SerializedObject(warehouse);
            warehouseSo.FindProperty("_tabNormalSprite").objectReferenceValue =
                LoadEventSprite("UI_Window_TitleBar.png");
            warehouseSo.FindProperty("_tabActiveSprite").objectReferenceValue =
                LoadEventSprite("UI_Btn_Confirm.png");
            warehouseSo.ApplyModifiedPropertiesWithoutUndo();

            var stoveRt = NewRect("StoveWindow", bodyRt);
            stoveRt.anchorMin = Vector2.zero;
            stoveRt.anchorMax = Vector2.one;
            stoveRt.offsetMin = stoveRt.offsetMax = Vector2.zero;
            var stove = stoveRt.gameObject.AddComponent<StoveWindowView>();
            stoveRt.gameObject.SetActive(false);

            view.TitleText = title;
            view.CloseButton = closeBtn;

            var so = new SerializedObject(host);
            so.FindProperty("window").objectReferenceValue = view;
            so.FindProperty("warehouseWindow").objectReferenceValue = warehouse;
            so.FindProperty("stoveWindow").objectReferenceValue = stove;
            so.ApplyModifiedPropertiesWithoutUndo();

            shell.SetActive(false);

            if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
                AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/UI"))
                AssetDatabase.CreateFolder("Assets/Prefabs", "UI");

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            if (prefab != null) Selection.activeObject = prefab;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Sprite LoadEventSprite(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(EventUiTextureFolder + fileName);
        }

        private static Text AddText(RectTransform rt, string text, int size, Color color, TextAnchor anchor)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.raycastTarget = false;
            return t;
        }
    }
}
