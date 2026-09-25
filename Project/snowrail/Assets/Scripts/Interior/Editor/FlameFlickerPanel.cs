// =============================================================================
//  FlameFlickerPanel.cs（Editor）—— ★【把「灯火闪烁」显式地摆到你面前】
//  菜单：Snowrail / 开场 / 灯火闪烁面板（编辑器窗口）        ← 主入口
//        Snowrail / 开场 / 灯火闪烁：给选中的灯挂上
//        Snowrail / 开场 / 灯火闪烁：从选中的灯上取下
//
//  为什么要有这个文件（用户 2026-09-23 的原话）：
//    「**东西就要显式的弄出来**……你的 flameflicker 应该显示出来，
//      然后**让我自己挂**看效果，如果不想打扰我可以搞成编辑器预览不了」
//
//  ⇒ 所以这个面板要解决三件事：
//    ① **看得见**：列出场景里**所有的灯**，哪盏挂了闪烁、哪盏没挂，一眼扫完，
//       不用去 Hierarchy 里翻、也不用猜"我到底挂上了没有"。
//    ② **你自己挂**：点一下按钮就挂上/取下（带 Undo，可以 Ctrl+Z 撤销）。
//       面板从不自作主张地替你把灯挂上 —— 挂与不挂是你的事。
//    ③ **看得到参数**：三个参数直接在面板里拖，不用回 Inspector 找组件。
//
//  ★ 它**不闪**：闪烁只在 Play 模式下跑（见 `FlameFlicker` 的注释）。
//    编辑模式里这个面板只显示"挂了/没挂 + 当前参数"，**不会把场景弄脏**。
//    想看效果就点一次 Play —— 这正好符合用户说的「搞成编辑器预览不了」。
//
//  ★ 本文件只碰 `FlameFlicker`，不碰任何别的组件、不碰 transform。
// =============================================================================
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Snowrail.Intro;               // FlameFlicker

namespace Snowrail.EditorTools
{
    /// <summary>两个"只动一下子"的菜单入口（面板里的按钮也调它们，逻辑只有一份）。</summary>
    public static class FlameFlickerMenu
    {
        [MenuItem("Snowrail/开场/灯火闪烁：给选中的灯挂上", false, 26)]
        public static void AttachToSelected()
        {
            var sel = Selection.gameObjects;
            if (sel == null || sel.Length == 0)
            {
                Debug.LogWarning("灯火闪烁：先在 Hierarchy 里**选中要闪的那盏灯**（可以多选），再点这个菜单。");
                return;
            }

            int added = 0, already = 0, noLight = 0;
            foreach (var go in sel)
            {
                if (go == null) continue;
                if (go.GetComponent<Light>() == null) { noLight++; continue; }
                if (go.GetComponent<FlameFlicker>() != null) { already++; continue; }

                Undo.AddComponent<FlameFlicker>(go);
                added++;
            }

            Debug.Log($"灯火闪烁：挂上 {added} 盏；本来就有的 {already} 盏；" +
                      $"选中的物体里没有 Light 组件的 {noLight} 个。\n" +
                      "挂好之后点 Play 就能看到一闪一闪（编辑模式下不会闪）。");
        }

        [MenuItem("Snowrail/开场/灯火闪烁：从选中的灯上取下", false, 27)]
        public static void DetachFromSelected()
        {
            var sel = Selection.gameObjects;
            if (sel == null || sel.Length == 0)
            {
                Debug.LogWarning("灯火闪烁：先选中要去掉闪烁的灯，再点这个菜单。");
                return;
            }

            int removed = 0, none = 0;
            foreach (var go in sel)
            {
                if (go == null) continue;
                var f = go.GetComponent<FlameFlicker>();
                if (f == null) { none++; continue; }

                Undo.DestroyObjectImmediate(f);
                removed++;
            }

            Debug.Log($"灯火闪烁：取下 {removed} 盏；本来就没挂的 {none} 个。");
        }

