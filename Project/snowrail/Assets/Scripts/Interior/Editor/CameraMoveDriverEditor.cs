// =============================================================================
//  CameraMoveDriverEditor.cs（Editor）—— ★【运镜的按钮 + 轨迹可视化】
//  归属：Scripts/Interior/Editor/
//
//  用户 2026-09-23：
//    「你在 inspector 里加一个按钮，让我在 play 模式下点一下按钮就可以触发运镜事件」
//    「能不能可视化运动轨迹曲线，这样我可以用手柄调」
//
//  ---------------------------------------------------------------------------
//  本脚本做两件事：
//    ① **Inspector**：默认字段照旧 + 一排按钮
//         · 「▶ 播放运镜」（**只在 Play 可用**，他点名要的那颗）
//         · 「跳到起点 / 跳到终点」+ 编辑模式也能拖的「进度」滑块（预览用）
//         · 「抓当前姿态为起点 / 终点」（摆好相机一键回填，不用改代码）
//    ② **Scene 视图**：把整条轨迹画出来（48 段折线），并画出
//         · 起点 / 终点（三个正交的圈 = 一眼能认出的"端点"）
//         · **两个贝塞尔手柄**：一根线 + 一个**可用鼠标拖的方块**
//           —— 拖动它就是改那个手柄的长度（沿该端朝向投影回 0~1 的比例）
//
//  ⚠️ 两个 API 细节（都对着 Unity 自带的 `UnityEditor.xml` 核过）：
//    · `OnInspectorGUI` 基类里有 ⇒ **必须写 `override`**
//    · `OnSceneGUI` 基类里**没有**（`M:UnityEditor.Editor.OnSceneGUI` 查不到）⇒
//      它是"魔术方法"，写 `void OnSceneGUI()` 且**不能加 override**
//    · 画端点用 `Handles.DrawWireDisc` 而不是 `SphereHandleCap` ——
//      后者要 `EventType` 参数，能少一个依赖就少一个
// =============================================================================
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Snowrail.Intro;

namespace Snowrail.EditorTools
{
    [CustomEditor(typeof(CameraMoveDriver))]
    // ⚠️ 基类必须写全名 `UnityEditor.Editor`（2026-09-29 修 CS0118）：
    //    `Assets/Editor/HandCardSystemChecks.cs` 声明了 `namespace Snowrail.Editor`，
    //    本文件在 `Snowrail.EditorTools` —— C# 名字查找从内往外走到 `Snowrail` 时
    //    会**先撞上「命名空间 Editor」**，裸写的 `Editor` 就被当成命名空间 ⇒ CS0118。
    //    ⚠️ 这条对**所有 `Snowrail.*` 下的编辑器脚本**都成立：用到 `Editor` 类型一律写全名。
    public class CameraMoveDriverEditor : UnityEditor.Editor
    {
        private const int PathSamples = 48;
        private static readonly Vector3[] Path = new Vector3[PathSamples];

