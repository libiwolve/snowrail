// =============================================================================
//  SandboxDeadButtonCleaner.cs —— 删掉 SandboxMap 里旧画布上的死按钮
//  归属：UI/Editor。
//
//  用法：Tools/Snowrail/UI/删除 SandboxMap 的死按钮（Canvas/start、stop）
//
//  背景：SandboxMap 里那个 ConstantPixelSize 的旧 `Canvas` 上还留着 `start` / `stop`
//        两个 Image+Button。SandboxSceneInstaller 装场景时已经把它们 SetActive(false)
//        并清空 persistent onClick，所以它们既不显示也不生效，只是让人误以为有用。
//
//  安全性：SandboxSceneEntry 对这两个按钮的引用是 null-safe 的
//        （`Find(...)?.GetComponent<Button>()` / `if(startButton)`），删掉不会空引用；
//        以后再跑 SandboxSceneInstaller 也只是拿到 null。
//
//  只删 `start` 和 `stop`——`Canvas/disembark` 仍在用（SandboxSceneEntry.disembarkButton），不动。
// =============================================================================
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowrail.UI.EditorTools
{
    public static class SandboxDeadButtonCleaner
    {
        private const string ScenePath = "Assets/Scenes/SandboxMap.unity";
        private const string CanvasName = "Canvas";
        private static readonly string[] DeadButtons = { "start", "stop" };

        [MenuItem("Tools/Snowrail/UI/删除 SandboxMap 的死按钮（Canvas/start、stop）")]
        public static void Run()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            try
            {
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    Debug.LogError("[Sandbox] 打不开 " + ScenePath);
                    return;
                }

                var canvas = scene.GetRootGameObjects().FirstOrDefault(r => r.name == CanvasName);
                if (canvas == null)
                {
                    Debug.LogError($"[Sandbox] 场景根节点里找不到 {CanvasName}。");
                    return;
                }

                int removed = 0;
                foreach (string name in DeadButtons)
                {
                    var target = canvas.transform.Find(name);
                    while (target != null)
                    {
                        Object.DestroyImmediate(target.gameObject);
                        removed++;
                        target = canvas.transform.Find(name);
                    }
                }

                if (removed > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log($"[Sandbox] 已删除 {removed} 个死按钮节点；{CanvasName} 下还剩：" +
                              string.Join("、", canvas.transform.Cast<Transform>().Select(t => t.name)));
                }
                else
                {
                    Debug.Log("[Sandbox] 没有找到 start / stop，可能已经删过了。");
                }
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
