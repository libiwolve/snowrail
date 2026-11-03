// =============================================================================
//  IntroCabinDisembarkBuilder.cs —— 给 intro-cabin 一次性接线「下车探险」按钮
//  归属：Scripts/Intro/Editor/（Unity 按文件夹约定自动归入 Editor 程序集）
//
//  它干三件事，然后保存场景：
//    ① 把 `[转场]` 上 `IntroOutroDirector` 的 `_nextSceneId` 设成 `GameSceneId.Exploration`
//       ★ 为什么必须在这里设：场景里残留的是**旧字段** `_nextSceneName`（早已改名成 `_nextSceneId`），
//         Unity 读不出旧字段名就静默丢弃 ⇒ `_nextSceneId` 一直回落到代码默认的 `Boot`，
//         表现就是"转场演完停在白屏、不切场景"。用手改 Inspector 也行，这里顺手做掉并写进场景。
//    ② 在「[intro]」上挂 `IntroCabinDisembarkButton`，并把 director / CameraMoveDriver 连好。
//    ③ 保存场景。
//
//  用法：菜单 Tools/Snowrail/给 intro-cabin 加「下车探险」按钮（可重复执行，幂等）。
// =============================================================================
using Snowrail.Core;
using Snowrail.Intro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class IntroCabinDisembarkBuilder
    {
        private const string ScenePath = "Assets/Scenes/intro-cabin.unity";
        private const string HostObjectName = "[intro]";

        [MenuItem("Tools/Snowrail/给 intro-cabin 加「下车探险」按钮")]
        public static void BuildFromMenu() => Build();

        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var director = Object.FindObjectOfType<IntroOutroDirector>();
            if (director == null)
            {
                Debug.LogError($"[下车按钮] {ScenePath} 里找不到 IntroOutroDirector，先确认「[转场]」还在。");
                return;
            }

            // ① 目标场景 = 外出探险
            var directorSo = new SerializedObject(director);
            var nextProp = directorSo.FindProperty("_nextSceneId");
            if (nextProp == null)
            {
                Debug.LogError("[下车按钮] IntroOutroDirector 上找不到 `_nextSceneId` 字段（字段改名了？）。");
                return;
            }
            nextProp.enumValueIndex = (int)GameSceneId.Exploration;
            directorSo.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[下车按钮] IntroOutroDirector._nextSceneId 已设为 {GameSceneId.Exploration}。");

            // ② 挂按钮组件
            var host = GameObject.Find(HostObjectName);
            if (host == null)
            {
                Debug.LogError($"[下车按钮] 场景里找不到物体「{HostObjectName}」。");
                return;
            }

            var button = host.GetComponent<IntroCabinDisembarkButton>();
            if (button == null)
            {
                button = host.AddComponent<IntroCabinDisembarkButton>();
                Debug.Log($"[下车按钮] 已在「{HostObjectName}」上挂 IntroCabinDisembarkButton。");
            }
            else
            {
                Debug.Log($"[下车按钮] 「{HostObjectName}」上已经有 IntroCabinDisembarkButton，只更新接线。");
            }

            var buttonSo = new SerializedObject(button);
            var directorProp = buttonSo.FindProperty("_director");
            if (directorProp != null) directorProp.objectReferenceValue = director;

            var move = Object.FindObjectOfType<CameraMoveDriver>();

            var moveProp = buttonSo.FindProperty("_move");
            if (moveProp != null) moveProp.objectReferenceValue = move;
            buttonSo.ApplyModifiedPropertiesWithoutUndo();

            // ③ 保存
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[下车按钮] 完成：director={director.name}，cameraMove={(move != null ? move.name : "无")}，" +
                      $"目标场景={GameSceneId.Exploration}（GameSceneCatalog → ExpeditionDiorama）。场景已保存。");
        }
    }
}
