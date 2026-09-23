// =============================================================================
//  IntroCabinBuilder.cs（Editor）—— 一键生成"开场列车长室"的可调场景
//  菜单：Snowrail / 开场 / 生成 intro-cabin 场景
//
//  为什么要有编辑器菜单：
//    场景文件（.unity）是 YAML，手写容易写坏；用代码生成既不会写坏，
//    又是幂等的 —— 改完 CabinLayout.cs 再点一次菜单就重来一遍。
//
//  生成后你会得到：
//    · 摄像机：站在车厢门口朝车头俯视（屏幕上方 = 车厢深处，屏幕左 = 世界 -X）
//    · [GameManager]：Core 的自动引导会在 Play 时自己建，这里不用放
//    · [CabinGreybox]：灰盒几何（车厢 + 台子 + 火车 + 4 个摆件）
//    · [SunLight] + [LampLight] → 挂到 TimeLightingDriver 上
//    · [LightingPanel]：左上角的时间滑块
// =============================================================================
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Core;            // 骨架（若用到 GameState 等）
using Snowrail.Interior;        // CabinGreyboxBuilder / TimeLightingDriver
using Snowrail.Intro;           // CabinLayout / LightingProfile / IntroLightingProfile / SceneryLightingBlend / IntroLightingDriver

namespace Snowrail.EditorTools
{
    public static class IntroCabinBuilder
    {
        private const string ScenePath = "Assets/Scenes/intro-cabin.unity";
        /// <summary>新版装配产物。**刻意不覆盖旧场景**，这样用户手改的那份不会丢。</summary>

        /// <summary>相机俯角（度）。与 ArtBible-v3 的「人撑桌斜俯视 45~65°，建议 55°」对齐。</summary>
        private const float CameraPitch = 55f;
        /// <summary>相机到沙盘台中心的水平距离（米）。</summary>
        private const float CameraDistance = 2.30f;

        /// <summary>把相机摆到"车厢门口朝车头俯视"的位置（与旧版一致）。</summary>
        private static void PlaceCamera(Transform t)
        {
            var target = new Vector3(0f, CabinLayout.TableTopY, 0f);
            float rad = CameraPitch * Mathf.Deg2Rad;
            t.position = target + new Vector3(0f, CameraDistance * Mathf.Sin(rad), CameraDistance * Mathf.Cos(rad));
            t.rotation = Quaternion.Euler(CameraPitch, 0f, 0f);
        }

        /// <summary>按某个时刻算"太阳从哪来"的朝向（只用于**初始摆放**，运行期不覆盖）。</summary>
        private static Quaternion SunRotationForHour(float hour)
        {
            var st = IntroLightingProfile.Evaluate(hour);
            var from = new Vector3(st.SunDirX, st.SunDirY, st.SunDirZ);
            if (from.sqrMagnitude < 1e-8f) from = Vector3.up;
            return Quaternion.LookRotation(-from.normalized, Vector3.up);
        }

        // =====================================================================
        //  ★ 开始界面光照面板（编辑器窗口）
        //    和主沙盘那个 TimeLightingDriver 窗口分开——两套曲线各调各的。
        // =====================================================================
        [MenuItem("Snowrail/开场/开始界面光照面板（编辑器窗口）", false, 22)]
        public static void OpenIntroLightingPanel()
        {
            var w = EditorWindow.GetWindow<IntroLightingWindow>(false, "开始界面光照");
            w.minSize = new Vector2(360f, 160f);
            w.Show();
        }

        /// <summary>开始界面（真实阳光）的参数面板。编辑模式下直接拖，Scene 视图立刻更新。</summary>
        public class IntroLightingWindow : EditorWindow
        {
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

        [MenuItem("Snowrail/开场/生成 intro-cabin 场景", false, 10)]
        public static void BuildScene()
        {
            // ---- 问一下要不要覆盖，避免把别人的场景改掉 ----
            if (System.IO.File.Exists(ScenePath))
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "intro-cabin 已存在",
                    $"{ScenePath} 已存在。\n\n" +
                    "⚠️ 覆盖 = 重新生成整个场景。你在 Unity 里【手动拖过的位置/缩放会全部丢失】\n" +
                    "（Unity 里手改的 Transform 不会写回 CabinLayout.cs，所以两边会越走越远）。\n\n" +
                    "只改布局参数的话，取消后用「只刷新灰盒几何」，或者干脆手动把新尺寸填进场景。",
                    "覆盖", "取消");
                if (!overwrite) return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- 1. 摄像机：车厢门口，朝车头俯视 ----
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 1f);
            cam.fieldOfView = 42f;

