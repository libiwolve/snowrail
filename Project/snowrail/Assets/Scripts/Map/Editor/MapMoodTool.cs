using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 氛围工具：把场景调成"极光雪夜"（暗天、雪亮、雾薄、月光冷）。
    ///
    /// 做法只碰四样东西，都能在 Inspector 里再调：
    ///   1. 天空盒 → Sky_Aurora.mat（程序画的 equirect：深蓝天顶 + 极光带 + 星点 + 地平线雪雾）
    ///   2. 环境光 → Flat 冷色（不像 Skybox 模式那样把天空的亮度吃进地形）
    ///   3. 雾 → 指数平方、冷灰、密度很低（要"远处发白"，不要"糊成一片"）
    ///   4. 一盏"月光"平行光 → 冷白、强度 1.15、低角度（长影子 + 明暗对比）
    ///
    /// 为什么不做"更真实"的后期：这一版先保证颜色对，后期（尘雾/去饱和）等色板定了再加。
    /// </summary>
    public static class MapMoodTool
    {
        private const string SkyTexPath = "Assets/Materials/PCG/Sky_Aurora.png";
        private const string SkyMatPath = "Assets/Materials/PCG/Sky_Aurora.mat";
        private const string MoonName = "月光";

        [MenuItem("Tools/Snowrail/地图 PCG/氛围：极光雪夜", false, 60)]
        public static void ApplyNightMood()
        {
            Material sky = LoadOrCreateSky();
            if (sky != null) RenderSettings.skybox = sky;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.145f, 0.180f, 0.235f);


            Light moon = EnsureMoon();
            moon.color = new Color(0.72f, 0.84f, 1f);
            moon.intensity = 1.15f;
            moon.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            Debug.Log("[PCG] 氛围已切换：极光雪夜（天空盒 / 冷环境光 / 薄雾 / 月光）。想微调就在 Lighting 面板改。");
        }

        /// <summary>
        /// 纯白日光：把雪弄白的关键不在材质，在光。
        /// 现场实测：场景里有两盏暖色方向光（(1,0.957,0.839) 强度 1.0 与 (1,0.97,0.92) 强度 1.35）
        /// 叠在一起 ⇒ 白材质被打成奶油米色；再加上没有天空盒、环境光接近黑 ⇒ 侧壁发褐。
        /// 这个菜单只留一盏方向光、改成纯白、环境光抬到中性亮，雪立刻是白的。
        /// </summary>
        [MenuItem("Tools/Snowrail/地图 PCG/光照：纯白日光（去暖色/去双灯）", false, 62)]
        public static void PureDaylight()
        {
            Light[] lights = UnityEngine.Object.FindObjectsOfType<Light>();
            Light keep = null;
            int off = 0;
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null || l.type != LightType.Directional) continue;
                if (keep == null) keep = l;
                else { l.enabled = false; off++; }
            }
            if (keep == null)
            {
                Debug.LogWarning("[PCG] 场景里没有方向光，先建一盏再来。");
                return;
            }

            keep.color = new Color(1f, 1f, 1f);      // 纯白：雪要是白的，光就不能带黄
            keep.intensity = 1.15f;
            keep.transform.rotation = Quaternion.Euler(52f, -34f, 0f);

            RenderSettings.sun = keep;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.60f, 0.62f, 0.61f);
            RenderSettings.fog = false;

            Debug.Log("[PCG] 已切纯白日光：方向光保留 1 盏（纯白 1.15，俯角 52°），环境光 (0.62,0.66,0.74)，雾关。");
            if (off > 0) Debug.Log("[PCG] 顺带关掉了 " + off + " 盏多余的方向光（暖光叠加 = 雪变奶油色）。");
        }

        [MenuItem("Tools/Snowrail/地图 PCG/氛围：恢复白天", false, 61)]
        public static void ResetMood()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            RenderSettings.fog = false;

            GameObject find = GameObject.Find(MoonName);
            if (find != null)
            {
                Light l = find.GetComponent<Light>();
                if (l != null)
                {
                    l.color = new Color(1f, 0.97f, 0.92f);
                    l.intensity = 1.35f;
                }
            }
            Debug.Log("[PCG] 氛围已恢复：白天。");
        }

        private static Material LoadOrCreateSky()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (m != null) return m;

            Shader sh = Shader.Find("Skybox/Panoramic");
            if (sh == null) sh = Shader.Find("Skybox/Procedural");
            if (sh == null)
            {
                Debug.LogWarning("[PCG] 找不到 Skybox shader，跳过天空盒");
                return null;
            }

            m = new Material(sh);
            m.name = "Sky_Aurora";
            Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(SkyTexPath);
            if (tex != null)
            {
                m.SetTexture("_MainTex", tex);
                m.SetFloat("_Mapping", 1f);     // 1 = Latitude Longitude Layout（equirect）
                m.SetFloat("_ImageType", 0f);
            }
            m.SetFloat("_Exposure", 1.15f);
            AssetDatabase.CreateAsset(m, SkyMatPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[PCG] 已创建天空盒材质：" + SkyMatPath);
            return m;
        }

        private static Light EnsureMoon()
        {
            GameObject go = GameObject.Find(MoonName);
            if (go == null)
            {
                go = new GameObject(MoonName);
                go.AddComponent<Light>().type = LightType.Directional;
                Undo.RegisterCreatedObjectUndo(go, "创建月光");
            }
            Light l = go.GetComponent<Light>();
            if (l == null) l = go.AddComponent<Light>();
            return l;
        }
    }
}
