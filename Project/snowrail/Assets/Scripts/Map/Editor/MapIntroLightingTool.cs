//  MapIntroLightingTool.cs —— 把开场场景（intro-cabin）那套时刻光照搬到沙盘
//  用途：用户在「桌面沙盘」上要看的是同一个世界（intro 的桌面 = 沙盘的放大版），
//       所以光照不另调一套，直接取 IntroLightingProfile 的曲线。
//  数值全部来自 IntroLightingProfile（纯逻辑，无场景依赖），本文件不另抄一份。
//  菜单：Tools/Snowrail/地图 PCG/氛围：开场同款（时刻）
using Snowrail.Intro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.Map.EditorTools
{
    public static class MapIntroLightingTool
    {
        // ---- 可调标定（改这里就行） ----
        // intro 是室内（窗光透进来），沙盘是室外大场景 ⇒ 太阳给足、环境光略降。
        private const float SunScale = 1.45f;
        private const float AmbientScale = 0.90f;

        // 雾：按沙盘尺度重算（地图约 110 x 94 米，相机离格面约 28~30 米）。
        // intro 的 10~200 米是小屋尺度，照抄会糊成一片白。
        private const float FogMaxAmount = 0.45f;

        [MenuItem("Tools/Snowrail/地图 PCG/氛围：开场同款（09:00 上午）", false, 60)]
        private static void ApplyMorning() { Apply(9f); }

        [MenuItem("Tools/Snowrail/地图 PCG/氛围：开场同款（13:00 正午）", false, 61)]
        private static void ApplyNoon() { Apply(13f); }

        [MenuItem("Tools/Snowrail/地图 PCG/氛围：开场同款（17:30 傍晚）", false, 62)]
        private static void ApplyDusk() { Apply(17.5f); }

        private static void Apply(float hour)
        {
            IntroLightingState st = IntroLightingProfile.Evaluate(hour);

            bool anySun = ApplySun(st);
            ApplyAmbient(st);
            Color sky = ApplySky(st);

            EditorSceneMarkDirty();
            Debug.Log(string.Format(
                "[PCG] 已套用开场同款光照（{0:F1} 点）：太阳 {1:F2} / 环境 {2:F2} / 天光 ({3:F2},{4:F2},{5:F2}){6}",
                hour, st.SunIntensity * SunScale, st.AmbientIntensity * AmbientScale,
                sky.r, sky.g, sky.b,
                anySun ? "" : "（场景里没找到方向光，太阳没写）"));

            // 多盏方向光会让画面比 profile 亮一截 —— 明说没动它们，由他决定删不删。
            string others = ListOtherDirectionals();
            if (others.Length > 0)
            {
                Debug.Log("[PCG] 场景里还有其它方向光（本次没动，会额外加亮）：" + others +
                          "  —— 想严格对齐开场，请把它们删掉或强度改 0。");
            }
        }

        /// <summary>列出除主太阳之外的方向光，格式「名字(强度)」。</summary>
        private static string ListOtherDirectionals()
        {
            Light sun = FindSun();
            var sb = new System.Text.StringBuilder();
            Light[] all = Object.FindObjectsOfType<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                Light l = all[i];
                if (l == null || l == sun || l.type != LightType.Directional) continue;
                if (sb.Length > 0) sb.Append("、");
                sb.Append(l.name).Append("(").Append(l.intensity.ToString("F2")).Append(")");
            }
            return sb.ToString();
        }

        /// <summary>方向光：只写强度/颜色/朝向，不新建对象。</summary>
        private static bool ApplySun(IntroLightingState st)
        {
            Light sun = FindSun();
            if (sun == null) return false;

            Undo.RecordObject(sun, "套用开场同款光照");
            sun.type = LightType.Directional;
            sun.intensity = st.SunIntensity * SunScale;
            sun.color = ToColor(st.SunColor);
            // 太阳在场景里常带暖黄，那是我们自己的设定；这里取 profile 的色温。
            sun.useColorTemperature = false;

            // 光的「来向」= (SunDirX, SunDirY, SunDirZ)；方向光 forward 是行进方向，故取反
            Vector3 fromDir = new Vector3(st.SunDirX, st.SunDirY, st.SunDirZ);
            if (fromDir.sqrMagnitude < 1e-8f) fromDir = Vector3.up;
            sun.transform.rotation = Quaternion.LookRotation(-fromDir.normalized, Vector3.up);

            EditorUtility.SetDirty(sun);
            return true;
        }

        private static void ApplyAmbient(IntroLightingState st)
        {
            // intro 用的是 Flat：环境光就是一个纯色，靠 intensity 调亮度。
            RenderSettings.ambientMode = AmbientMode.Flat;
            Color c = ToColor(st.AmbientColor) * Mathf.Max(0.10f, st.AmbientIntensity * AmbientScale);
            RenderSettings.ambientLight = c;
        }

        /// <summary>天光：把相机背景刷成 profile 的天空色（intro 也是这么做的，不用天空盒）。</summary>
        private static Color ApplySky(IntroLightingState st)
        {
            RgbF s = IntroLightingProfile.SkyColor(st);
            Color sky = new Color(s.R, s.G, s.B, 1f);

            RenderSettings.skybox = null;   // 没有天空盒 ⇒ 背景色才是真正的天空
            Camera cam = Camera.main;
            if (cam != null)
            {
                Undo.RecordObject(cam, "套用开场同款光照");
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = sky;
                EditorUtility.SetDirty(cam);
            }
            return sky;
        }


        /// <summary>场景里的主方向光：优先叫 SunLight 的，其次最亮的那盏。</summary>
        private static Light FindSun()
        {
            Light best = null;
            float bestScore = float.MinValue;
            Light[] all = Object.FindObjectsOfType<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                Light l = all[i];
                if (l == null || l.type != LightType.Directional) continue;
                float score = l.intensity + (l.name == "SunLight" ? 10f : 0f);
                if (score > bestScore) { bestScore = score; best = l; }
            }
            return best;
        }

        private static Color ToColor(RgbF c) { return new Color(c.R, c.G, c.B, 1f); }

        private static void EditorSceneMarkDirty()
        {
            // 让改动进 Undo / 标记场景待保存（他改完直接 Ctrl+S 就行）
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
    }
}
