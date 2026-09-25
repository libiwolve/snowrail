// =============================================================================
//  LightingProfile.cs —— ★ 时间 → 光照 的映射（唯一数据源）
//  归属：Core/Interior（公共骨架）。对应 Assets/Docs/IntroCabin.md。
//
//  为什么单独一个文件、为什么纯逻辑：
//    美术规范 ArtBible-v3 有一条硬约束：「时间 = 地图明暗，光照方向/色温/明度必须
//    跨地图、牌桌、车厢 RPG 三处统一」。统一的前提是**三处读同一份曲线**。
//    所以曲线放在 Core（谁都能读），Unity 侧只负责"把算出来的数丢给灯"。
//
//  ⚠️ 本文件刻意【不依赖 UnityEngine】——可以 dotnet 独立编译并跑断言：
//     曲线单调性、24h 首尾连续、色温合理、光位确实在"左上"。
//     因此颜色一律用裸 float（R/G/B 三个 0~1 字段），不要引入 Color。
//
//  单位约定：
//    - 时刻：0~24 的小时数（WorldState.HourOfDay）
//    - 强度：0~1 的归一化值，Unity 侧再乘各自的"最大强度"（便于美术调总亮度）
//    - 色温：开尔文（K）
// =============================================================================
using System;
using System.Collections.Generic;
using System.Text;
// RgbF / 色温换算在 Snowrail.Intro（LightingPalette.cs），本文件同命名空间，无需 using

namespace Snowrail.Intro
{
    /// <summary>一个时刻的完整光照配方。</summary>
    public struct LightingKeyframe
    {
        /// <summary>时刻（0~24）。</summary>
        public float Hour;

        /// <summary>日照强度（归一化）。夜里 = 0（车厢内本来就看不到太阳，用窗光近似）。</summary>
        public float SunIntensity;
        /// <summary>日照色温（K）。</summary>
        public float SunKelvin;
        /// <summary>日照方向向量（指向"光从哪来"）。由 <see cref="LightingProfile.SunDirection"/> 按几何推导，这里只存垂直分量。</summary>
        public float SunElevation;

        /// <summary>煤油灯强度（归一化，1 = 最亮）。</summary>
        public float LampIntensity;
        /// <summary>煤油灯色温（K）。</summary>
        public float LampKelvin;

        /// <summary>环境光（天光/反射）颜色。</summary>
        public RgbF Ambient;
        /// <summary>环境光强度（归一化）。</summary>
        public float AmbientIntensity;

        /// <summary>这一段的表情标签，用于 UI/日志（如"黄昏"）。</summary>
        public string Label;

        public LightingKeyframe(float hour, float sunIntensity, float sunKelvin, float sunElevation,
                                float lampIntensity, float lampKelvin,
                                RgbF ambient, float ambientIntensity, string label)
        {
            Hour = hour;
            SunIntensity = sunIntensity;
            SunKelvin = sunKelvin;
            SunElevation = sunElevation;
            LampIntensity = lampIntensity;
            LampKelvin = lampKelvin;
            Ambient = ambient;
            AmbientIntensity = ambientIntensity;
            Label = label;
        }
    }

    /// <summary>某一时刻算出来的、可以直接丢给灯的完整状态。</summary>
    public struct LightingState
    {
        public float Hour;
        public string Label;

        /// <summary>日照（窗光）方向：单位向量，"光从哪来"。</summary>
        public float SunDirX, SunDirY, SunDirZ;
        public float SunIntensity;
        public RgbF SunColor;

        /// <summary>煤油灯（主光位）。位置在 <see cref="LightingProfile.LampLocalPosition"/>。</summary>
        public float LampIntensity;
        public RgbF LampColor;

        public RgbF AmbientColor;
        public float AmbientIntensity;

        /// <summary>给日志/调试面板用的一行摘要。</summary>
        public string OneLine()
        {
            return $"{Label} {Hour:00.0}h  日照 {SunIntensity:0.00} {SunColor.ToHex()}  " +
                   $"灯 {LampIntensity:0.00} {LampColor.ToHex()}  环境 {AmbientIntensity:0.00}";
        }
    }

