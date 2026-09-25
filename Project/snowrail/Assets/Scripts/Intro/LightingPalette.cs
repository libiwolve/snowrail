// =============================================================================
//  LightingPalette.cs —— 光照共用的颜色工具（纯逻辑，不依赖 UnityEngine）
//  归属：Core/Lighting/（中立层）
//
//  为什么单独抽出来：
//    工程里现在有**两套光照曲线**，各自服务一个场景，互不影响：
//      · 主场景沙盘 → Core/Interior/LightingProfile.cs（煤油灯代替光影）
//      · 开始界面   → Core/Intro/IntroLightingProfile.cs（车窗外真实阳光）
//    但两套都要"色温 → RGB"这件小事。若各自定义一份 RgbF，同时 `using` 两个
//    命名空间就会**类型歧义**（编译器报 CS0104）。所以把颜色工具放到中立层共用。
//
//  ⚠️ 本文件不依赖 UnityEngine —— 可被 dotnet 独立编译并跑断言。
// =============================================================================
using System;

namespace Snowrail.Intro
{
    /// <summary>线性 RGB（0~1）。纯逻辑侧不用 UnityEngine.Color，便于独立编译与断言。</summary>
    public struct RgbF
    {
        public float R, G, B;

        public RgbF(float r, float g, float b) { R = r; G = g; B = b; }

        public override string ToString() => $"({R:0.###},{G:0.###},{B:0.###})";

        /// <summary>给人看的十六进制写法，如 "#ffd9a0"（超界会被夹到 0~1）。</summary>
        public string ToHex()
        {
            int r = (int)Math.Round(Clamp01(R) * 255f);
            int g = (int)Math.Round(Clamp01(G) * 255f);
            int b = (int)Math.Round(Clamp01(B) * 255f);
            return $"#{r:x2}{g:x2}{b:x2}";
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>颜色 / 色温的换算工具。</summary>
    public static class LightingPalette
    {
        /// <summary>
        /// 色温（K）→ 线性 RGB，各分量 0~1（Tanner Helland 近似）。
        /// 1000K ≈ 烛火橙红，5600~6500K ≈ 正白，10000K ≈ 冷蓝。
        /// </summary>
        public static RgbF KelvinToRgb(float kelvin)
        {
            float t = Math.Min(40000f, Math.Max(1000f, kelvin)) / 100f;

            float r, g, b;

            if (t <= 66f) r = 255f;
            else r = 329.698727446f * (float)Math.Pow(t - 60f, -0.1332047592f);

            if (t <= 66f) g = 99.4708025861f * (float)Math.Log(t) - 161.1195681661f;
            else g = 288.1221695283f * (float)Math.Pow(t - 60f, -0.0755148492f);

            if (t >= 66f) b = 255f;
            else if (t <= 19f) b = 0f;
            else b = 138.5177312231f * (float)Math.Log(t - 10f) - 305.0447927307f;

            return new RgbF(Clamp01(r / 255f), Clamp01(g / 255f), Clamp01(b / 255f));
        }

        /// <summary>两个颜色按 t（0~1）线性插值。</summary>
        public static RgbF Lerp(RgbF a, RgbF b, float t)
        {
            t = Clamp01(t);
            return new RgbF(
                a.R + (b.R - a.R) * t,
                a.G + (b.G - a.G) * t,
                a.B + (b.B - a.B) * t);
        }

        /// <summary>按强度缩放颜色（不改色相）。</summary>
        public static RgbF Scale(RgbF c, float k) => new RgbF(c.R * k, c.G * k, c.B * k);

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
