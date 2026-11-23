#if UNITY_EDITOR
using Snowrail.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.EditorTools
{
    /// <summary>
    /// 检查/补齐上车按钮与通用提示窗的 prefab 引用。
    /// 菜单：Snowrail/探险/检查上车 UI
    ///       Snowrail/探险/补齐上车 UI
    /// </summary>
    public static class ExpeditionBoardingSetupTool
    {
        private const string ButtonPrefabPath = "Assets/Prefabs/UI/Modules/SceneSwitchButton.prefab";
        private const string PromptPrefabPath = "Assets/Prefabs/UI/UiPromptWindow.prefab";
        private const string UiRootPrefabPath = "Assets/Prefabs/UI/UiRoot.prefab";

        [MenuItem("Snowrail/探险/检查上车 UI")]
        public static void Validate()
        {
            bool ok = true;

            var buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath);
            if (buttonPrefab == null)
            {
                Debug.LogError("[上车UI] 找不到 " + ButtonPrefabPath);
                ok = false;
            }
            else
            {
                if (buttonPrefab.GetComponent<ExpeditionBoardButtonView>() == null)
                {
                    Debug.LogError("[上车UI] SceneSwitchButton 上没有 ExpeditionBoardButtonView。");
                    ok = false;
                }

                if (buttonPrefab.GetComponent<SceneSwitchButtonView>() != null)
                {
                    Debug.LogError("[上车UI] SceneSwitchButton 上还挂着旧的 SceneSwitchButtonView。");
                    ok = false;
                }

                if (buttonPrefab.GetComponent<Button>() == null)
                {
                    Debug.LogError("[上车UI] SceneSwitchButton 上没有 Button。");
                    ok = false;
                }

                var label = buttonPrefab.GetComponentInChildren<TMP_Text>(true);
                if (label != null && label.text != "上车")
                    Debug.LogWarning("[上车UI] 按钮文字不是“上车”：当前为「" + label.text + "」。");
            }

            var promptPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PromptPrefabPath);
            if (promptPrefab == null)
            {
                Debug.LogError("[上车UI] 找不到 " + PromptPrefabPath);
                ok = false;
            }
            else
            {
                var view = promptPrefab.GetComponent<UiPromptWindowView>();
                if (view == null)
                {
                    Debug.LogError("[上车UI] UiPromptWindow 上没有 UiPromptWindowView。");
                    ok = false;
                }
                else
                {
                    ok &= HasReference(view, "_panel", "提示窗 _panel");
                    ok &= HasReference(view, "_title", "提示窗 _title");
                    ok &= HasReference(view, "_message", "提示窗 _message");
                    ok &= HasReference(view, "_close", "提示窗 _close");
                }
            }

            var uiRoot = AssetDatabase.LoadAssetAtPath<GameObject>(UiRootPrefabPath);
            if (uiRoot == null)
            {
                Debug.LogError("[上车UI] 找不到 " + UiRootPrefabPath);
                ok = false;
            }
            else if (FindChild(uiRoot.transform, "UiPromptWindow") == null)
            {
                Debug.LogError("[上车UI] UiRoot 下没有 UiPromptWindow 实例。");
                ok = false;
            }

            Debug.Log(ok
                ? "[上车UI] 检查通过：按钮、提示窗、UiRoot 引用都在。"
                : "[上车UI] 检查发现问题，详见上方日志。");
        }

        [MenuItem("Snowrail/探险/补齐上车 UI")]
        public static void Repair()
        {
            EnsureButtonPrefab();
            EnsurePromptPrefab();
            EnsureUiRootPrompt();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[上车UI] 已补齐按钮/提示窗/UiRoot 引用。请再执行一次“检查上车 UI”。");
        }

        private static void EnsureButtonPrefab()
        {
            var contents = PrefabUtility.LoadPrefabContents(ButtonPrefabPath);
            if (contents == null)
            {
                Debug.LogError("[上车UI] 无法加载 " + ButtonPrefabPath);
                return;
            }

            var old = contents.GetComponent<SceneSwitchButtonView>();
            if (old != null) Object.DestroyImmediate(old, true);

            var view = contents.GetComponent<ExpeditionBoardButtonView>();
            if (view == null) view = contents.AddComponent<ExpeditionBoardButtonView>();

            var button = contents.GetComponent<Button>();
            var group = contents.GetComponent<CanvasGroup>();
            if (group == null) group = contents.AddComponent<CanvasGroup>();

            var so = new SerializedObject(view);
            so.FindProperty("_button").objectReferenceValue = button;
            so.FindProperty("_group").objectReferenceValue = group;
            so.ApplyModifiedPropertiesWithoutUndo();

            var label = contents.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "上车";

            PrefabUtility.SaveAsPrefabAsset(contents, ButtonPrefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static void EnsurePromptPrefab()
        {
            var contents = PrefabUtility.LoadPrefabContents(PromptPrefabPath);
            if (contents == null)
            {
                Debug.LogError("[上车UI] 无法加载 " + PromptPrefabPath);
                return;
            }

            var view = contents.GetComponent<UiPromptWindowView>();
            if (view == null) view = contents.AddComponent<UiPromptWindowView>();

            var panel = FindChild(contents.transform, "Panel");
            var title = FindChild(contents.transform, "Title");
            var message = FindChild(contents.transform, "Message");
            var close = FindChild(contents.transform, "Btn_Close");

            var so = new SerializedObject(view);
            so.FindProperty("_panel").objectReferenceValue = panel != null ? panel.gameObject : null;
            so.FindProperty("_title").objectReferenceValue = title != null ? title.GetComponent<Text>() : null;
            so.FindProperty("_message").objectReferenceValue = message != null ? message.GetComponent<Text>() : null;
            so.FindProperty("_close").objectReferenceValue = close != null ? close.GetComponent<Button>() : null;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PromptPrefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static void EnsureUiRootPrompt()
        {
            var uiRoot = AssetDatabase.LoadAssetAtPath<GameObject>(UiRootPrefabPath);
            var prompt = AssetDatabase.LoadAssetAtPath<GameObject>(PromptPrefabPath);
            if (uiRoot == null || prompt == null)
            {
                Debug.LogError("[上车UI] UiRoot 或 UiPromptWindow 预制体缺失。");
                return;
            }

            var contents = PrefabUtility.LoadPrefabContents(UiRootPrefabPath);
            if (FindChild(contents.transform, "UiPromptWindow") != null)
            {
                PrefabUtility.UnloadPrefabContents(contents);
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prompt);
            instance.name = "UiPromptWindow";
            instance.transform.SetParent(contents.transform, false);
            instance.transform.SetAsLastSibling();

            PrefabUtility.SaveAsPrefabAsset(contents, UiRootPrefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static bool HasReference(Object target, string propertyName, string label)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError("[上车UI] 找不到序列化字段 " + propertyName);
                return false;
            }
            if (property.objectReferenceValue == null)
            {
                Debug.LogError("[上车UI] " + label + " 未赋值。");
                return false;
            }
            return true;
        }

        private static Transform FindChild(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChild(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
