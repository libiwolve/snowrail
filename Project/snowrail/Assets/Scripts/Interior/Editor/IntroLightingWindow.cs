// =============================================================================
//  IntroLightingWindow.cs（Editor）—— 开始界面光照面板（编辑器窗口）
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
    /// <summary>开始界面（真实阳光）的参数面板。编辑模式下直接拖，Scene 视图立刻更新。</summary>
    public class IntroLightingWindow : EditorWindow
    {
        [MenuItem("Snowrail/开场/开始界面光照面板（编辑器窗口）", false, 22)]
        private static void Open()
        {
            var w = EditorWindow.GetWindow<IntroLightingWindow>(false, "开始界面光照");
            w.minSize = new Vector2(360f, 160f);
            w.Show();
        }

        private void OnGUI()
        {
            var driver = Object.FindObjectOfType<IntroLightingDriver>();
            if (driver == null)
            {
                EditorGUILayout.HelpBox(
                    "当前场景里没有 IntroLightingDriver。\n" +
                    "做法：在 Hierarchy 建一个空物体 → Add Component → 搜 Intro Lighting Driver →\n" +
                    "把 SunLight / LampLight 拖进对应字段。",
                    MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("开始界面 = 车窗外真实阳光（与主沙盘的煤油灯口径分开）", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            // ---- 时间 ----
            float hour = driver.ManualMode ? driver.ManualHour : driver.CurrentHour;
            EditorGUI.BeginChangeCheck();
            float newHour = EditorGUILayout.Slider($"时间 {IntroLightingProfile.FormatClock(hour)}", hour, 0f, 24f);
            if (EditorGUI.EndChangeCheck()) SetHour(driver, newHour);

            float[] presets = { 5f, 7f, 9f, 12f, 15f, 17f, 19f, 21f };
            string[] labels = { "黎明5", "清晨7", "上午9", "正午12", "午后15", "日落17", "黄昏19", "入夜21" };
            for (int row = 0; row < 2; row++)
            {
                EditorGUILayout.BeginHorizontal();
                for (int i = row * 4; i < row * 4 + 4; i++)
                    if (GUILayout.Button(labels[i])) SetHour(driver, presets[i]);
                EditorGUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("跟随游戏时钟"))
                Apply(driver, () => driver.UseGameClock());
            if (GUILayout.Button("回到手动时间"))
                Apply(driver, () => driver.SetManualHour(driver.CurrentHour));
            GUILayout.EndHorizontal();

            // ---- 太阳移动（方向光只转 rotation）----
            EditorGUILayout.Space();
            bool moveSun = EditorGUILayout.Toggle("★ 让时间驱动方向光的 rotation（太阳移动）", driver.MoveSunRotationWithTime);
            Apply(driver, () => driver.MoveSunRotationWithTime = moveSun);
            EditorGUILayout.HelpBox(
                moveSun
                    ? "已开启：太阳会从早到晚扫过车厢，影子方向随时间翻转、影子变长变短。"
                    : "方向光默认不转：朝向由你在场景里摆，时间只改它的亮度与颜色。",
                MessageType.None);

            // ---- 总强度 ----
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("总强度（曲线值 × 这里）", EditorStyles.boldLabel);
            float sunScale = EditorGUILayout.Slider("阳光总强度", driver.SunIntensityScale, 0f, 6f);
            Apply(driver, () => driver.SunIntensityScale = sunScale);
            float lampScale = EditorGUILayout.Slider("煤油灯总强度", driver.LampIntensityScale, 0f, 12f);
            Apply(driver, () => driver.LampIntensityScale = lampScale);

            // ---- 场景权重（室外光 ↔ 煤油灯）----
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("场景权重：室外光 ↔ 煤油灯", EditorStyles.boldLabel);
            bool fromCam = EditorGUILayout.Toggle("按「相机到沙盘的距离」自动算", driver.WeightFromCamera);
            Apply(driver, () => driver.WeightFromCamera = fromCam);

            if (!driver.WeightFromCamera)
            {
                float ow = EditorGUILayout.Slider("固定室外光权重", driver.ManualOutdoorWeight, 0f, 1f);
                Apply(driver, () => driver.ManualOutdoorWeight = ow);
            }

            float mul = EditorGUILayout.Slider("室外光额外倍率（进山洞压到 0.2）", driver.OutdoorMultiplier, 0f, 1.5f);
            Apply(driver, () => driver.OutdoorMultiplier = mul);

            var w = driver.CurrentWeights;
            EditorGUILayout.LabelField("当前权重：", w.OneLine());

            // ---- 雾 ----
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("雾（默认关；用「米」不用密度）", EditorStyles.boldLabel);
            bool fog = EditorGUILayout.Toggle("开启雾", driver.DriveFog);
            Apply(driver, () => driver.DriveFog = fog);
            if (driver.DriveFog)
            {
                float fs = EditorGUILayout.Slider("雾起始距离（米）", driver.FogStartDistance, 0.5f, 30f);
                Apply(driver, () => driver.FogStartDistance = fs);
                float fe = EditorGUILayout.Slider("雾最浓距离（米）", driver.FogEndDistance, 1f, 400f);
                Apply(driver, () => driver.FogEndDistance = fe);
                // ★ 想要「夜里能见度很低」这个必须是 1.0，否则夜里的浓度会被它压小（见 Tooltip）
                float fa = EditorGUILayout.Slider("浓度上限（夜里要 1.0）", driver.MaxFogAmount, 0f, 1f);
                Apply(driver, () => driver.MaxFogAmount = fa);

                // ★ 读数：拖时间滑块时盯这一行 —— 深夜 ≈25 米 / 正午 ≈177 米
                EditorGUILayout.LabelField("当前可见距离：",
                    $"{driver.CurrentVisibilityMeters:0.#} 米　（{driver.CurrentState.Label}）");

                // ★ 雾色：夜里会自动跟着天黑下去（= 环境光色 × 天光亮度）；觉得还发灰蓝就往下拖这个总闸门
                float fc = EditorGUILayout.Slider("雾色亮度（夜里更黑就往下调）", driver.FogColorScale, 0f, 1.5f);
                Apply(driver, () => driver.FogColorScale = fc);
                EditorGUILayout.LabelField("当前雾色：",
                    $"{driver.CurrentFogColor.ToHex()}　（天空色 {IntroLightingProfile.SkyColor(driver.CurrentState).ToHex()}）");
            }

            // ---- 环境光 / 引用状态 ----
            EditorGUILayout.Space();
            bool amb = EditorGUILayout.Toggle("接管环境光", driver.DriveAmbient);
            Apply(driver, () => driver.DriveAmbient = amb);

            // ---- 天空（= 相机背景色）----
            //  ★ 2026-09-23：用户要「加一个天空球…出 v1」。第一步先不上天空球，
            //    而是让**相机的背景色**跟着时间走（Clear Flags = Solid Color 时，
            //    地平线以上看到的就是它）。代价是天是**平的**，没有云和渐变。
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("天空（= 相机背景色）", EditorStyles.boldLabel);
            bool skyDrive = EditorGUILayout.Toggle("接管相机背景色（随时间变）", driver.DriveCameraBackground);
            Apply(driver, () => driver.DriveCameraBackground = skyDrive);
            if (driver.DriveCameraBackground)
            {
                float skyBright = EditorGUILayout.Slider("天空亮度（越大天越亮）", driver.SkyBrightness, 0.5f, 3f);
                Apply(driver, () => driver.SkyBrightness = skyBright);
                float skyNight = EditorGUILayout.Slider("夜里剩余天光（0 = 纯黑）", driver.SkyNightLevel, 0f, 0.6f);
                Apply(driver, () => driver.SkyNightLevel = skyNight);

                var skyCam = driver.BackgroundCamera;
                EditorGUILayout.LabelField("当前天空色：",
                    driver.CurrentSkyColor.ToHex() + "　（相机：" +
                    (skyCam != null ? skyCam.name : "没找到 —— 留空即用 Camera.main") + "）");
            }

            var st = driver.CurrentState;
            EditorGUILayout.LabelField("当前光照：", st.OneLine());
            EditorGUILayout.LabelField("灯引用：",
                $"阳光 {(driver.SunLight != null ? "OK" : "缺失")}　煤油灯 {(driver.LampLight != null ? "OK" : "缺失")}");

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "本面板只改 intensity / 颜色 / 环境光 / 雾，\n" +
                "**不会动任何灯的 transform**（位置与朝向由你在场景里摆）。",
                MessageType.Info);

            Repaint();
        }

        private static void SetHour(IntroLightingDriver driver, float hour)
        {
            Undo.RecordObject(driver, "Set intro lighting hour");
            driver.SetManualHour(hour);
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            UnityEditor.SceneView.RepaintAll();
        }

        private static void Apply(IntroLightingDriver driver, System.Action change)
        {
            Undo.RecordObject(driver, "Change intro lighting");
            change();
            driver.ApplyAll();
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            UnityEditor.SceneView.RepaintAll();
        }
    }
}
#endif
