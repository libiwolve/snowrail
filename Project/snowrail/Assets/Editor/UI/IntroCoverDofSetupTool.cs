// =============================================================================
//  IntroCoverDofSetupTool.cs —— 给开场两块封面加「是否参与景深」开关
//  归属：UI/Editor。
//
//  用法：Tools/Snowrail/UI/布置封面景深开关（Title + Info）
//
//  做两件事，幂等：
//    ① 把第 31 号用户层命名为 CoverSharp（IntroCoverDofControl.SharpLayer）
//    ② 在 intro-cabin 的 Title 与 Info 上挂 IntroCoverDofControl（默认参与景深）
//
//  之后在 Inspector 里勾/取消「Participate In Dof」即可**逐块**切换，
//  改动在 Play 时生效（运行时才建叠层相机，不往场景里塞东西）。
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Intro;

namespace Snowrail.UI.EditorTools
{
    public static class IntroCoverDofSetupTool
    {
        private const string ScenePath = "Assets/Scenes/intro-cabin.unity";
        private const int SharpLayer = IntroCoverDofControl.SharpLayer;
        private const string LayerName = "CoverSharp";
        private static readonly string[] Targets = { "Title", "Info" };

        [MenuItem("Tools/Snowrail/UI/布置封面景深开关（Title + Info）")]
        public static void Run()
        {
            NameSharpLayer();
            int attached = AttachToScene();
            AssetDatabase.SaveAssets();
            Debug.Log($"[封面景深] 层 {SharpLayer} = {LayerName}；挂了 {attached} 个开关（Inspector 里逐块勾选，Play 生效）。");
        }

        /// <summary>在第 31 号用户层写上名字，方便在 Layer 下拉里认出来。</summary>
        private static void NameSharpLayer()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("[封面景深] 读不到 TagManager，层名可能没写进去（按层号 31 仍然可用）。");
                return;
            }

            var so = new SerializedObject(assets[0]);
            var layers = so.FindProperty("layers");
            if (layers == null || layers.arraySize <= SharpLayer)
            {
                Debug.LogWarning("[封面景深] layers 数组异常，跳过命名。");
                return;
            }

            var slot = layers.GetArrayElementAtIndex(SharpLayer);
            if (slot.stringValue != LayerName)
            {
                slot.stringValue = LayerName;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static int AttachToScene()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            int attached = 0;
            try
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (System.Array.IndexOf(Targets, t.name) < 0) continue;
                        if (t.GetComponent<MeshRenderer>() == null) continue;
                        if (t.GetComponent<IntroCoverDofControl>() != null) continue;

                        t.gameObject.AddComponent<IntroCoverDofControl>();
                        attached++;
                        Debug.Log($"[封面景深] 已给 {t.name} 挂上开关。");
                    }
                }

                if (attached > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            return attached;
        }
    }
}