    /// <summary>
    /// ★ 开场列车长室的光照曲线。
    ///
    /// 设计要点（都对应规范里的要求）：
    ///  ① **一个实体光源**：桌上左上角的煤油灯。它的**位置**已经是几何事实（CabinLayout），
    ///     它的**强度与色温**随时间走；夜里它成为唯一可读光源。
    ///  ② **日照方向由几何推导**，不写死：方向 = 归一化(煤油灯位置 − 沙盘地图锚点)，
    ///     垂直分量由 keyframe 的 SunElevation 控制。所以"光从左上打来"是能断言的，
    ///     挪一下灯的位置，光照方向自动跟着变 —— 不会出现"数据说左上、画面从右上"。
    ///  ③ **暗做在光照层**：底图明度不动（规范硬要求），夜里变暗全部由这里的强度和色温承担。
    ///  ④ 色温一律用开尔文：现实世界的色温曲线本身就能给出"暖→冷"的正确手感，
    ///     比手调 RGB 更不容易调脏。
    /// </summary>
    public static class LightingProfile
    {
        // ---------------------------------------------------------------------
        //  ★ 关键帧表 —— 要调"一天的光长什么样"，只改这张表
        // ---------------------------------------------------------------------
        //  读法：Hour 时刻 = 这一行的配方。相邻两帧之间线性插值。
        //  24h 之外的 wrap：最后一帧(23) 与第一帧(0, 通过 +24 回绕) 之间也插值，保证日夜连续。
        public static readonly LightingKeyframe[] Keyframes =
        {
            //  ★ 2026-09-20 用户设定：模拟偏北极区域 → 8 点才基本天亮、18 点基本落日。
            //    白天窗口收窄到 8:00~18:00；夜里(18~次日 8)日照恒 0，只靠煤油灯。
            //  Hour   日照强  日照K   仰角    灯强   灯K     环境光              环境强   标签
            new LightingKeyframe( 0f, 0.00f, 4200f, 0.55f, 0.85f, 2100f, new RgbF(0.16f,0.19f,0.28f), 0.16f, "深夜"),
            new LightingKeyframe( 3f, 0.00f, 4200f, 0.55f, 0.80f, 2100f, new RgbF(0.16f,0.19f,0.28f), 0.16f, "深夜"),
            new LightingKeyframe( 6f, 0.00f, 4200f, 0.55f, 0.70f, 2050f, new RgbF(0.20f,0.22f,0.32f), 0.18f, "深夜"),
            new LightingKeyframe( 8f, 0.30f, 3400f, 0.40f, 0.38f, 2000f, new RgbF(0.40f,0.42f,0.54f), 0.34f, "清晨"),
            new LightingKeyframe(10f, 0.60f, 5000f, 0.35f, 0.12f, 1950f, new RgbF(0.58f,0.62f,0.72f), 0.46f, "上午"),
            new LightingKeyframe(13f, 0.88f, 5600f, 0.30f, 0.06f, 1900f, new RgbF(0.66f,0.70f,0.78f), 0.52f, "正午"),
            new LightingKeyframe(15f, 0.52f, 4900f, 0.35f, 0.18f, 2000f, new RgbF(0.58f,0.60f,0.68f), 0.44f, "午后"),
            new LightingKeyframe(17f, 0.22f, 3600f, 0.42f, 0.45f, 2050f, new RgbF(0.42f,0.40f,0.46f), 0.32f, "日落"),
            new LightingKeyframe(18f, 0.04f, 2800f, 0.50f, 0.75f, 2100f, new RgbF(0.26f,0.24f,0.32f), 0.22f, "黄昏"),
            new LightingKeyframe(19f, 0.00f, 4200f, 0.55f, 0.85f, 2100f, new RgbF(0.16f,0.19f,0.28f), 0.16f, "入夜"),
            new LightingKeyframe(21f, 0.00f, 4200f, 0.55f, 1.00f, 2150f, new RgbF(0.16f,0.19f,0.28f), 0.16f, "深夜"),
            new LightingKeyframe(23f, 0.00f, 4200f, 0.55f, 0.90f, 2100f, new RgbF(0.16f,0.19f,0.28f), 0.16f, "深夜"),
        };

        // ---------------------------------------------------------------------
        //  几何派生：光位 / 方向
        // ---------------------------------------------------------------------

        /// <summary>
        /// ★ "左上"的定义（同时也是 Unity 里相机的朝向约定）：
        ///   相机站在车厢【门口一侧】(z = +)，朝车头 (−Z) 俯视桌面 55°。
        ///   在这个约定下：
        ///     · 屏幕的「上」（画面更远）= 世界 −Z  → 所以"左上角"= (−X, −Z)
        ///     · 屏幕的「左」         = 世界 −X
        ///   煤油灯就放在沙盘地图锚点的 (−X, +Z) 外侧，于是"光从左上打来"
        ///   不是一句约定，而是 <see cref="CabinLayout.Validate"/> 能断言的几何事实。
        /// </summary>
        public const string ViewConvention =
            "相机在车厢门口(z=+)朝车头(-Z)俯视；屏幕上方 = 世界 -Z，屏幕左方 = 世界 -X；" +
            "故沙盘地图的「左上角」= (x<0, z<0)，煤油灯位于 (x 更小, z 更大) 的左后角。";

