// =============================================================================
//  TrainControlPrefabTool.cs —— 把 TrainControl 接进 SandboxMap（只做接线）
//  归属：UI/Editor。
//
//  结构本身由 TrainControlBuilder 生成（静态层级，可拖）。
//  本工具只负责两件事，幂等：
//    ① 从共用 UiRoot.prefab 里删掉可能残留的 TrainControl（它只属于沙盘）；
//    ② 在 SandboxMap.unity 里确保有一个 TrainControl 实例（挂在 UiRoot 根画布下）。
//
//  ⚠️ UiRoot 是所有场景共用的，火车操控只属于沙盘，绝不能放进去。
// =============================================================================
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowrail.UI.EditorTools
{
    public static class TrainControlPrefabTool
    {
        private const string UiRootPath = "Assets/Prefabs/UI/UiRoot.prefab";
        private const string SandboxScenePath = "Assets/Scenes/SandboxMap.unity";
        private const string ModulePath = "Assets/Prefabs/UI/Modules/TrainControl.prefab";
        private const string ModuleName = "TrainControl";

        [MenuItem("Tools/Snowrail/UI/把 TrainControl 接进 SandboxMap")]
        public static void Run()
        {
            if (!System.IO.File.Exists(ModulePath))
            {
                Debug.LogError("[TrainControl] 还没有 " + ModulePath + "，先跑「生成 TrainControl 静态层级」。");
                return;
            }

            var module = AssetDatabase.LoadAssetAtPath<GameObject>(ModulePath);
            if (module == null)
            {
                Debug.LogError("[TrainControl] 载入 prefab 失败。");
                return;
            }

            int removed = RemoveFromUiRoot();
            int added = AddToSandboxScene(module);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[TrainControl] 完成：从 UiRoot 移除 {removed} 处；SandboxMap {(added > 0 ? "已接入" : "已有实例，跳过")}。");
        }

        private static int RemoveFromUiRoot()
        {
            if (!System.IO.File.Exists(UiRootPath)) return 0;

            var root = PrefabUtility.LoadPrefabContents(UiRootPath);
            if (root == null) return 0;

            int removed = 0;
            try
            {
                var existing = root.transform.Find(ModuleName);
                while (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                    removed++;
                    existing = root.transform.Find(ModuleName);
                }
            }
            finally
            {
                if (removed > 0) PrefabUtility.SaveAsPrefabAsset(root, UiRootPath);
                PrefabUtility.UnloadPrefabContents(root);
            }
            return removed;
        }

        private static int AddToSandboxScene(GameObject module)
        {
            var scene = SceneManager.GetSceneByPath(SandboxScenePath);
            bool openedHere = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            int added = 0;
            try
            {
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    Debug.LogError("[TrainControl] 打不开 " + SandboxScenePath);
                    return 0;
                }

                var parent = FindRootCanvas(scene);
                if (parent == null)
                {
                    Debug.LogError("[TrainControl] SandboxMap 里没找到根 Canvas（UiRoot 是否被禁用？）。");
                    return 0;
                }

                if (parent.Find(ModuleName) != null)
                {
                    Debug.Log("[TrainControl] SandboxMap 里已有 TrainControl，跳过。");
                    return 0;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(module, parent);
                instance.name = ModuleName;

                var rt = (RectTransform)instance.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
                added = 1;

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            return added;
        }

        /// <summary>SandboxMap 里 UiRoot 的根 Canvas（用 CardDragLayer 定位，避开旧的 ConstantPixelSize Canvas）。</summary>
        private static RectTransform FindRootCanvas(Scene scene)
        {
            foreach (var layer in Object.FindObjectsOfType<CardDragLayer>(true))
            {
                if (layer.gameObject.scene != scene) continue;
                var canvas = layer.GetComponentInParent<Canvas>();
                if (canvas != null && canvas.isRootCanvas) return (RectTransform)canvas.transform;
            }

            foreach (var canvas in Object.FindObjectsOfType<Canvas>(true))
            {
                if (canvas.gameObject.scene != scene) continue;
                if (!canvas.isRootCanvas) continue;
                if (canvas.gameObject.name == "UiRoot") return (RectTransform)canvas.transform;
            }

            return null;
        }

    }
}
