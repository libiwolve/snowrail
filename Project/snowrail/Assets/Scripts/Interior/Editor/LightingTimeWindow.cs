// =============================================================================
//  LightingTimeWindow.cs（Editor）—— 开场时间滑块（编辑器窗口）
//
//  （2026-09-25 从 IntroCabinBuilder.cs 拆出来的：那份文件里「生成/刷新场景」那批菜单
//    已按 v1 去脚本化删掉，只留下这个真正用来调参的窗口。外面没人引用旧类。）
//
//  ★ 保留它的理由：它是**唯一**能把时间/光照参数拖出来看的入口（用户 2026-09-25 拍板
//    「只删会重新生成东西的 build，保留调参面板」）。
// =============================================================================
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Interior;
using Snowrail.Intro;

namespace Snowrail.EditorTools
{
    /// <summary>编辑模式下也能拖的时间滑块（OnGUI 面板在 Scene 视图里不显示，所以另开窗口）。</summary>
    public class LightingTimeWindow : EditorWindow
    {
        [MenuItem("Snowrail/开场/时间滑块（编辑器窗口）", false, 21)]
        private static void Open()
        {
            var w = EditorWindow.GetWindow<LightingTimeWindow>(false, "开场时间 → 光照");
            w.minSize = new Vector2(320f, 120f);
            w.Show();
        }

        /// <summary>灯引用丢了的补救按钮（2026-09-25 从被删掉的 IntroCabinBuilder 里搬进来的）。</summary>
        private static void RepairLights()
        {
            var driver = Object.FindObjectOfType<TimeLightingDriver>();
            if (driver == null)
            {
                EditorUtility.DisplayDialog("找不到 TimeLightingDriver",
                    "当前场景里没有 [LightingDriver]（时间 → 光照 驱动）。先确认你打开的是开场场景，并且场景里有挂着 TimeLightingDriver 的物体。", "好");
                return;
            }

            driver.ForceRebindLights();

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);

            string sunInfo = driver.SunLight != null ? driver.SunLight.name : "（仍然缺失！）";
            string lampInfo = driver.LampLight != null ? driver.LampLight.name : "（仍然缺失！）";
            Debug.Log($"[修复灯光引用] 窗光 → {sunInfo}；煤油灯 → {lampInfo}\n" + "如果煤油灯是刚补建的，记得 Ctrl+S 保存场景。");
        }

