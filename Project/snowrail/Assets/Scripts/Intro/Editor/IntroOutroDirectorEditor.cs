#if UNITY_EDITOR
// =============================================================================
//  IntroOutroDirectorEditor.cs —— 转场导演的 Inspector 面板
//  归属：Assets/Scripts/Intro/Editor/（编辑器专用，运行时不参与）
//
//  为什么加它（用户 2026-10-08 原话）：
//    「现在有了这个timeline之后我一点play我原本那个视角没了？
//      我需要怎么让他手动去触发，在inspector设置一个按钮？」
//  ⇒ ① ▶ 演一遍（只在 Play 模式可用）
//     ② 打印时间表 / 自检        —— 一行读数 + 时间表校验
//     ③ 自动填场景引用          —— 省掉 6 次拖拽（只填空着的，不覆盖手填的）
//     ④ 关掉这条 Timeline 的「编辑期预览」 —— 编辑器里拖播放头不再摆弄场景相机
//
//  ★ 这一整套都不改运行时代码的行为：按钮只是调用 IntroOutroDirector 上已有的公开口。
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using Snowrail.Intro;

namespace Snowrail.Intro.EditorTools
{
    [CustomEditor(typeof(IntroOutroDirector))]
    public class IntroOutroDirectorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            IntroOutroDirector d = target as IntroOutroDirector;
            if (d == null) { DrawDefaultInspector(); return; }

            EditorGUILayout.LabelField("转场 · 下车探险", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(d.OneLine(), MessageType.None);

            // ---- ① 演一遍（只在 Play 模式有用）----
            EditorGUI.BeginDisabledGroup(!Application.isPlaying);
            if (GUILayout.Button("▶  现 在 演 一 遍", GUILayout.Height(30f))) d.Play();
            EditorGUI.EndDisabledGroup();
            if (!Application.isPlaying)
                EditorGUILayout.HelpBox("这颗按钮只在 Play 模式下有效。编辑模式想看运镜：用 CameraMoveDriver 上的「Progress」滑块或「跳到起点 / 终点」。", MessageType.Info);

            // ---- ② ③ 诊断与接线 ----
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("打印时间表 / 自检")) d.LogPlanStatus();
            if (GUILayout.Button("自动填场景引用"))
            {
                Undo.RecordObject(d, "自动填转场引用");
                d.AutoWireFromScene();
            }
            EditorGUILayout.EndHorizontal();

            // ---- ④ 编辑期预览开关 ----
            PlayableDirector pd = d.GetComponent<PlayableDirector>();
            PlayableAsset asset = (pd != null) ? pd.playableAsset : null;
            EditorGUI.BeginDisabledGroup(asset == null);
            if (GUILayout.Button("关掉这条 Timeline 的「编辑期预览」")) DisableScenePreview(asset);
            EditorGUI.EndDisabledGroup();
            if (asset == null)
                EditorGUILayout.HelpBox("这个物体上还没有 PlayableDirector，或者它没绑 Timeline 资产。", MessageType.Info);
            else
                EditorGUILayout.HelpBox("关掉之后：在编辑器里拖播放头不会再把场景里的相机摆走。\n要临时验转场：把 Timeline 窗口里相机轨的 M（Mute）取消，或者干脆按 Play。", MessageType.Info);

            // ---- ⑤ 门外暴风雪用哪两套粒子（2026-10-09 用户：「导演里面用这个就行了」）----
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("门外暴风雪（用场景里现成的那两套）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "把场景里现成的两套粒子拖进下面的两个槽位：\n"
                + "   · 「雪片（场景对象）」← Right_Windows_Snow\n"
                + "   · 「雾片 / WindMist（场景对象）」← WindMist_风吹雪右（你自己复制的那份）\n"
                + "接好之后导演**不再运行时现造**，只负责开演时把它们的发射率平滑升到 _boost 倍（默认 3）。\n"
                + "★ 这两套是开场就在跑的环境雪 ⇒ 导演**不会**把它们归零，只放大；没接线时才退回运行时现造（Console 会提醒）。",
                MessageType.Info);

            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        /// <summary>把 Timeline 资产的 m_EditorSettings.m_ScenePreview 置 0（= 编辑期不预览）。</summary>
        private static void DisableScenePreview(PlayableAsset asset)
        {
            if (asset == null) return;
            SerializedObject so = new SerializedObject(asset);
            SerializedProperty p = so.FindProperty("m_EditorSettings.m_ScenePreview");
            if (p == null)
            {
                Debug.LogWarning("[转场] 这条 Timeline 资产里没有 m_EditorSettings.m_ScenePreview（版本不同）。改用手动办法：Timeline 窗口工具栏的 Preview 开关，或把相机轨 Mute 掉。");
                return;
            }
            p.boolValue = false;
            so.ApplyModifiedProperties();
            Debug.Log("[转场] 已关掉「编辑期预览」：以后再拖播放头，场景里的相机不会跟着动。");
        }
    }
}
#endif