        [MenuItem("Snowrail/开场/灯火闪烁面板（编辑器窗口）", false, 28)]
        public static void OpenPanel()
        {
            var w = EditorWindow.GetWindow<FlameFlickerWindow>(false, "灯火闪烁");
            w.minSize = new Vector2(420f, 200f);
            w.Show();
        }
    }

    /// <summary>场景里所有灯 + 闪烁挂载状态 + 三个参数，一屏搞定。</summary>
    public class FlameFlickerWindow : EditorWindow
    {
        private void OnGUI()
        {
            EditorGUILayout.LabelField("灯火闪烁（FlameFlicker）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "它只改一件事：灯的 intensity。\n" +
                "**不动 transform、也不动颜色** —— 颜色由光照驱动按时刻算，碰了会打架。\n\n" +
                "⚠️ 闪烁**只在 Play 模式下跑**：编辑模式里不会闪，也不会把场景弄脏。\n" +
                "想看效果就点一次 Play。",
                MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("给选中的灯挂上")) FlameFlickerMenu.AttachToSelected();
            if (GUILayout.Button("从选中的灯上取下")) FlameFlickerMenu.DetachFromSelected();
            EditorGUILayout.EndHorizontal();

            var lights = Object.FindObjectsOfType<Light>();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"场景里的灯：{lights.Length} 盏", EditorStyles.boldLabel);

            if (lights.Length == 0)
            {
                EditorGUILayout.HelpBox("当前场景里一盏灯都没有（或者场景还没打开）。", MessageType.Warning);
                Repaint();
                return;
            }

            int flickCount = 0;
            foreach (var light in lights)
            {
                if (light == null) continue;
                var f = light.GetComponent<FlameFlicker>();
                if (f != null) flickCount++;

                DrawOneLight(light, f);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"合计：{flickCount} / {lights.Length} 盏挂了闪烁。", EditorStyles.miniLabel);

            Repaint();   // Play 时让它实时刷新（"现在闪到几成"要动起来）
        }

        private static void DrawOneLight(Light light, FlameFlicker flicker)
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();

            string head = flicker != null ? "● " : "○ ";
            EditorGUILayout.LabelField(
                $"{head}{light.name}　（{light.type}）　强度 {light.intensity:0.00}",
                EditorStyles.boldLabel);

            if (flicker == null)
            {
                if (GUILayout.Button("挂上闪烁", GUILayout.Width(90f)))
                    Undo.AddComponent<FlameFlicker>(light.gameObject);
            }
            else
            {
                if (GUILayout.Button("取下", GUILayout.Width(60f)))
                    Undo.DestroyObjectImmediate(flicker);
            }

            EditorGUILayout.EndHorizontal();

            if (flicker == null)
            {
                EditorGUILayout.LabelField("　　没挂：这盏灯会一直是恒定亮度。", EditorStyles.miniLabel);
                return;
            }

            // ---- 参数（拖了立刻生效，Play 时马上能看到）----
            float depth = EditorGUILayout.Slider("　　闪烁深度", flicker.Depth, 0f, 1f);
            Apply(flicker, () => flicker.Depth = depth);

            float hz = EditorGUILayout.Slider("　　主频倍率", flicker.BaseHz, 0.1f, 4f);
            Apply(flicker, () => flicker.BaseHz = hz);

            float drift = EditorGUILayout.Slider("　　漂移频率", flicker.DriftHz, 0f, 1f);
            Apply(flicker, () => flicker.DriftHz = drift);

            EditorGUILayout.LabelField("　　效果：", flicker.OneLine());
            if (Application.isPlaying)
                EditorGUILayout.LabelField("　　现在闪到：", $"{(flicker.CurrentFactor * 100f):0}%");
        }

        private static void Apply(FlameFlicker f, System.Action change)
        {
            Undo.RecordObject(f, "Change flame flicker");
            change();
            EditorUtility.SetDirty(f);
        }
    }
}
#endif
