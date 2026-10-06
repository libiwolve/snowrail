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

            // ---- 火苗形状帧（2026-10-05 加：多形状 + 同一个抖动因子选帧）----
            if (flicker.ShapeCount > 1)
            {
                EditorGUILayout.LabelField("　　形状帧：",
                    $"{flicker.ShapeCount} 帧，现在第 {Mathf.Max(flicker.ShapeIndex, 0) + 1} 帧" +
                    (Application.isPlaying ? "" : "（Play 才会换）"));

                float spread = EditorGUILayout.Slider("　　形状摆幅", flicker.ShapeSpread, 0f, 1f);
                Apply(flicker, () => flicker.ShapeSpread = spread);
            }

            if (GUILayout.Button("自动填充火苗形状（LampFlame.fbx 的 6 帧，按高度从小到大）"))
                AutoFillShapes(flicker);
        }

        /// <summary>
        /// 从 `LampFlame.fbx` 里把 6 个火苗形状抓出来，按**高度从小到大**填进「火苗形状」数组。
        /// 为什么按高度排：数组下标 = 亮度由低到高（下标 0 是「火最小」那一帧），
        /// 而"火大不大"在剪影上主要看高度 ⇒ 按高度排就是按亮度排，不用手工调顺序。
        /// ⚠️ 只在点按钮时读一次资产，运行时不碰 AssetDatabase。
        /// </summary>
        private static void AutoFillShapes(FlameFlicker f)
        {
            const string fbxPath = "Assets/Art/Meshes/LampFlame.fbx";

            var all = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            var meshes = new Mesh[all.Length];
            int n = 0;
            foreach (var o in all)
                if (o is Mesh m) meshes[n++] = m;
            System.Array.Resize(ref meshes, n);

            if (n == 0)
            {
                Debug.LogWarning($"没在 {fbxPath} 里找到网格 —— 路径对不对？文件导进来了吗？（先点一下这个 FBX 让 Unity 导入）");
                return;
            }

            System.Array.Sort(meshes, (a, b) => a.bounds.size.y.CompareTo(b.bounds.size.y));

            Apply(f, () => f.SetFlameShapes(meshes));

            // ★ 顺手把「中间那一帧」设成火苗物体在**编辑器里**显示的网格，并把「火苗网格」字段填上：
            //   · 万一 Unity 重导这个 FBX 之后原来的网格引用掉了（MeshFilter 显示 Missing），
            //     点一下这个按钮就顺手补回来了；
            //   · 注意 MeshFilter 在**火苗那个子物体**上（不是挂脚本的这盏灯上），所以从 FlameRenderer 拿。
            var flameGo = (f.FlameRenderer != null) ? f.FlameRenderer.gameObject : null;
            var mf = (flameGo != null) ? flameGo.GetComponent<MeshFilter>() : null;
            if (mf != null)
            {
                Undo.RecordObject(mf, "Assign flame mesh");
                mf.sharedMesh = meshes[meshes.Length / 2];
                EditorUtility.SetDirty(mf);
                Apply(f, () => f.FlameMeshFilter = mf);
            }
            else
            {
                Debug.LogWarning("没找到火苗物体上的 Mesh Filter —— 先把它挂到 FlameFlicker 的「火苗」字段上，" +
                                 "或者在火苗物体上 Add Component → Mesh Filter。");
            }

            var names = new string[n];
            for (int i = 0; i < n; i++) names[i] = meshes[i].name;
            Debug.Log($"已把 {n} 个火苗形状填进「{f.name}」（矮 → 高）：{string.Join("、", names)}");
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