            var target = new Vector3(0f, CabinLayout.TableTopY, 0f);
            float rad = CameraPitch * Mathf.Deg2Rad;
            camGo.transform.position = target + new Vector3(
                0f,
                CameraDistance * Mathf.Sin(rad),
                CameraDistance * Mathf.Cos(rad));
            camGo.transform.rotation = Quaternion.Euler(CameraPitch, 0f, 0f);

            // ---- 2. 日照 / 窗光 ----
            var sunGo = new GameObject("SunLight(窗光)");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.86f, 0.70f);
            sun.intensity = 1.0f;
            sunGo.transform.rotation = Quaternion.Euler(50f, 30f, 0f);

            // ---- 3. 煤油灯（位置由 Driver 按 CabinLayout 摆） ----
            var lampGo = new GameObject("LampLight(煤油灯)");
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1.0f, 0.62f, 0.26f);
            lamp.intensity = 3.0f;
            lamp.range = 4.5f;
            lamp.shadows = LightShadows.Soft;
            // ★ 用 LampLightPosition 而不是 LampLocalPosition：点光要比灯体高一点，
            //   否则会被关在不透明的灯盒内部，照不到沙盘。
            LightingProfile.LampLightPosition(out float lx, out float ly, out float lz);
            lampGo.transform.position = new Vector3(lx, ly, lz);

            // ---- 4. 灰盒几何 ----
            var greyboxGo = new GameObject("[CabinGreybox]");
            var greybox = greyboxGo.AddComponent<CabinGreyboxBuilder>();

            // ---- 5. 时间→光照驱动 + 调试面板 ----
            var driverGo = new GameObject("[LightingDriver]");
            var driver = driverGo.AddComponent<TimeLightingDriver>();
            driver.BindLights(sun, lamp);

            var panelGo = new GameObject("[LightingPanel]");
            var panel = panelGo.AddComponent<CabinLightingDebugPanel>();
            var so = new SerializedObject(panel);
            var prop = so.FindProperty("_driver");
            if (prop != null) { prop.objectReferenceValue = driver; so.ApplyModifiedPropertiesWithoutUndo(); }

            // 立刻生成几何（不用进 Play 就能看到）
            greybox.Build();

            // ---- 6. 存场景 ----
            System.IO.Directory.CreateDirectory(Application.dataPath + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            Debug.Log($"[IntroCabinBuilder] 已生成 {ScenePath}。\n" +
                      "下一步：点 Play 之外直接在场景里拖 [LightingPanel] 的滑块就能看时间改光；\n" +
                      "改布局请改 CabinLayout.cs，然后用菜单「Snowrail/开场/只刷新灰盒几何」。");

            Selection.activeGameObject = greyboxGo;
            EditorGUIUtility.PingObject(greyboxGo);
        }

        [MenuItem("Snowrail/开场/只刷新灰盒几何", false, 11)]
        public static void RefreshGreybox()
        {
            var builder = Object.FindObjectOfType<CabinGreyboxBuilder>();
            if (builder == null)
            {
                EditorUtility.DisplayDialog("找不到灰盒生成器",
                    "当前场景里没有 CabinGreyboxBuilder。\n先跑一次「Snowrail/开场/生成 intro-cabin 场景」。", "好");
                return;
            }

            builder.Build();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);

            Debug.Log("[IntroCabinBuilder] 灰盒几何已按 CabinLayout 重新生成（场景已标记为待保存）。");
        }

        [MenuItem("Snowrail/开场/打印布局清单到 Console", false, 12)]
        public static void PrintLayout()
        {
            Debug.Log(CabinLayout.Describe());
            Debug.Log(CabinGreyboxBuilder.DescribePlan());

            var issues = CabinLayout.Validate();
            if (issues.Count == 0) Debug.Log("[布局自检] 全部通过。");
            else foreach (var i in issues) Debug.LogWarning("[布局自检] " + i);

            var lightIssues = LightingProfile.Validate();
            if (lightIssues.Count == 0) Debug.Log("[光照自检] 全部通过。");
            else foreach (var i in lightIssues) Debug.LogWarning("[光照自检] " + i);

            Debug.Log(LightingProfile.DescribeTable(3f));
            Debug.Log("「左上」的坐标约定：" + LightingProfile.ViewConvention);
        }

        [MenuItem("Snowrail/开场/把待摆灰模追加到场景原点", false, 13)]
        public static void AddPendingProps()
        {
            // 独立一个顶层组，不挂到 [CabinGreybox] 下——避免被用户挪过的灰盒根节点变换带偏。
            var group = new GameObject("99_待摆放灰模");

            int count = 0;
            foreach (var it in CabinLayout.BuildPendingProps())
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"{it.Id}_{it.DisplayName}";
                go.transform.SetParent(group.transform, false);
                go.transform.localPosition = new Vector3(it.Box.CenterX, it.Box.CenterY, it.Box.CenterZ);
                go.transform.localScale = new Vector3(
                    Mathf.Max(0.001f, it.Box.SizeX),
                    Mathf.Max(0.001f, it.Box.SizeY),
                    Mathf.Max(0.001f, it.Box.SizeZ));
                var rend = go.GetComponent<Renderer>();
                if (rend != null)
                    rend.sharedMaterial = CabinMaterials.Opaque($"Greybox_{it.Id}", new Color(it.ColorR, it.ColorG, it.ColorB, 1f));
                count++;
            }

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = group;
            Debug.Log($"[IntroCabinBuilder] 已在「99_待摆放灰模」组下追加 {count} 个灰模（地板上一排，位置你自己拖）。");
        }

        // =====================================================================
        //  ★ 2026-09-18 新增：修复灯光引用 / 时间滑块窗口
        //
        //  为什么需要：实测煤油灯的 Light 组件被删掉后，驱动里的 _lampLight 变成空引用，
        //  而 ApplyLamp 里 `if (_lampLight == null) return;` 让它**每帧静默跳过** ——
        //  于是"灯不见了、光怎么调都不变"，且不报任何错。
        //  另外：那个 `CabinLightingDebugPanel` 是 OnGUI 画的，**编辑模式的 Scene 视图里根本不显示**，
        //  所以用户在编辑器里既看不到时间条、也没法拖 —— 必须给一个编辑器窗口。
        // =====================================================================

        [MenuItem("Snowrail/开场/修复灯光引用（煤油灯点光丢失）", false, 20)]
        public static void RepairLights()
        {
            var driver = Object.FindObjectOfType<TimeLightingDriver>();
            if (driver == null)
            {
                EditorUtility.DisplayDialog("找不到 TimeLightingDriver",
                    "当前场景里没有 [LightingDriver]。\n先跑一次「Snowrail/开场/生成 intro-cabin 场景」。", "好");
                return;
            }

            driver.ForceRebindLights();

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);

            string sunInfo = driver.SunLight != null ? driver.SunLight.name : "（仍然缺失！）";
            string lampInfo = driver.LampLight != null ? driver.LampLight.name : "（仍然缺失！）";
            Debug.Log($"[修复灯光引用] 窗光 → {sunInfo}；煤油灯 → {lampInfo}\n" +
                      "如果煤油灯是刚补建的，记得 Ctrl+S 保存场景。");
        }

        [MenuItem("Snowrail/开场/时间滑块（编辑器窗口）", false, 21)]
        public static void OpenTimeSlider()
        {
            var w = EditorWindow.GetWindow<LightingTimeWindow>(false, "开场时间 → 光照");
            w.minSize = new Vector2(320f, 120f);
            w.Show();
        }

        /// <summary>编辑模式下也能拖的时间滑块（OnGUI 面板在 Scene 视图里不显示，所以另开窗口）。</summary>
        public class LightingTimeWindow : EditorWindow
        {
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
                    Debug.Log("[IntroCabinBuilder] 煤油灯点光已摆到（灯体中心上方 0.16m、朝沙盘偏 0.10m）。" +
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
                    Debug.Log($"[IntroCabinBuilder] 已把 {fixedCount} 个对象的负缩放取正（视觉不变）。");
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
}
#endif