        private void OnGUI()
        {
            var driver = Object.FindObjectOfType<TimeLightingDriver>();
            if (driver == null)
            {
                EditorGUILayout.HelpBox("当前场景里没有 TimeLightingDriver。", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("拖动时间，直接看车厢里的光怎么变", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            float hour = driver.ManualMode ? driver.ManualHour : driver.CurrentHour;
            EditorGUI.BeginChangeCheck();
            float newHour = EditorGUILayout.Slider($"时间 {LightingProfile.FormatClock(hour)}", hour, 0f, 24f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(driver, "Set cabin lighting hour");
                driver.SetManualHour(newHour);
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(scene);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("跳到某个时刻：", EditorStyles.miniLabel);

            float[] presets = { 5f, 7f, 12f, 15f, 17f, 19f, 21f, 23f };
            string[] labels = { "黎明5", "清晨7", "正午12", "午后15", "日落17", "黄昏19", "入夜21", "深夜23" };
            for (int row = 0; row < 2; row++)
            {
                EditorGUILayout.BeginHorizontal();
                for (int i = row * 4; i < row * 4 + 4; i++)
                {
                    if (GUILayout.Button(labels[i]))
                    {
                        Undo.RecordObject(driver, "Set cabin lighting hour");
                        driver.SetManualHour(presets[i]);
                        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                        EditorSceneManager.MarkSceneDirty(scene);
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space();
            var st = driver.CurrentState;
            EditorGUILayout.LabelField("当前：", st.Label, $"日照 {st.SunIntensity:0.00} / 煤油灯 {st.LampIntensity:0.00} / 环境光 {st.AmbientIntensity:0.00}");
            EditorGUILayout.LabelField("灯引用：",
                $"窗光 {(driver.SunLight != null ? "OK" : "缺失")}　煤油灯 {(driver.LampLight != null ? "OK" : "缺失")}");

            if (driver.LampLight == null || driver.SunLight == null)
            {
                EditorGUILayout.HelpBox("灯引用缺失 —— 点下面的按钮修。", MessageType.Error);
                if (GUILayout.Button("修复灯光引用")) RepairLights();
            }

            // -------------------------------------------------------------
            //  ★ 窗光的影子：开了才看得出"光从哪个方向来"（原本为了躲开
            //    "墙是封闭盒子会挡住窗光"这个坑，默认是关的）。
            // -------------------------------------------------------------
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("窗光（Directional）", EditorStyles.boldLabel);
            BeginDriverEdit(driver, "Toggle sun shadows");
            bool sunShadow = EditorGUILayout.Toggle("投影（看方向的唯一线索）", driver.SunShadows);
            EndDriverEdit(driver, () => driver.SunShadows = sunShadow);
            EditorGUILayout.HelpBox(
                "窗光本来就没有位置、只有方向，所以拖它不会改变光照。\n" +
                "开投影后影子会朝右下拖，方向感立刻出来；\n" +
                "但车厢墙是封闭盒子，开投影后墙会挡光、屋里可能变暗 —— 两种观感都正常，选你要的。",
                MessageType.None);

            // -------------------------------------------------------------
            //  ★ 雾：用"米"为单位，而不是会悬崖的密度值。
            //    旧公式是 ExpSquared，density 0.1 往上就等于把画面糊死
            //    （实测被写成 5.06 时，1 米外只剩 0.1% 可见度）。现在改成
            //    线性雾 + 起止距离 + 最浓上限，近处永远看得清。
            // -------------------------------------------------------------
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("雾（远处的朦胧感）", EditorStyles.boldLabel);

            BeginDriverEdit(driver, "Toggle fog");
            bool fogOn = EditorGUILayout.Toggle("开启雾", driver.DriveFog);
            EndDriverEdit(driver, () => driver.DriveFog = fogOn);

            if (driver.DriveFog)
            {
                BeginDriverEdit(driver, "Fog start distance");
                float fogStart = EditorGUILayout.Slider("雾起始距离（米）", driver.FogStartDistance, 0.5f, 30f);
                EndDriverEdit(driver, () => driver.FogStartDistance = fogStart);

                BeginDriverEdit(driver, "Fog end distance");
                float fogEnd = EditorGUILayout.Slider("雾最浓距离（米）", driver.FogEndDistance, 1f, 60f);
                EndDriverEdit(driver, () => driver.FogEndDistance = fogEnd);

                BeginDriverEdit(driver, "Fog max amount");
                float fogAmt = EditorGUILayout.Slider("最浓程度（压掉多少可见度）", driver.MaxFogAmount, 0f, 1f);
                EndDriverEdit(driver, () => driver.MaxFogAmount = fogAmt);
            }
            else
            {
                EditorGUILayout.LabelField("（关着时本组件会主动清掉场景里残留的雾）", EditorStyles.miniLabel);
            }

            // -------------------------------------------------------------
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("环境光", EditorStyles.boldLabel);
            BeginDriverEdit(driver, "Toggle ambient drive");
            bool ambOn = EditorGUILayout.Toggle("接管环境光（随时间整体变色）", driver.DriveAmbient);
            EndDriverEdit(driver, () => driver.DriveAmbient = ambOn);
            EditorGUILayout.HelpBox(
                "接管后灰盒颜色会随时间整体偏移（中午偏蓝灰、夜里深蓝）—— 这是「暗做在光照层」的设计；\n" +
                "想让灰盒颜色稳定、只观察灯光本身，就关掉它。",
                MessageType.None);

            // -------------------------------------------------------------
            //  ★ 时间只改参数，不改 transform（用户 2026-09-18 明确要求：
            //    「时间变得时候光确实要变，但是光源位置不能变啊，
            //      就是我只管 intensity 或者其它参数但是 transform 不变啊」）
            // -------------------------------------------------------------
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("时间改什么？", EditorStyles.boldLabel);

            BeginDriverEdit(driver, "Toggle sun rotation driving");
            bool moveSun = EditorGUILayout.Toggle("★ 让时间驱动方向光的 rotation（太阳移动）", driver.MoveSunRotationWithTime);
            EndDriverEdit(driver, () => driver.MoveSunRotationWithTime = moveSun);

            EditorGUILayout.HelpBox(
                moveSun
                    ? "已开启：太阳会从早到晚扫过车厢，影子方向随时间翻转、影子也会变长变短。\n" +
                      "（只改 rotation，不改 position —— 方向光本来就没有位置意义。）"
                    : "方向光默认不转：朝向由你在场景里摆，时间只改它的亮度与颜色。\n" +
                      "想让影子动起来就勾上上面这个开关。",
                MessageType.None);

            BeginDriverEdit(driver, "Toggle transform driving");
            bool moveTf = EditorGUILayout.Toggle("允许时间改动煤油灯的 位置/朝向", driver.MoveTransformsWithTime);
            EndDriverEdit(driver, () => driver.MoveTransformsWithTime = moveTf);

            EditorGUILayout.HelpBox(
                moveTf
                    ? "已开启：煤油灯的位置也会被时间系统重设（一般不需要）。"
                    : "煤油灯默认不动：位置由你在场景里摆，不会被 Play 覆盖。",
                MessageType.None);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("把煤油灯点光摆到能照亮沙盘的位置"))
            {
                Undo.RecordObject(driver, "Align lamp light");
                driver.AlignLampLightToLampBody();
                EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                UnityEditor.SceneView.RepaintAll();
                Debug.Log("[时间滑块] 煤油灯点光已摆到（灯体中心上方 0.16m、朝沙盘偏 0.10m）。" +
                          "只摆这一次，运行期不会再动它。");
            }
            if (GUILayout.Button("把窗光朝向对齐到「煤油灯推导方向」"))
            {
                Undo.RecordObject(driver, "Align sun rotation");
                driver.AlignSunToLampDirection();
                EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                UnityEditor.SceneView.RepaintAll();
            }
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("灯的总强度", EditorStyles.boldLabel);

            BeginDriverEdit(driver, "Set sun intensity");
            float sunMax = EditorGUILayout.Slider("窗光总强度", driver.MaxSunIntensity, 0f, 4f);
            EndDriverEdit(driver, () => driver.MaxSunIntensity = sunMax);

            BeginDriverEdit(driver, "Set lamp intensity");
            float lampMax = EditorGUILayout.Slider("煤油灯总强度", driver.MaxLampIntensity, 0f, 12f);
            EndDriverEdit(driver, () => driver.MaxLampIntensity = lampMax);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("跟随游戏时钟（不接管手动时间）"))
            {
                Undo.RecordObject(driver, "Use game clock");
                driver.ManualMode = false;
                driver.ApplyAll();
                EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            }
            if (GUILayout.Button("回到手动时间"))
            {
                Undo.RecordObject(driver, "Use manual hour");
                driver.SetManualHour(driver.CurrentHour);
                EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            }
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();
            if (GUILayout.Button("修掉场景里的负缩放（消 BoxCollider 警告）"))
            {
                int fixedCount = FixNegativeScales();
                Debug.Log($"[时间滑块] 已把 {fixedCount} 个对象的负缩放取正（视觉不变）。");
            }
            EditorGUILayout.LabelField("负缩放会让 BoxCollider 报警并可能碰撞异常；灰盒阶段取正即可，外观一样。",
                EditorStyles.miniLabel);

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "提示：煤油灯在【中午 12 点】本该几乎不亮（曲线给 0.06）。\n" +
                "想看清「煤油灯照亮沙盘」的效果，把时间拖到 19:00–21:00。",
                MessageType.Info);

            Repaint();
        }

        /// <summary>
        /// 把场景里所有负缩放取正（可撤销）。
        /// 为什么：Unity 的 BoxCollider 不支持负缩放，会刷警告且碰撞几何可能不对；
        /// 而三轴同时为负 = 点对称（旋转 180°），对一个对称的长方体来说**外观完全一致**，
        /// 所以取正是无损的。实测温度计是 (-0.03, -0.21, -0.027)。
        /// </summary>
        private static int FixNegativeScales()
        {
            int n = 0;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    var s = t.localScale;
                    if (s.x >= 0f && s.y >= 0f && s.z >= 0f) continue;
                    Undo.RecordObject(t, "Fix negative scale");
                    t.localScale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                    n++;
                }
            }
            if (n > 0) EditorSceneManager.MarkSceneDirty(scene);
            return n;
        }

        /// <summary>改驱动上的参数前记一次撤销，改完立刻重算并标记场景为待保存。</summary>
        private static void BeginDriverEdit(TimeLightingDriver driver, string undoName)
        {
            Undo.RecordObject(driver, undoName);
        }

        private static void EndDriverEdit(TimeLightingDriver driver, System.Action apply)
        {
            apply();
            driver.ApplyAll();

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);

#if UNITY_EDITOR
            UnityEditor.SceneView.RepaintAll();
#endif
        }
    }
}
#endif
