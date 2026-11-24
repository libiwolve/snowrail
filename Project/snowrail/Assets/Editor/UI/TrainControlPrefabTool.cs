// =============================================================================
//  TrainControlPrefabTool.cs —— 生成「火车操控」模块，并**只**接进 SandboxMap 场景
//  归属：UI/Editor。
//
//  用法：Tools/Snowrail/UI/生成火车操控模块（只接 SandboxMap）
//
//  三件事，幂等：
//    ① 生成 Assets/Prefabs/UI/Modules/TrainControl.prefab（根节点铺满 + TrainControlView 接线）
//    ② 从共用 UiRoot.prefab 里删掉可能残留的 TrainControl
//       —— UiRoot 是所有场景共用的，火车操控只属于沙盘，绝不能放进去
//    ③ 把模块实例加进 SandboxMap.unity，挂在场景里 UiRoot 的根 Canvas 下（铺满）
//
//  ⚠️ 挂进 Canvas 时锚点必须 (0,0)-(1,1)、sizeDelta 0 —— 不要再出现 0×0
//     （EventUI / InteractWindowUI 就是这么把牌桌窗口顶出屏幕的，见 a403a518）。
// =============================================================================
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

        private const string IconDir = "Assets/Textures/UI/Sandbox/";
        private const string EventDir = "Assets/Textures/UI/EventUI/";

        [MenuItem("Tools/Snowrail/UI/生成火车操控模块（只接 SandboxMap）")]
        public static void Run()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && (stage.assetPath == UiRootPath || stage.assetPath == ModulePath))
            {
                Debug.LogError("[TrainControl] 请先关掉 UiRoot / TrainControl 的 Prefab Mode 再跑。");
                return;
            }

            var module = BuildModulePrefab();
            if (module == null) return;

            int removed = RemoveFromUiRoot();
            int added = AddToSandboxScene(module);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[TrainControl] 完成：模块已生成；从 UiRoot 移除 {removed} 处；接入 SandboxMap {(added > 0 ? "成功" : "已存在/未接入")}。");
        }

        // ------------------------------------------------------------------ ① 预制体

        private static GameObject BuildModulePrefab()
        {
            var go = new GameObject(ModuleName, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;

            var view = go.AddComponent<TrainControlView>();
            view.LeverTrack = LoadSprite(IconDir + "UI_Sandbox_LeverTrack.png");
            view.LeverKnob = LoadSprite(IconDir + "UI_Sandbox_LeverKnob.png");
            view.DirStraight = LoadSprite(IconDir + "UI_Sandbox_Dir_Straight.png");
            view.DirLeft = LoadSprite(IconDir + "UI_Sandbox_Dir_Left.png");
            view.DirRight = LoadSprite(IconDir + "UI_Sandbox_Dir_Right.png");
            view.Junction = LoadSprite(IconDir + "UI_Sandbox_Junction.png");
            view.Unknown = LoadSprite(IconDir + "UI_Sandbox_Unknown.png");
            view.Broken = LoadSprite(IconDir + "UI_Sandbox_Broken.png");
            view.PanelBg = LoadSprite(EventDir + "UI_Window_Base.png");
            view.OptionBg = LoadSprite(EventDir + "UI_Btn_Confirm.png");

            var dir = System.IO.Path.GetDirectoryName(ModulePath);
            if (!AssetDatabase.IsValidFolder(dir))
            {
                Debug.LogError("[TrainControl] 目录不存在：" + dir);
                Object.DestroyImmediate(go);
                return null;
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, ModulePath);
            Object.DestroyImmediate(go);
            if (prefab == null) { Debug.LogError("[TrainControl] 保存预制体失败。"); return null; }
            return prefab;
        }

        // ------------------------------------------------------------------ ② 从 UiRoot 清掉

        private static int RemoveFromUiRoot()
        {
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

            if (removed > 0) Debug.Log($"[TrainControl] 已从共用 UiRoot 移除 {removed} 处（它只该在沙盘）。");
            return removed;
        }

        // ------------------------------------------------------------------ ③ 加进 SandboxMap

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

        /// <summary>
        /// 场景里 UiRoot 的根 Canvas（挂模块的父节点）。
        /// <para>
        /// ⚠️ 不能直接取「第一个根 Canvas」：SandboxMap 里还有一个旧的 ConstantPixelSize Canvas
        /// （start/stop/disembark 三个按钮），挂到它下面会按像素缩放、整个模块尺寸全错。
        /// 所以优先用只存在于 UiRoot 里的 <see cref="CardDragLayer"/> 定位 Canvas。
        /// </para>
        /// </summary>
        private static RectTransform FindRootCanvas(Scene scene)
        {
            foreach (var layer in Object.FindObjectsOfType<CardDragLayer>(true))
            {
                if (layer.gameObject.scene != scene) continue;
                var canvas = layer.GetComponentInParent<Canvas>();
                if (canvas != null && canvas.isRootCanvas) return (RectTransform)canvas.transform;
            }

            // 退路：名字就是 UiRoot 的根 Canvas
            foreach (var canvas in Object.FindObjectsOfType<Canvas>(true))
            {
                if (canvas.gameObject.scene != scene) continue;
                if (!canvas.isRootCanvas) continue;
                if (canvas.gameObject.name == "UiRoot") return (RectTransform)canvas.transform;
            }

            return null;
        }

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogWarning("[TrainControl] 载入失败：" + path);
            return sprite;
        }
    }
}