        /// <summary>
        /// 煤油灯相对沙盘地图锚点的水平方向（单位向量，指向"从锚点望向灯"）。
        /// 日照方向就由它得到 —— 灯挪了，光的方向自动跟着挪。
        /// </summary>
        public static void LampHorizontalDirection(out float dx, out float dz, List<CabinItem> items = null)
        {
            var list = items ?? CabinLayout.BuildItems();
            var lamp = CabinLayout.PrimaryLight(list);
            var anchor = CabinLayout.MapAnchor(list);

            dx = 0f; dz = 1f;
            if (lamp == null || anchor == null) return;

            dx = lamp.Box.CenterX - anchor.Box.X;
            dz = lamp.Box.CenterZ - anchor.Box.Z;

            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-6f) { dx = 0f; dz = 1f; return; }
            dx /= len; dz /= len;
        }

        /// <summary>煤油灯【灯体】的位置（灰盒盒子的中心）。</summary>
        public static void LampLocalPosition(out float x, out float y, out float z, List<CabinItem> items = null)
        {
            var list = items ?? CabinLayout.BuildItems();
            var lamp = CabinLayout.PrimaryLight(list);
            if (lamp == null) { x = 0f; y = CabinLayout.TableTopY; z = 0f; return; }
            x = lamp.Box.CenterX;
            y = lamp.Box.CenterY;
            z = lamp.Box.CenterZ;
        }

        /// <summary>点光比灯体中心高多少（米）。0 = 放回灯芯内部（需要透明灯罩，否则光出不来）。</summary>
        public const float LampLightRise = 0.16f;

        /// <summary>点光朝沙盘地图中心偏移多少（米）。</summary>
        public const float LampLightTiltTowardMap = 0.10f;

        /// <summary>
        /// ★ 煤油灯【点光】的摆放位置 —— **刻意与灯体位置分开**。
        ///
        /// ⚠️ 2026-09-18 修复（用户实测"挑时间后光线没有变化"的主因）：
        ///   原来点光被摆在灯体中心，而灯体是一个**不透明**的盒子（灰盒阶段还没有玻璃灯罩），
        ///   于是点光被关在盒子内部，只照亮盒子内壁，**照不到桌面和沙盘** ——
        ///   所以时间再怎么变，画面几乎不动。
        ///   正解：把点光提到灯体【上方】一点（真实煤油灯的火苗本来就在灯罩开口处），
        ///   并朝桌面中心稍微偏移，让它真的照到沙盘。
        ///   等灯罩有了透明材质，把 <see cref="LampLightRise"/> 调回 0 就能放回灯芯。
        /// </summary>
        public static void LampLightPosition(out float x, out float y, out float z, List<CabinItem> items = null)
        {
            var list = items ?? CabinLayout.BuildItems();
            var lamp = CabinLayout.PrimaryLight(list);
            var anchor = CabinLayout.MapAnchor(list);

            if (lamp == null)
            {
                x = 0f;
                y = CabinLayout.TableTopY + LampLightRise;
                z = 0f;
                return;
            }

            x = lamp.Box.CenterX;
            y = lamp.Box.CenterY + LampLightRise;
            z = lamp.Box.CenterZ;

            if (anchor != null && LampLightTiltTowardMap > 0f)
            {
                float dx = anchor.Box.X - lamp.Box.CenterX;
                float dz = anchor.Box.Z - lamp.Box.CenterZ;
                float len = (float)Math.Sqrt(dx * dx + dz * dz);
                if (len > 1e-4f)
                {
                    x += dx / len * LampLightTiltTowardMap;
                    z += dz / len * LampLightTiltTowardMap;
                }
            }
        }

