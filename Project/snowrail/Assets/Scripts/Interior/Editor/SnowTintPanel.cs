// =============================================================================
//  SnowTintPanel.cs（Editor）—— ★【把「窗外雪的变色」显式地摆到你面前】
//  菜单：Snowrail / 开场 / 窗外雪面板（编辑器窗口）              ← 主入口
//        Snowrail / 开场 / 雪：给选中的粒子挂上随时间变色
//        Snowrail / 开场 / 雪：从选中的粒子上取下随时间变色
//
//  和 `FlameFlickerPanel` 是同一个套路（用户 2026-09-23：「东西就要显式的弄出来」）：
//    ① 列出场景里**所有粒子系统**，哪套挂了/没挂一眼扫完；
//    ② 点一下就挂/取（带 Undo）；
//    ③ 两个参数在面板里直接拖，当场能看。
//
//  ★ 和灯火闪烁的**关键区别**：`SnowTint` **在编辑模式下也生效**
//    （雪的颜色是判断画面时要看的），所以这个面板拖滑杆时，
//    粒子系统 Inspector 里的 `Start Color` 色块会**立刻跟着变** —— 那就是它的读数。
//
//  ★ 本文件只碰 `SnowTint` / `ParticleSystem`，不碰别的组件。
// =============================================================================
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Snowrail.Intro;               // SnowTint / IntroLightingProfile / IntroLightingDriver

namespace Snowrail.EditorTools
{
    /// <summary>两个"只动一下子"的菜单入口（面板里的按钮也调它们，逻辑只有一份）。</summary>
    public static class SnowTintMenu
    {
        [MenuItem("Snowrail/开场/雪：给选中的粒子挂上随时间变色", false, 29)]
        public static void AttachToSelected()
        {
            var sel = Selection.gameObjects;
            if (sel == null || sel.Length == 0)
            {
                Debug.LogWarning("窗外雪：先在 Hierarchy 里**选中那套雪粒子**（可以多选），再点这个菜单。");
                return;
            }

            int added = 0, already = 0, noParticles = 0;
            foreach (var go in sel)
            {
                if (go == null) continue;
                if (go.GetComponent<ParticleSystem>() == null) { noParticles++; continue; }
                if (go.GetComponent<SnowTint>() != null) { already++; continue; }

                Undo.AddComponent<SnowTint>(go);
                added++;
            }

            Debug.Log($"窗外雪：挂上 {added} 套；本来就有的 {already} 套；" +
                      $"选中的物体里没有 ParticleSystem 的 {noParticles} 个。\n" +
                      "挂好之后拖时间滑块，雪的颜色就会跟着变（编辑模式也生效）。");
        }

        [MenuItem("Snowrail/开场/雪：从选中的粒子上取下随时间变色", false, 30)]
        public static void DetachFromSelected()
        {
            var sel = Selection.gameObjects;
            if (sel == null || sel.Length == 0)
            {
                Debug.LogWarning("窗外雪：先选中取下来的粒子，再点这个菜单。");
                return;
            }

            int removed = 0, none = 0;
            foreach (var go in sel)
            {
                if (go == null) continue;
                var t = go.GetComponent<SnowTint>();
                if (t == null) { none++; continue; }

                Undo.DestroyObjectImmediate(t);
                removed++;
            }

            Debug.Log($"窗外雪：取下 {removed} 套；本来就没挂的 {none} 个。");
        }

        [MenuItem("Snowrail/开场/窗外雪面板（编辑器窗口）", false, 31)]
        public static void OpenPanel()
        {
            var w = EditorWindow.GetWindow<SnowTintWindow>(false, "窗外雪");
            w.minSize = new Vector2(440f, 200f);
            w.Show();
        }
    }

    /// <summary>场景里所有粒子系统 + 变色挂载状态 + 两个参数，一屏搞定。</summary>
    public class SnowTintWindow : EditorWindow
    {
        private void OnGUI()
        {
            EditorGUILayout.LabelField("窗外雪 · 随时间变色（SnowTint）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "它只改一件事：粒子系统的 Start Color。\n" +
                "**不动 transform、不动发射率、也不碰 Snow_Particle.mat 这个材质资产。**\n\n" +
                "夜里雪会变成冷灰蓝，但**不会跟天空一起黑掉**（黑了就等于没下雪）。\n" +
                "⚠️ 和灯火闪烁不同：**这个在编辑模式下也生效** —— 拖时间滑块就能看到颜色变。",
                MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("给选中的粒子挂上")) SnowTintMenu.AttachToSelected();
            if (GUILayout.Button("从选中的粒子上取下")) SnowTintMenu.DetachFromSelected();
            EditorGUILayout.EndHorizontal();

            var systems = Object.FindObjectsOfType<ParticleSystem>();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"场景里的粒子系统：{systems.Length} 套", EditorStyles.boldLabel);

            if (systems.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "当前场景里没有粒子系统（或者场景还没打开）。\n" +
                    "雪粒子是**你自己在场景里建的** —— 建好之后回到这个面板点「挂上」。",
                    MessageType.Warning);
                Repaint();
                return;
            }

            int tinted = 0;
            foreach (var ps in systems)
            {
                if (ps == null) continue;
                var tint = ps.GetComponent<SnowTint>();
                if (tint != null) tinted++;

                DrawOneSystem(ps, tint);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"合计：{tinted} / {systems.Length} 套挂了随时间变色。", EditorStyles.miniLabel);

            Repaint();
        }

        private static void DrawOneSystem(ParticleSystem ps, SnowTint tint)
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();

            string head = tint != null ? "● " : "○ ";
            EditorGUILayout.LabelField($"{head}{ps.name}　（{ps.particleCount} 个粒子）", EditorStyles.boldLabel);

            if (tint == null)
            {
                if (GUILayout.Button("挂上变色", GUILayout.Width(90f)))
                    Undo.AddComponent<SnowTint>(ps.gameObject);
            }
            else
            {
                if (GUILayout.Button("取下", GUILayout.Width(60f)))
                    Undo.DestroyObjectImmediate(tint);
            }

            EditorGUILayout.EndHorizontal();

            if (tint == null)
            {
                EditorGUILayout.LabelField("　　没挂：这套粒子会一直用你手摆的 Start Color。", EditorStyles.miniLabel);
                return;
            }

            bool drive = EditorGUILayout.Toggle("　　跟着时间变", tint.Drive);
            Apply(tint, () => tint.Drive = drive);

            float white = EditorGUILayout.Slider("　　白天白度", tint.Whiteness, 0f, 1f);
            Apply(tint, () => tint.Whiteness = white);

            float nightWhite = EditorGUILayout.Slider("　　夜里白度（越小越蓝）", tint.NightWhiteness, 0f, 1f);
            Apply(tint, () => tint.NightWhiteness = nightWhite);

            float bright = EditorGUILayout.Slider("　　整体亮度", tint.Brightness, 0f, 2f);
            Apply(tint, () => tint.Brightness = bright);

            // ★ 雪雾片那一层用 0.05~0.15（大片、很淡 = 风的观感）；雪花本身留 1
            float alpha = EditorGUILayout.Slider("　　不透明度（雾片用 0.05~0.15）", tint.Alpha, 0f, 1f);
            Apply(tint, () => tint.Alpha = alpha);

            EditorGUILayout.LabelField("　　当前：", tint.OneLine());
        }

        private static void Apply(SnowTint t, System.Action change)
        {
            Undo.RecordObject(t, "Change snow tint");
            change();
            EditorUtility.SetDirty(t);
        }
    }
}
#endif