        public override void OnInspectorGUI()
        {
            var d = (CameraMoveDriver)target;
            if (d == null) return;

            EditorGUILayout.LabelField("开场运镜", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(d.OneLine(), MessageType.None);

            // -------- ★ 他要的那颗按钮 --------
            EditorGUI.BeginDisabledGroup(!Application.isPlaying);
            if (GUILayout.Button("▶  播 放 运 镜", GUILayout.Height(32f)))
            {
                d.Play();
                Debug.Log("[运镜] 手动触发：从起点播一次。");
            }
            EditorGUI.EndDisabledGroup();
            if (!Application.isPlaying)
                EditorGUILayout.HelpBox(
                    "这颗按钮只在 **Play 模式**下可用。\n" +
                    "编辑模式想看运镜：拖下面这个「进度」滑块（场景视图里能同时看到轨迹）。",
                    MessageType.Info);

            // -------- 编辑模式预览 --------
            // ⚠️ 这里**故意不再放一个进度滑块**：下面 `DrawDefaultInspector()` 里的
            //    「Progress」字段本身就是 `[Range(0,1)]` 滑块，而且 `OnValidate()` 会立刻生效。
            //    同一个值给两个滑块只会让人不知道该拖哪个。
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("预览（编辑模式）", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("　拖下面的「Progress」滑块 → 场景视图里镜头沿线移动，" +
                                       "同时能看到它在这条轨迹的哪一段。");

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("跳到起点"))
            {
                Undo.RecordObject(d, "Camera move to start");
                d.Progress = 0f;
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("跳到终点"))
            {
                Undo.RecordObject(d, "Camera move to end");
                d.Progress = 1f;
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndHorizontal();

            // -------- 改构图：抓姿态 --------
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("改构图（先把相机摆好，再点）", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("抓当前姿态为【起点】"))
            {
                Undo.RecordObject(d, "Capture camera move start");
                d.CaptureStartFromCamera();
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("抓当前姿态为【终点】"))
            {
                Undo.RecordObject(d, "Capture camera move end");
                d.CaptureEndFromCamera();
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            DrawDefaultInspector();     // 原样保留所有字段（含两个手柄滑块、时长、缓动）
        }

        /// <summary>★ 在 Scene 视图里画轨迹 + 两个可拖的手柄。</summary>
        void OnSceneGUI()
        {
            var d = (CameraMoveDriver)target;
            if (d == null || !d.isActiveAndEnabled) return;

            d.SampleWorldPath(Path);

            // 轨迹线
            Handles.color = new Color(0.35f, 0.8f, 1f, 0.95f);
            Handles.DrawAAPolyLine(Path);
            Handles.DrawLine(Path[PathSamples - 2], Path[PathSamples - 1]);

            // 起点 / 终点：三个正交圈（比球更好认，而且不需要 EventType）
            DrawRing(d.StartWorld, 0.10f, new Color(0.4f, 1f, 0.5f, 0.9f));
            DrawRing(d.EndWorld, 0.10f, new Color(1f, 0.75f, 0.3f, 0.9f));
            Handles.Label(d.StartWorld + Vector3.up * 0.16f, "起点");
            Handles.Label(d.EndWorld + Vector3.up * 0.16f, "终点");

            // 当前进度所在的位置（一眼看出"现在在哪一段"）
            int idx = Mathf.Clamp(Mathf.RoundToInt(d.Progress * (PathSamples - 1)), 0, PathSamples - 1);
            DrawRing(Path[idx], 0.055f, Color.white);

            // -------- 两个贝塞尔手柄（可拖）--------
            //  用 `dragged` 自己记一下有没有拖过；不去用 `GUI.changed`
            //  （那是 `UnityEngine.GUI` 的成员，能少一个依赖就少一个）
            bool dragged = false;

            DrawHandle(d.StartWorld, d.StartControlWorld, new Color(0.4f, 1f, 0.5f, 0.85f), "起点手柄");
            var newStart = Handles.PositionHandle(d.StartControlWorld, Quaternion.identity);
            if ((newStart - d.StartControlWorld).sqrMagnitude > 1e-8f)
            {
                Undo.RecordObject(d, "Drag start handle");
                d.DragStartHandleTo(newStart);
                dragged = true;
            }

            DrawHandle(d.EndWorld, d.EndControlWorld, new Color(1f, 0.75f, 0.3f, 0.85f), "终点手柄");
            var newEnd = Handles.PositionHandle(d.EndControlWorld, Quaternion.identity);
            if ((newEnd - d.EndControlWorld).sqrMagnitude > 1e-8f)
            {
                Undo.RecordObject(d, "Drag end handle");
                d.DragEndHandleTo(newEnd);
                dragged = true;
            }

            if (dragged) Repaint();     // 手柄被拖过 ⇒ 刷新 Inspector 上的滑块数字
        }

        // ---------------------------------------------------------------------

        private static void DrawRing(Vector3 center, float radius, Color color)
        {
            Handles.color = color;
            Handles.DrawWireDisc(center, Vector3.up, radius);
            Handles.DrawWireDisc(center, Vector3.right, radius);
            Handles.DrawWireDisc(center, Vector3.forward, radius);
        }

        private static void DrawHandle(Vector3 origin, Vector3 control, Color color, string label)
        {
            Handles.color = color;
            Handles.DrawLine(origin, control);
            Handles.Label(control + Vector3.up * 0.14f, label);
        }
    }
}
#endif