        /// <summary>
        /// 由"水平方向 + 仰角"算出日照方向向量（单位向量，"光从哪来"）。
        /// elevation = 0 → 几乎水平；1 → 几乎正上方。
        /// </summary>
        public static void SunDirection(float elevation, out float sx, out float sy, out float sz,
                                       List<CabinItem> items = null)
        {
            LampHorizontalDirection(out float hx, out float hz, items);

            float e = Math.Min(1f, Math.Max(0f, elevation));
            // 仰角映射：e=0 → 12°（斜射，长影），e=1 → 78°（近顶光，短影）
            float angleDeg = 12f + e * 66f;
            float rad = angleDeg * (float)Math.PI / 180f;

            float horizontal = (float)Math.Cos(rad);
            sy = (float)Math.Sin(rad);
            sx = hx * horizontal;
            sz = hz * horizontal;
        }

        // ---------------------------------------------------------------------
        //  求值
        // ---------------------------------------------------------------------

        /// <summary>取某个时刻的完整光照状态。任意 hour（含负数/超 24）都会被回绕到 0~24。</summary>
        public static LightingState Evaluate(float hour, List<CabinItem> items = null)
        {
            float h = Wrap24(hour);
            var kf = Interpolate(h);

            var st = new LightingState();
            st.Hour = h;
            st.Label = kf.Label;

            SunDirection(kf.SunElevation, out st.SunDirX, out st.SunDirY, out st.SunDirZ, items);

            st.SunIntensity = Clamp01(kf.SunIntensity);
            st.SunColor = KelvinToRgb(kf.SunKelvin);

            st.LampIntensity = Clamp01(kf.LampIntensity);
            st.LampColor = KelvinToRgb(kf.LampKelvin);

            st.AmbientColor = kf.Ambient;
            st.AmbientIntensity = Clamp01(kf.AmbientIntensity);

            return st;
        }

        /// <summary>把任意小时数回绕到 [0,24)。</summary>
        public static float Wrap24(float hour)
        {
            float h = hour % 24f;
            if (h < 0f) h += 24f;
            return h;
        }

        /// <summary>"08:30" 这种给人看的写法。分钟四舍五入到分钟位。</summary>
        public static string FormatClock(float hour)
        {
            float h = Wrap24(hour);
            int totalMin = (int)Math.Round(h * 60f) % (24 * 60);
            int hh = totalMin / 60;
            int mm = totalMin % 60;
            return $"{hh:00}:{mm:00}";
        }

        /// <summary>在关键帧表里按时刻插值（支持跨 24h 回绕）。</summary>
        public static LightingKeyframe Interpolate(float hour)
        {
            var kfs = Keyframes;
            float h = Wrap24(hour);

            // 关键帧表按 Hour 升序排列（构造时保证）
            for (int i = 0; i < kfs.Length - 1; i++)
            {
                var a = kfs[i];
                var b = kfs[i + 1];
                if (h >= a.Hour && h <= b.Hour)
                {
                    float span = b.Hour - a.Hour;
                    float t = span <= 1e-6f ? 0f : (h - a.Hour) / span;
                    return Lerp(a, b, t);
                }
            }

            // 落在最后一帧之后 → 与"第一帧 + 24h"回绕插值
            var last = kfs[kfs.Length - 1];
            var first = kfs[0];
            float wrapSpan = (first.Hour + 24f) - last.Hour;
            float tw = wrapSpan <= 1e-6f ? 0f : (h - last.Hour) / wrapSpan;
            return Lerp(last, first, tw);
        }

        private static LightingKeyframe Lerp(LightingKeyframe a, LightingKeyframe b, float t)
        {
            var r = new LightingKeyframe(
                a.Hour + (b.Hour - a.Hour) * t,
                a.SunIntensity + (b.SunIntensity - a.SunIntensity) * t,
                a.SunKelvin + (b.SunKelvin - a.SunKelvin) * t,
                a.SunElevation + (b.SunElevation - a.SunElevation) * t,
                a.LampIntensity + (b.LampIntensity - a.LampIntensity) * t,
                a.LampKelvin + (b.LampKelvin - a.LampKelvin) * t,
                new RgbF(
                    a.Ambient.R + (b.Ambient.R - a.Ambient.R) * t,
                    a.Ambient.G + (b.Ambient.G - a.Ambient.G) * t,
                    a.Ambient.B + (b.Ambient.B - a.Ambient.B) * t),
                a.AmbientIntensity + (b.AmbientIntensity - a.AmbientIntensity) * t,
                t < 0.5f ? a.Label : b.Label);
            return r;
        }

        // ---------------------------------------------------------------------
        //  色温 → RGB：见 LightingPalette（Snowrail.Intro，本文件同命名空间）
        //  （主沙盘与开始界面两套曲线共用，避免各定义一份 RgbF 造成类型歧义）
        // ---------------------------------------------------------------------

