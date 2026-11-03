// =============================================================================
//  SandboxSetTool.cs —— 【沙盘】按地图尺寸自适应的沙盘布设
//
//  归属：Scripts/Map/Editor/（编辑器工具，不进包）
//
//  ---------------------------------------------------------------------------
//  ★ 为什么不再「把 intro 车厢搬过来」（2026-10-28 用户拍板）
//
//    用户原话：「咱们弃用这个把 intro 直接搬过来的想法，而是给咱们的 sandbox
//    重构一个布设 —— 虽然还是天气球、时钟、温度计，但我们是按照地图大小重新给它
//    摆的，光影是我们重新调的，这个桌子也可以重新做。
//    因为我们不是做了一个 intro→sandbox 的转场么，我不想让 intro 把我们的设计行为框定住了。」
//
//    ⇒ 所以：**地图尺寸是第一位的**（可任意大），桌子、道具、灯光都按地图尺寸生成；
//       intro 只提供「道具长什么样」（提取成 prefab），不提供尺寸与摆位。
//  ---------------------------------------------------------------------------
//
//  菜单（只留三条，别再加）：
//    ① 搭沙盘布设（按地图尺寸自适应）
//    ② 删掉沙盘布设
//    ③ 光照：沙盘暖光（按地图尺寸重调）
// =============================================================================
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    public static class SandboxSetTool
    {
        private const string RootName = "沙盘布设";
        private const string PropDir = "Assets/Prefabs/Landmarks";
        private const string MeshDir = "Assets/Art/Meshes";   // 时钟/温度计/天气球/煤油灯都是这里的 fbx 模型
        private const string MatDir = "Assets/Materials/Cabin";
        private const string TableMatName = "SandboxTable";

        // 道具按地图尺寸缩放：40 米宽的地图 ⇒ 比例 1（道具就是开场原尺寸）
        private const float ScaleBaseMapWidth = 40f;
        // 台面相对地图的外扩（比例 + 绝对值）
        private const float MarginRatio = 0.03f;
        private const float MarginAbs = 0.5f;

        /// <summary>Inspector 按钮会先把它设成场景里那个控制器；菜单入口为 null ⇒ 走常量默认值。</summary>
        internal static Snowrail.Map.SandboxSetDriver Cfg;

        // ------------------------------------------------------------------ ①
        [MenuItem("Tools/Snowrail/沙盘布设/① 搭沙盘布设（按地图尺寸自适应）", false, 60)]
        private static void Build()
        {
            GameObject pcg = FindPcg();
            if (pcg == null)
            {
                EditorUtility.DisplayDialog("沙盘布设", "场景里没找到 [PCG] 地图。\n先跑 `地图 PCG ▸ 生成地图`。", "好");
                return;
            }

            // 地图可能被「⑬ 桌面微缩」缩过（localScale ≈ 0.0074）或挂在桌子下：
            // 那样整张图只有 0.8 m 宽、一格 1.4 cm、台阶 1 cm ⇒ 屏幕上就是"压扁成 2D"。
            // 这里先把地图摘到场景根、缩放归 1、居中，再按它的真实尺寸搭台面。
            NormalizeMap(pcg);

            Bounds b = BoundsOf(pcg);
            if (b.size.x < 0.01f)
            {
                EditorUtility.DisplayDialog("沙盘布设", "地图包围盒是空的（渲染器还没生成？）。", "好");
                return;
            }

            float marginRatio = Cfg != null ? Cfg.marginRatio : MarginRatio;
            float marginAbs = Cfg != null ? Cfg.marginAbs : MarginAbs;
            float thickRatio = Cfg != null ? Cfg.thicknessRatio : 0.05f;
            float legRatio = Cfg != null ? Cfg.legHeightRatio : 7f;
            float propBase = Cfg != null ? Cfg.propScaleBaseMapWidth : ScaleBaseMapWidth;

            float margin = b.size.x * marginRatio + marginAbs;
            float tableW = b.size.x + margin * 2f;
            float tableD = b.size.z + margin * 2f;
            float thick = Mathf.Max(0.15f, b.size.x * thickRatio);
            float topY = b.min.y - thick * 0.25f;
            float legH = thick * legRatio;
            float legW = Mathf.Max(0.12f, thick * 0.9f);
            float propScale = (Cfg != null && Cfg.propScaleOverride > 0.0001f)
                ? Cfg.propScaleOverride
                : Mathf.Max(0.05f, b.size.x / propBase);

            // 已有布设就先拆（幂等）
            RemoveRoot();

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "搭沙盘布设");

            Color woodColor = Cfg != null ? Cfg.tableColor : new Color(0.400f, 0.300f, 0.215f);
            Material wood = LoadOrCreateMaterial(TableMatName, woodColor);

            // 台面
            GameObject top = Box(root.transform, "台面", new Vector3(0f, topY - thick * 0.5f, 0f),
                                 new Vector3(tableW, thick, tableD), wood);
            top.transform.position = new Vector3(b.center.x, topY - thick * 0.5f, b.center.z);

            // 四条腿
            float lx = tableW * 0.5f - legW * 2f;
            float lz = tableD * 0.5f - legW * 2f;
            float[] sx = { -1f, 1f, -1f, 1f };
            float[] sz = { -1f, -1f, 1f, 1f };
            for (int i = 0; i < 4; i++)
            {
                GameObject leg = Box(root.transform, "桌腿" + (i + 1),
                    new Vector3(b.center.x + sx[i] * lx, topY - thick - legH * 0.5f, b.center.z + sz[i] * lz),
                    new Vector3(legW, legH, legW), wood);
            }

            // 道具（有 prefab 就摆，没有就跳过并提示）
            int placed = 0;
            placed += PlaceProp(root.transform, "WeatherBall", new Vector3(-1f, -1f, 0f), lx, lz, topY, b.center, propScale);
            placed += PlaceProp(root.transform, "Lamp", new Vector3(1f, -1f, 0f), lx, lz, topY, b.center, propScale);
            placed += PlaceProp(root.transform, "Clock", new Vector3(-1f, 1f, 0f), lx, lz, topY, b.center, propScale);
            placed += PlaceProp(root.transform, "Thermometer", new Vector3(1f, 1f, 0f), lx, lz, topY, b.center, propScale);

            // 相机：俯角 55° 装下整张地图（沙盘是全图作业视角）
            Camera cam = Camera.main;
            if (cam != null)
            {
                const float pitch = 55f;
                float halfFov = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
                float aspect = Mathf.Max(0.2f, cam.aspect);
                float needV = b.size.z * 0.5f * 1.12f / Mathf.Tan(halfFov);
                float needH = b.size.x * 0.5f * 1.12f / Mathf.Tan(halfFov * aspect);
                float dist = Mathf.Max(needV, needH) + b.size.y * 0.5f;
                // yaw 固定 0（地图是 odd-r 布局，行沿 X 轴）⇒ 六边形行/列与屏幕边平行，不歪。
                // 朝向用 LookRotation 而不是直接给 Euler：前者保证 roll = 0，画面不会歪。
                Vector3 fwd = Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward;
                cam.transform.SetPositionAndRotation(
                    b.center - fwd * dist,
                    Quaternion.LookRotation(fwd, Vector3.up));
                cam.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
            }

            ApplyWarmLight(b.size.x);

            EditorSceneDirty();
            Debug.Log(string.Format(
                "[沙盘布设] 地图 W{0:F1} × D{1:F1} m ⇒ 台面 W{2:F2} × D{3:F2}、厚 {4:F2}、腿高 {5:F2}；" +
                "道具比例 ×{6:F2}（放上 {7} 件）；相机俯角 55° 装下整图。",
                b.size.x, b.size.z, tableW, tableD, thick, legH, propScale, placed));

            EditorUtility.DisplayDialog("沙盘布设",
                string.Format("台面 {0:F1} × {1:F1} m，道具比例 ×{2:F2}，放上 {3} 件。\n" +
                              "道具缺失的话，先在 intro-cabin 场景跑 `桌面套件 ▸ ⑤ 提取室内道具`。",
                              tableW, tableD, propScale, placed), "好");
        }

        // ------------------------------------------------------------------ ②
        [MenuItem("Tools/Snowrail/沙盘布设/④ 地图归位（摘到场景根 + 缩放 ×1 + 居中）", false, 63)]
        private static void FixMapScale()
        {
            GameObject pcg = FindPcg();
            if (pcg == null)
            {
                EditorUtility.DisplayDialog("沙盘布设", "场景里没找到 [PCG] 地图。\n先跑 `地图 PCG ▸ 生成地图`。", "好");
                return;
            }
            NormalizeMap(pcg);
            EditorSceneDirty();
        }

        /// <summary>
        /// 把 [PCG] 摘到场景根、缩放归 1、水平居中。
        /// 起因：桌面微缩把地图缩到 ≈0.0074 倍后，整张图只有 0.8 m 宽、一格 1.4 cm、
        /// 台阶 1 cm ⇒ 画面上读作"压扁成 2D + 锯齿"。缩放是等比的，比例没坏，但绝对尺寸太小了。
        /// </summary>
        private static void NormalizeMap(GameObject pcg)
        {
            Transform t = pcg.transform;
            // 旋转也归零：历史上有过 -90° 的父级旋转残留，会让整张图在画面里斜着。
            if (Quaternion.Angle(t.rotation, Quaternion.identity) > 0.05f)
            {
                Debug.Log("[沙盘布设] 地图原本带旋转 " + t.eulerAngles.ToString("F1") + "，已归零。");
                t.rotation = Quaternion.identity;
            }
            Vector3 before = t.localScale;
            if (t.parent != null) t.SetParent(null, true);
            if (Mathf.Abs(before.x - 1f) > 1e-4f ||
                Mathf.Abs(before.y - 1f) > 1e-4f ||
                Mathf.Abs(before.z - 1f) > 1e-4f)
            {
                t.localScale = Vector3.one;
            }
            Bounds b = BoundsOf(pcg);
            t.position = new Vector3(-b.center.x, 0f, -b.center.z);
            Debug.Log(string.Format(
                "[PCG] 地图归位：缩放 ×{0:F5} → ×1，水平居中；尺寸 {1:F1} × {2:F1} m，高差 {3:F2} m",
                before.x, b.size.x, b.size.z, b.size.y));
        }

        // ------------------------------------------------------------------ 由 Inspector 按钮调用
        public static void RunBuild(Snowrail.Map.SandboxSetDriver cfg)
        {
            Cfg = cfg;
            try { Build(); } finally { Cfg = null; }
        }

        public static void RunFixLight(Snowrail.Map.SandboxSetDriver cfg)
        {
            Cfg = cfg;
            try { FixLight(); } finally { Cfg = null; }
        }

        public static void RunRemoveAll()
        {
            Cfg = null;
            RemoveAll();
        }

        public static void RunNormalizeMap()
        {
            Cfg = null;
            GameObject pcg = FindPcg();
            if (pcg == null)
            {
                EditorUtility.DisplayDialog("沙盘布设", "场景里没找到 [PCG] 地图。", "好");
                return;
            }
            NormalizeMap(pcg);
        }

        /// <summary>相机归正：去掉滚转（画面不再歪）+ 俯角 + 装下全图。</summary>
        public static void RunFixCamera(Snowrail.Map.SandboxSetDriver cfg)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                EditorUtility.DisplayDialog("相机归正", "场景里没有 Main Camera。", "好");
                return;
            }
            GameObject pcg = FindPcg();
            if (pcg == null)
            {
                EditorUtility.DisplayDialog("相机归正", "场景里没找到 [PCG] 地图。", "好");
                return;
            }

            Bounds b = BoundsOf(pcg);
            float pitch = cfg != null ? cfg.cameraPitch : 55f;
            float pad = cfg != null ? cfg.cameraFramePadding : 1.12f;

            // 相机可能还挂在某个父物体下（早期 ⑬/⑤ 留下的 [CabinShake]）——
            // 父物体有旋转时，直接写 localRotation 一定是歪的。先摘到场景根。
            if (cam.transform.parent != null) cam.transform.SetParent(null, true);

            // 保留他手动转过的朝向（yaw），只把滚转（z）清零。
            Vector3 e = cam.transform.eulerAngles;
            float yaw = e.y;
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            float halfFov = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float needV = b.size.z * 0.5f * pad / Mathf.Tan(halfFov);
            float aspect = cam.aspect > 0.01f ? cam.aspect : 1.7778f;
            float needH = b.size.x * 0.5f * pad / Mathf.Tan(halfFov * aspect);
            float dist = Mathf.Max(needV, needH) + b.size.y * 0.5f;

            cam.transform.position = b.center - cam.transform.forward * dist;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, dist * 4f);

            EditorSceneDirty();
            Debug.Log(string.Format("[PCG] 相机归正：俯角 {0:F0}° / 朝向 {1:F1}° / 滚转 0° / 距离 {2:F1} m（地图 {3:F0}×{4:F0} m）",
                pitch, yaw, dist, b.size.x, b.size.z));
        }

        /// <summary>⑧ 天空：建/更新渐变天空盒，并挂到 RenderSettings.skybox。
        /// 只由 SandboxSetDriver 的 Inspector 按钮调用 —— 带参数的静态方法挂 MenuItem 会让 Unity 报
        /// "has invalid parameters. MenuCommand is the only optional supported parameter"。</summary>
        public static void RunFixSky(Snowrail.Map.SandboxSetDriver cfg)
        {
            Cfg = cfg;
            try
            {
                const string skyDir = "Assets/Materials/Sky";
                const string skyPath = "Assets/Materials/Sky/SkyGradient.mat";

                Shader sh = Shader.Find("Snowrail/SkyGradient");
                if (sh == null)
                {
                    Debug.LogError("[沙盘] 没找到 shader Snowrail/SkyGradient，检查 Assets/Shaders/SkyGradient.shader 是否存在");
                    return;
                }
                if (!AssetDatabase.IsValidFolder(skyDir)) AssetDatabase.CreateFolder("Assets/Materials", "Sky");

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                if (mat == null)
                {
                    mat = new Material(sh);
                    AssetDatabase.CreateAsset(mat, skyPath);
                }
                else
                {
                    mat.shader = sh;
                }

                mat.SetColor("_Zenith", cfg.skyZenith);
                mat.SetColor("_Horizon", cfg.skyHorizon);
                mat.SetColor("_Ground", cfg.skyGround);
                mat.SetColor("_GlowColor", cfg.sunGlowColor);
                mat.SetFloat("_GlowPower", cfg.sunGlowPower);
                mat.SetFloat("_GlowStrength", cfg.sunGlowStrength);
                mat.SetFloat("_HorizonSoft", cfg.horizonSoft);
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();

                RenderSettings.skybox = mat;
                Camera cam = Camera.main;
                if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;

                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
                Debug.Log("[沙盘] 天空已换成渐变天空盒（" + skyPath + "）；颜色取控制器上的字段，改完再点一次即可");
            }
            finally { Cfg = null; }
        }

        private static void FixLight()
        {
            // ① 关雾：场景文件里 m_Fog 一旦是 1，Unity 每次保存都会把它写回去，
            //    所以不能用文本改，必须在这里改 + 存盘，才不会再冒出来。
            RenderSettings.fog = false;
            RenderSettings.fogMode = FogMode.Linear;

            // ③ 环境光：场景里原本是 (0.1065, 0.1305, 0.18) —— 又暗又偏蓝，
            //    白材质被染成蓝灰（桌子发蓝就是这个原因）。这里换成中性灰，
            //    想要更暖就再点「③ 光照：沙盘暖光」。
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Cfg != null ? Cfg.ambientColor : new Color(0.40f, 0.40f, 0.40f);
            RenderSettings.ambientIntensity = Cfg != null ? Cfg.ambientIntensity : 1f;

            // ② 方向光：最亮的一盏当主光并开软阴影（之前两盏都是 Shadow Type = None，
            //    所以整张图没有明暗层次，看着像糊了一层灰雾）。
            Light[] lights = Object.FindObjectsOfType<Light>();
            Light main = null;
            string others = "";
            int disabled = 0;
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null || l.type != LightType.Directional) continue;
                if (main == null || l.intensity > main.intensity) main = l;
            }
            if (main != null)
            {
                main.shadows = LightShadows.Soft;
                main.shadowStrength = Cfg != null ? Cfg.shadowStrength : 0.85f;
                main.shadowBias = Cfg != null ? Cfg.shadowBias : 0.02f;
                main.shadowNormalBias = Cfg != null ? Cfg.shadowNormalBias : 0.2f;
                for (int i = 0; i < lights.Length; i++)
                {
                    Light l = lights[i];
                    if (l == null || l.type != LightType.Directional || l == main) continue;
                    if (Cfg == null || Cfg.disableExtraLights) l.enabled = false;
                    disabled++;
                    others += "  " + l.name + "(" + l.intensity.ToString("F2") + ")\n";
                }
            }

            EditorSceneDirty();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

            Debug.Log(string.Format("[PCG] 光照修复完成：雾已关；主光 = {0}（软阴影，强度 {1:F2}）；关掉多余方向光 {2} 盏{3}",
                main != null ? main.name : "(没找到方向光)",
                main != null ? main.intensity : 0f, disabled,
                disabled > 0 ? "：\n" + others : ""));
        }

        [MenuItem("Tools/Snowrail/沙盘布设/② 删掉沙盘布设", false, 61)]
        private static void RemoveAll()
        {
            GameObject pcg = FindPcg();
            int removed = RemoveRoot();
            if (pcg != null && pcg.transform.parent != null && pcg.transform.parent.name == RootName)
            {
                Vector3 wp = pcg.transform.position;
                Quaternion wr = pcg.transform.rotation;
                Vector3 ws = pcg.transform.lossyScale;
                Undo.SetTransformParent(pcg.transform, null, "摘出地图");
                pcg.transform.SetPositionAndRotation(wp, wr);
                pcg.transform.localScale = ws;
            }
            EditorSceneDirty();
            Debug.Log("[沙盘布设] 已删掉布设（" + removed + " 个物体）。");
        }

        // ------------------------------------------------------------------ ③
        [MenuItem("Tools/Snowrail/沙盘布设/③ 光照：沙盘暖光（按地图尺寸重调）", false, 62)]
        private static void WarmLight()
        {
            GameObject pcg = FindPcg();
            float mapW = 100f;
            if (pcg != null)
            {
                Bounds b = BoundsOf(pcg);
                if (b.size.x > 0.01f) mapW = b.size.x;
            }
            ApplyWarmLight(mapW);
            EditorSceneDirty();
            Debug.Log("[沙盘布设] 光照已改为沙盘暖光（地图宽 " + mapW.ToString("F1") + " m）。");
        }

        // ------------------------------------------------------------- 光照
        /// <summary>沙盘自己的暖光：一盏暖太阳 + 中性偏暖的环境光；雾按地图尺寸重标</summary>
        private static void ApplyWarmLight(float mapWidth)
        {
            Light sun = null;
            Light[] lights = Object.FindObjectsOfType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null || lights[i].type != LightType.Directional) continue;
                if (sun == null || lights[i].intensity > sun.intensity) sun = lights[i];
            }
            if (sun != null)
            {
                sun.color = new Color(1f, 0.945f, 0.865f);
                sun.intensity = 1.05f;
                sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
                sun.shadows = LightShadows.Soft;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.475f, 0.470f, 0.455f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.055f, 0.060f, 0.075f);
            }
        }

        // ------------------------------------------------------------- 道具
        /// <summary>装道具：优先用 Assets/Art/Meshes 里的 fbx 模型，其次 Prefabs/Landmarks 里的 prefab</summary>
        private static GameObject LoadPropModel(string name)
        {
            string[] paths =
            {
                MeshDir + "/" + name + ".fbx",
                PropDir + "/" + name + ".prefab",
                PropDir + "/" + name + ".fbx",
            };
            for (int i = 0; i < paths.Length; i++)
            {
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (go != null) return go;
            }
            return null;
        }

        private static int PlaceProp(Transform parent, string prefabName, Vector3 corner,
                                     float lx, float lz, float topY, Vector3 center, float scale)
        {
            GameObject prefab = LoadPropModel(prefabName);
            if (prefab == null) return 0;

            Vector3 pos = new Vector3(center.x + corner.x * lx * 1.02f, topY,
                                      center.z + corner.z * lz * 1.02f);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = prefabName;
            inst.transform.SetParent(parent, false);
            inst.transform.localScale = Vector3.one * scale;

            // 落到底面：把自己包围盒的底面对齐台面
            Bounds pb = BoundsOf(inst);
            float drop = pos.y - pb.min.y;
            inst.transform.position = new Vector3(pos.x, pb.center.y + drop, pos.z);

            // 朝向地图中心
            Vector3 look = new Vector3(center.x, inst.transform.position.y, center.z) - inst.transform.position;
            if (look.sqrMagnitude > 1e-4f) inst.transform.rotation = Quaternion.LookRotation(look);
            return 1;
        }

        // ------------------------------------------------------------- 工具
        private static int RemoveRoot()
        {
            int n = 0;
            GameObject go = GameObject.Find(RootName);
            while (go != null)
            {
                Undo.DestroyObjectImmediate(go);
                n++;
                go = GameObject.Find(RootName);
            }
            return n;
        }

        private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }


        /// <summary>木料统一观感：偏亮的暖木 + 低光滑度（否则后期量化会把暗色压成青灰）</summary>
        private static void ApplyWoodLook(Material m, Color color)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
        }
        private static Material LoadOrCreateMaterial(string name, Color color)
        {
            string path = MatDir + "/" + name + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                // 后期 ParchmentPost 会把暗色阶压到冷色（棕木 lum≈0.18 ⇒ 被映射成青灰），
                // 所以台面颜色必须现场对齐：偏亮的暖木 + 低光滑度，才不会读出"蓝蓝的"。
                ApplyWoodLook(existing, color);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Cabin");

            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            var m = new Material(sh);
            ApplyWoodLook(m, color);
            AssetDatabase.CreateAsset(m, path);
            AssetDatabase.SaveAssets();
            return m;
        }

        private static GameObject FindPcg()
        {
            GameObject pcg = GameObject.Find("[PCG]");
            if (pcg == null) pcg = GameObject.Find("PCG");
            if (pcg == null) pcg = GameObject.Find("PCG地形");
            return pcg;
        }

        private static Bounds BoundsOf(GameObject root)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = new Bounds(root.transform.position, Vector3.one);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                if (!has) { b = rs[i].bounds; has = true; } else b.Encapsulate(rs[i].bounds);
            }
            return b;
        }

        private static void EditorSceneDirty()
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
    }
}
