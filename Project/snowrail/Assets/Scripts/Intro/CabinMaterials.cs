// =============================================================================
//  CabinMaterials.cs —— 灰盒材质工厂（URP）
//  归属：Scripts/Intro/（开机界面表现层）
//
//  为什么单独一个文件：
//    "窗玻璃要透明"这件事不是"把颜色调淡"就行 —— URP/Lit 必须显式切换成
//    **Transparent 表面类型**（改 `_Surface`、`_Blend`、`_SrcBlend/_DstBlend/_ZWrite`
//    这四个属性 + 开关几个 keyword + 改 renderQueue）。用代码建材质时容易漏，
//    所以集中在这里，并由自检脚本检查产物（外面是写死的、没法断言）。
//
//  ⚠️ 注意：窗玻璃虽然透明，但**不阻挡阳光**是不可能的 —— 窗户在车厢侧墙上，
//     阳光是"穿过窗户"进来的；玻璃只影响"能不能看见外面"，不影响光路。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    public static class CabinMaterials
    {
        /// <summary>做一个不透明灰盒材质。</summary>
        public static Material Opaque(string name, Color color, bool emissive = false, float emissiveBoost = 2.2f)
        {
            var mat = NewMaterial(name);
            mat.renderQueue = -1;

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);   // 0 = Opaque
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);       // 0 = Alpha
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);

            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHATEST_ON");

            ApplyColor(mat, color);
            ApplySmoothness(mat, 0.15f);
            if (emissive) ApplyEmission(mat, color, emissiveBoost);

            return mat;
        }

        /// <summary>
        /// ★ 做一个【透明】材质（窗玻璃）。
        /// URP/Lit 的透明需要同时满足：`_Surface=1` + `_Blend=0(Alpha)` +
        /// `_SrcBlend=SrcAlpha` + `_DstBlend=OneMinusSrcAlpha` + `_ZWrite=0` +
        /// keyword `_SURFACE_TYPE_TRANSPARENT` + `renderQueue = 3000`。缺一个就还是不透。
        /// </summary>
        public static Material Transparent(string name, Color color, float smoothness = 0.85f)
        {
            var mat = NewMaterial(name);

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);        // 1 = Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);            // 0 = Alpha
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);          // 透明一般关深度写
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

            // 透明还要关掉"预乘 alpha"与"双面渲染"这类可能干扰的开关
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");   // 与 _SrcBlend = One 配套；这里先开，下面会按需关
            mat.DisableKeyword("_ALPHATEST_ON");

            // 标准 Alpha 混合（非预乘）—— 上面若开了预乘要关掉，否则会偏亮
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");

            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;   // 3000

            ApplyColor(mat, color);
            ApplySmoothness(mat, smoothness);

            return mat;
        }

        // ---------------------------------------------------------------------

        private static Material NewMaterial(string name)
        {
            // 优先 URP/Lit；找不到就退回内置 Standard（万一工程换回内置管线）
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            return new Material(shader) { name = name };
        }

        private static void ApplyColor(Material mat, Color c)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        private static void ApplySmoothness(Material mat, float v)
        {
            // URP/Lit 里光滑度可能叫 _Smoothness，也可能叫 _Glossiness（取决于版本/转换）
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", v);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", v);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        }

        private static void ApplyEmission(Material mat, Color c, float boost)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", c * boost);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
    }
}