        /// <summary>色温（K）转线性 RGB。转发到共用色板。</summary>
        public static RgbF KelvinToRgb(float kelvin) => LightingPalette.KelvinToRgb(kelvin);

        // ---------------------------------------------------------------------
        //  自检
        // ---------------------------------------------------------------------

        /// <summary>
        /// ★ 曲线自检（无需 Unity）。检查：
        ///   ① 关键帧按时刻升序、覆盖整天
        ///   ② 任意时刻都算得出来（24h 回绕连续，无跳变）
        ///   ③ 光位确实在沙盘地图的"左上"（x 更小、z 更大）
        ///   ④ 日出日落方向确实随时刻改变（不是常数）
        ///   ⑤ 色温都在合理区间（1000~10000K），颜色分量都在 0~1
        ///   ⑥ 灯在夜里比白天亮（"暗做在光照层"的手感前提）
        /// </summary>
        public static List<CabinLayout.LayoutIssue> Validate(List<CabinItem> items = null)
        {
            var list = items ?? CabinLayout.BuildItems();
            var issues = new List<CabinLayout.LayoutIssue>();
            var kfs = Keyframes;

            // ---- ① 升序 + 覆盖 ----
            for (int i = 0; i < kfs.Length; i++)
            {
                if (kfs[i].Hour < 0f || kfs[i].Hour >= 24f)
                    issues.Add(new CabinLayout.LayoutIssue("ERROR", $"关键帧 #{i} 的时刻 {kfs[i].Hour} 不在 [0,24) 内"));
                if (i > 0 && kfs[i].Hour <= kfs[i - 1].Hour)
                    issues.Add(new CabinLayout.LayoutIssue("ERROR",
                        $"关键帧时刻必须严格升序：#{i - 1}={kfs[i - 1].Hour} → #{i}={kfs[i].Hour}"));
            }
            if (kfs.Length < 4)
                issues.Add(new CabinLayout.LayoutIssue("ERROR", $"关键帧太少（{kfs.Length} 个），一天的光不会有层次"));

            // ---- ② 全天连续可算 + 无跳变 ----
            float prevLamp = float.NaN;
            float prevSun = float.NaN;
            for (float h = 0f; h < 24f; h += 0.25f)
            {
                var st = Evaluate(h, list);
                Check01(st.SunIntensity, "SunIntensity", h, issues);
                Check01(st.LampIntensity, "LampIntensity", h, issues);
                Check01(st.AmbientIntensity, "AmbientIntensity", h, issues);
                CheckRgb(st.SunColor, "SunColor", h, issues);
                CheckRgb(st.LampColor, "LampColor", h, issues);

                float len = (float)Math.Sqrt(st.SunDirX * st.SunDirX + st.SunDirY * st.SunDirY + st.SunDirZ * st.SunDirZ);
                if (Math.Abs(len - 1f) > 1e-3f)
                    issues.Add(new CabinLayout.LayoutIssue("ERROR", $"{h:0.##}h 的日照方向不是单位向量（长度 {len:0.####}）"));

                if (!float.IsNaN(prevLamp) && Math.Abs(st.LampIntensity - prevLamp) > 0.20f)
                    issues.Add(new CabinLayout.LayoutIssue("ERROR",
                        $"灯光强度在 {h:0.##}h 处跳变过大（{prevLamp:0.###} → {st.LampIntensity:0.###}）—— 曲线可能断开"));
                if (!float.IsNaN(prevSun) && Math.Abs(st.SunIntensity - prevSun) > 0.20f)
                    issues.Add(new CabinLayout.LayoutIssue("ERROR",
                        $"日照强度在 {h:0.##}h 处跳变过大（{prevSun:0.###} → {st.SunIntensity:0.###}）—— 曲线可能断开"));

                prevLamp = st.LampIntensity;
                prevSun = st.SunIntensity;
            }

            // 跨 24h 回绕处也要连续
            var at2359 = Evaluate(23.999f, list);
            var at0000 = Evaluate(0f, list);
            if (Math.Abs(at2359.LampIntensity - at0000.LampIntensity) > 0.20f)
                issues.Add(new CabinLayout.LayoutIssue("ERROR",
                    $"24h 回绕不连续：23.999h 灯强 {at2359.LampIntensity:0.###} vs 0h 灯强 {at0000.LampIntensity:0.###}"));

            // ---- ③ 光位在左上 ----
            LampHorizontalDirection(out float dx, out float dz, list);
            if (!(dx < 0f))
                issues.Add(new CabinLayout.LayoutIssue("ERROR",
                    $"煤油灯不在沙盘地图的左侧（水平方向 dx={dx:0.###} 应为负）——「光从左上打来」不成立"));
            if (!(dz > 0f))
                issues.Add(new CabinLayout.LayoutIssue("ERROR",
                    $"煤油灯不在沙盘地图的后侧（水平方向 dz={dz:0.###} 应为正）——「光从左上打来」不成立"));

            // ---- ④ 仰角真的影响方向（影子长度会随时间变） ----
            SunDirection(0.0f, out float ax1, out float ay1, out float az1, list);
            SunDirection(1.0f, out float ax2, out float ay2, out float az2, list);
            if (Math.Abs(ay1 - ay2) < 0.05f)
                issues.Add(new CabinLayout.LayoutIssue("ERROR",
                    "仰角变化没有改变日照方向的垂直分量 —— 影子长度不会随时间变，白天没有时间感"));
            if (!(ay2 > ay1))
                issues.Add(new CabinLayout.LayoutIssue("ERROR",
                    $"仰角参数方向反了：elevation=1 应比 elevation=0 更接近顶光（y {ay1:0.###} → {ay2:0.###}）"));

            // 水平方向与时刻无关（原型期光源位置固定；规范只要求色温/明度随时间走）
            SunDirection(0.5f, out float bx, out float by, out float bz, list);
            float horizLen = (float)Math.Sqrt(bx * bx + bz * bz);
            if (horizLen < 1e-4f)
                issues.Add(new CabinLayout.LayoutIssue("ERROR",
                    "日照方向没有水平分量 —— 会变成正顶光，桌面上看不到方向性阴影"));

            // ---- ⑤ 色温区间 ----
            foreach (var k in kfs)
            {
                if (k.SunKelvin < 1000f || k.SunKelvin > 10000f)
                    issues.Add(new CabinLayout.LayoutIssue("ERROR", $"{k.Hour:0.##}h 日照色温 {k.SunKelvin}K 超出 1000~10000K"));
                if (k.LampKelvin < 1000f || k.LampKelvin > 10000f)
                    issues.Add(new CabinLayout.LayoutIssue("ERROR", $"{k.Hour:0.##}h 灯光色温 {k.LampKelvin}K 超出 1000~10000K"));
            }

            // ---- ⑥ 夜里灯比白天亮 ----
            float lampNight = Evaluate(22f, list).LampIntensity;
            float lampNoon = Evaluate(12f, list).LampIntensity;
            if (!(lampNight > lampNoon + 0.3f))
                issues.Add(new CabinLayout.LayoutIssue("ERROR",
                    $"夜里煤油灯没有明显比中午亮（22h={lampNight:0.##} vs 12h={lampNoon:0.##}）——「暗做在光照层」做不出来"));

            return issues;
        }

        private static void Check01(float v, string name, float hour, List<CabinLayout.LayoutIssue> issues)
        {
            if (v < 0f || v > 1f)
                issues.Add(new CabinLayout.LayoutIssue("ERROR", $"{hour:0.##}h 的 {name}={v:0.###} 超出 0~1"));
        }

        private static void CheckRgb(RgbF c, string name, float hour, List<CabinLayout.LayoutIssue> issues)
        {
            if (c.R < 0f || c.R > 1f || c.G < 0f || c.G > 1f || c.B < 0f || c.B > 1f)
                issues.Add(new CabinLayout.LayoutIssue("ERROR", $"{hour:0.##}h 的 {name}={c} 分量超出 0~1"));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        /// <summary>把曲线打成人能读的一张表（文档/日志用）。</summary>
        public static string DescribeTable(float stepHours = 3f, List<CabinItem> items = null)
        {
            var list = items ?? CabinLayout.BuildItems();
            var sb = new StringBuilder();
            sb.AppendLine("时刻    标签    日照强  日照色    灯强    灯色      环境强  环境色");
            sb.AppendLine("------  ------  ------  --------  ------  --------  ------  --------");
            for (float h = 0f; h < 24f; h += stepHours)
            {
                var st = Evaluate(h, list);
                sb.AppendLine(string.Format("{0,-6}  {1,-6}  {2:0.00}    {3,-8}  {4:0.00}    {5,-8}  {6:0.00}    {7}",
                    FormatClock(h), st.Label, st.SunIntensity, st.SunColor.ToHex(),
                    st.LampIntensity, st.LampColor.ToHex(), st.AmbientIntensity, st.AmbientColor.ToHex()));
            }
            return sb.ToString();
        }
    }
}
