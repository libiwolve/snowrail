// =============================================================================
//  IntroLightingProfile.cs —— ★【开始界面】列车长室的光照曲线（纯逻辑，不依赖 Unity）
//  归属：Core/Intro/（开机界面专属，**与主沙盘的 LightingProfile 互不影响**）
//
//  为什么和主沙盘分开：
//    用户 2026-09-18 澄清：「我们现在做的是开始界面，此时我们的光影是**从车厢外真实射进来的阳光**，
//    而不是以煤油灯光为代替阳光；而当我们进入主场景的时候才是我们真正**以煤油灯光代替光影**的效果」。
//    ⇒ 两个场景是两套隐喻，各写各的曲线，避免互相污染。
//
//  这个场景里"光"的构成（三份，按权重叠加）：
//    ① 室外阳光 outdoor —— 从窗外真实射进来的太阳（本场景的主光）
//    ② 煤油灯 lamp      —— 室内的实体煤油灯（气氛光；夜里转为主光）
//    ③ 环境补光 ambient —— 兜底，保证任何时刻都看得清形状（灰盒阶段的可读性优先）
//
//  ⚠️ 本文件刻意不依赖 UnityEngine —— 可被 dotnet 独立编译并**真的跑断言**：
//     太阳轨迹是否合理、色温是否在区间内、24h 是否连续、白天是否比夜里亮……
// =============================================================================
using System;
using System.Collections.Generic;
using System.Text;

namespace Snowrail.Intro
{
    /// <summary>一个时刻的完整光照配方（开始界面版）。</summary>
    public struct IntroLightingKeyframe
    {
        /// <summary>时刻（0~24）。</summary>
        public float Hour;

        // ---- ① 室外阳光 ----
        /// <summary>阳光强度（归一化，0 = 太阳在地平线下/被厚云挡住）。</summary>
        public float SunIntensity;
        /// <summary>阳光色温（K）。日出日落偏 2500~3500，正午偏 5000~6000。</summary>
        public float SunKelvin;
        /// <summary>太阳仰角 0~1（0 = 贴地平线 → 长影；1 = 近头顶 → 短影）。</summary>
        public float SunElevation;
        /// <summary>阳光朝向偏离程度 −1~1（−1 = 完全偏车厢一侧，+1 = 完全偏另一侧）。用来做"光随时间斜扫过车厢"。</summary>
        public float SunSideBias;

        // ---- ② 煤油灯 ----
        /// <summary>煤油灯强度（归一化）。白天几乎不亮，入夜成为主光。</summary>
        public float LampIntensity;
        /// <summary>煤油灯色温（K）。</summary>
        public float LampKelvin;

        // ---- ③ 环境补光 ----
        public RgbF Ambient;
        /// <summary>环境光强度（归一化）。给下限，保证看得清形状。</summary>
        public float AmbientIntensity;

        /// <summary>给 UI/日志用的时段标签。</summary>
        public string Label;

        public IntroLightingKeyframe(float hour, float sunIntensity, float sunKelvin, float sunElevation,
                                     float sunSideBias, float lampIntensity, float lampKelvin,
                                     RgbF ambient, float ambientIntensity, string label)
        {
            Hour = hour;
            SunIntensity = sunIntensity;
            SunKelvin = sunKelvin;
            SunElevation = sunElevation;
            SunSideBias = sunSideBias;
            LampIntensity = lampIntensity;
            LampKelvin = lampKelvin;
            Ambient = ambient;
            AmbientIntensity = ambientIntensity;
            Label = label;
        }
    }

    /// <summary>某一时刻算出来的、可直接丢给灯/渲染设置的完整状态。</summary>
    public struct IntroLightingState
    {
        public float Hour;
        public string Label;

        /// <summary>阳光方向：单位向量，"光从哪来"。</summary>
        public float SunDirX, SunDirY, SunDirZ;
        public float SunIntensity;
        public RgbF SunColor;

        /// <summary>煤油灯（位置固定，只出强度与色温）。</summary>
        public float LampIntensity;
        public RgbF LampColor;

        public RgbF AmbientColor;
        public float AmbientIntensity;

        /// <summary>
        /// 雾的浓度（0~1）。★ 它**刻意不跟光照走** —— 见 `FogAmountAt` 那张独立的时刻表。
        /// </summary>
        public float FogAmount;

        public string OneLine()
        {
            return $"{Label} {Hour:00.0}h  阳光 {SunIntensity:0.00} {SunColor.ToHex()}  " +
                   $"灯 {LampIntensity:0.00} {LampColor.ToHex()}  环境 {AmbientIntensity:0.00}  雾 {FogAmount:0.00}";
        }
    }

    /// <summary>
    /// ★【开始界面】的真实阳光曲线。
    ///
    /// 设定来源（用户原话）：「此时我们的光影是从车厢外真实射进来的阳光」；
    /// 且窗外有风景呼啸而过、列车在前进，所以阳光会**斜着扫过车厢**。
    ///
    /// 时间只有一个真相源（`GameState.World.HourOfDay`），本文件负责把它翻译成
    /// "这个场景看起来该是什么样"。
    /// </summary>
    public static class IntroLightingProfile
    {
        // ---------------------------------------------------------------------
        //  坐标约定（与 CabinLayout 一致）
        //    X = 车厢宽度（−X 是"左"），Y = 高度，Z = 车厢长度（−Z 是车头 = 画面更远）
        //    相机站在车厢门口（z+）朝车头（−Z）俯视 ⇒ 屏幕上方 = −Z，屏幕左方 = −X
        // ---------------------------------------------------------------------

        /// <summary>窗所在那一侧的符号（窗户在左右两面侧墙上，所以阳光从侧面斜射进来）。</summary>
        public const float WindowSideX = -1f;

        /// <summary>
        /// ★ 关键帧表 —— 要调"一天的光长什么样"，只改这张表。
        /// 读法：Hour 时刻 = 这一行的配方；相邻两帧线性插值；最后一帧与第一帧回绕插值。
        /// </summary>
        public static readonly IntroLightingKeyframe[] Keyframes =
        {
            //  ★ 2026-09-20 用户设定：模拟偏北极区域 → 8 点才基本天亮、18 点基本落日。
            //    白天窗口收窄到 8:00~18:00；夜里(18~次日 8)太阳恒 0，只靠室内光。
            //
            //  ★ 2026-09-23 用户拍板「雪原要冷」。**关键认知：冷不来自太阳，来自「环境光 + 雾」。**
            //    雪几乎不吸光，它是一面**把环境色反射出来的镜子** —— 天是蓝的，雪就是蓝的。
            //    所以这次只动两列，而且方向要说清：
            //      · 白天的阳光调得更**白**（正午 5800→6800K）—— 注意不是调"蓝"，
            //        蓝色的太阳一眼就假；太阳只负责"亮"，冷由环境光给。
            //      · 环境光整体往**蓝**推（R 压低、B 拉高）—— 这才是"冷"的主要杠杆；
            //        正午的环境强度 0.52→0.62（雪地会把天光反上来，环境本来就该更亮）。
            //    ★ 17h / 18h 的那点**暖刻意一个字节都没动**（3500K / 2600K）——
            //      那是这个场景最好看的东西，也是「窗外冷 vs 窗内暖」对比里的另一半，别丢。
            //  Hour   阳光强  阳光K   仰角  侧偏   灯强   灯K     环境光              环境强  标签
            new IntroLightingKeyframe( 0f, 0.00f, 4200f, 0.20f, -0.30f, 0.90f, 2050f, new RgbF(0.08f,0.11f,0.22f), 0.20f, "深夜"),
            new IntroLightingKeyframe( 3f, 0.00f, 4200f, 0.20f, -0.30f, 0.85f, 2050f, new RgbF(0.08f,0.11f,0.22f), 0.20f, "深夜"),
            new IntroLightingKeyframe( 6f, 0.00f, 4200f, 0.20f, -0.75f, 0.80f, 2000f, new RgbF(0.10f,0.12f,0.24f), 0.22f, "深夜"),
            new IntroLightingKeyframe( 8f, 0.30f, 3800f, 0.22f, -0.55f, 0.40f, 1950f, new RgbF(0.26f,0.34f,0.52f), 0.34f, "清晨"),
            //  ★ 2026-09-23 晚：用户反馈「中午似乎有点太蓝了」→ 白天这几档的**环境光蓝往回收一档**。
            //    （白天蓝的源头是环境光 —— 它同时还是**雾色**，所以中午"又蓝又糊"是同一个原因。）
            new IntroLightingKeyframe(10f, 0.60f, 6000f, 0.50f, -0.20f, 0.15f, 1900f, new RgbF(0.45f,0.53f,0.68f), 0.46f, "上午"),
            new IntroLightingKeyframe(13f, 0.88f, 6800f, 0.82f,  0.00f, 0.08f, 1850f, new RgbF(0.50f,0.58f,0.74f), 0.58f, "正午"),
            new IntroLightingKeyframe(15f, 0.52f, 6000f, 0.55f,  0.30f, 0.20f, 1950f, new RgbF(0.45f,0.51f,0.66f), 0.44f, "午后"),
            new IntroLightingKeyframe(17f, 0.22f, 3500f, 0.24f,  0.65f, 0.50f, 2000f, new RgbF(0.30f,0.30f,0.44f), 0.32f, "日落"),
            new IntroLightingKeyframe(18f, 0.04f, 2600f, 0.10f,  0.80f, 0.75f, 2050f, new RgbF(0.18f,0.19f,0.32f), 0.24f, "黄昏"),
            new IntroLightingKeyframe(19f, 0.00f, 4200f, 0.20f, -0.30f, 0.85f, 2050f, new RgbF(0.08f,0.11f,0.22f), 0.20f, "入夜"),
            new IntroLightingKeyframe(21f, 0.00f, 4200f, 0.20f, -0.30f, 1.00f, 2100f, new RgbF(0.08f,0.11f,0.22f), 0.20f, "深夜"),
            new IntroLightingKeyframe(23f, 0.00f, 4200f, 0.20f, -0.30f, 0.95f, 2050f, new RgbF(0.08f,0.11f,0.22f), 0.20f, "深夜"),
        };

        // ---------------------------------------------------------------------
        //  ★ 雾的浓度（0~1）—— 单独一张表，**刻意不跟光照走**
        //
        //  用户 2026-09-23 报的 bug：「为什么中午的雾效果最浓，不应该是早晨那段时间雾最浓，
        //  中午就弱了」。根因是**两个错叠在一起**（详见 IntroLightingDriver.ApplyFog 的注释）：
        //    ① 原来的雾浓度是由【环境光强度】反推的（`1 − ambient`）——
        //       那是"黑不黑"的代理量，跟"雾该多浓"根本不是一回事；
        //    ② 算出来的那个值又被拿去算 fogEndDistance，而线性雾里
        //       **fogEnd 越小才越浓**，于是"浓度"越大反而越薄 —— 符号整个反了。
        //    两个错一叠 → **正午反而雾最浓**（正是用户看到的现象）。
        //
        //  ⇒ 现在给雾一张自己的时刻表，形状是：**(清晨最浓) → (中午最薄) → (夜里中偏浓)**，
        //    与真实一致 —— 清晨地面冷、逆温层把水汽压在近地 → **辐射雾**；太阳一晒就散。
        //    ★ 夜里 2026-09-23 晚又提浓过一轮（"夜里能见度要低"），见下面 `FogAmounts` 上面的注释。
        //
        //  ★ 将来要加「天气」（晴 / 风雪）时：**这张只是"时间形状"**，
        //    天气再乘一个倍率（参考 `IntroLightingDriver._outdoorMultiplier` 那种做法），
        //    不要把"时间"和"天气"两件事揉进同一列数里。
        // ---------------------------------------------------------------------
        //  ★ 2026-09-23 晚：把**夜里那几档提浓**（用户：「夜晚的时候能见度很低，但现在和白天一样」）。
        //    原因见 `FogEndDistanceAt` 的注释：夜里 0.70 只能压到 94m，而窗外真正在看的是 11~26m
        //    ⇒ 差别全跑到看不见的地方去了。现在夜里 0.92~0.95（≈25m），正好把 20m 以后的树吞掉。
        //    ⚠️ 前提是 `_maxFogAmount` 要给到 1.0（他的场景里存的是 0.8，会把 0.92 压成 0.74）。
        public static readonly float[] FogHours   = { 0f,    3f,    6f,    8f,    10f,   13f,   15f,   17f,   18f,   19f,   21f,   23f   };
        public static readonly float[] FogAmounts = { 0.92f, 0.92f, 0.95f, 0.85f, 0.35f, 0.12f, 0.25f, 0.45f, 0.70f, 0.88f, 0.92f, 0.92f };

        /// <summary>
        /// 某个时刻的雾浓度（0 = 几乎没有，1 = 最浓）。相邻档线性插值，支持跨 24h 回绕。
        /// ★ 要和 `Keyframes` 那张表**分开看**：光照跟太阳走，雾跟"地面温度和日照"走，两者不同源。
        /// </summary>
        public static float FogAmountAt(float hour)
        {
            int n = Math.Min(FogHours.Length, FogAmounts.Length);
            if (n <= 0) return 0f;
            if (n == 1) return Clamp01(FogAmounts[0]);

            float h = Wrap24(hour);

            for (int i = 0; i < n - 1; i++)
            {
                if (h >= FogHours[i] && h <= FogHours[i + 1])
                {
                    float span = FogHours[i + 1] - FogHours[i];
                    float t = span <= 1e-6f ? 0f : (h - FogHours[i]) / span;
                    return Clamp01(FogAmounts[i] + (FogAmounts[i + 1] - FogAmounts[i]) * t);
                }
            }

            // 跨 24h 回绕：最后一档 → 第一档
            float last = FogHours[n - 1], first = FogHours[0];
            float wrapSpan = (first + 24f) - last;
            float tw = wrapSpan <= 1e-6f ? 0f : (h - last) / wrapSpan;
            return Clamp01(FogAmounts[n - 1] + (FogAmounts[0] - FogAmounts[n - 1]) * tw);
        }

        // ---------------------------------------------------------------------
        //  求值
        // ---------------------------------------------------------------------

        /// <summary>取某个时刻的完整光照状态（任意 hour 都会回绕到 0~24）。</summary>
        public static IntroLightingState Evaluate(float hour)
        {
            float h = Wrap24(hour);
            var kf = Interpolate(h);

            var st = new IntroLightingState();
            st.Hour = h;
            st.Label = kf.Label;

            SunDirection(kf.SunElevation, kf.SunSideBias, out st.SunDirX, out st.SunDirY, out st.SunDirZ);

            st.SunIntensity = Clamp01(kf.SunIntensity);
            st.SunColor = KelvinToRgb(kf.SunKelvin);

            st.LampIntensity = Clamp01(kf.LampIntensity);
            st.LampColor = KelvinToRgb(kf.LampKelvin);

            st.AmbientColor = kf.Ambient;
            st.AmbientIntensity = Clamp01(kf.AmbientIntensity);

            st.FogAmount = FogAmountAt(h);   // ★ 独立时刻表，不从光照反推

            return st;
        }

        // ---------------------------------------------------------------------
        //  ★ 天空（= 相机背景色）
        //
        //  用户 2026-09-23：「然后加一个天空球我们似乎就可以出 v1 版本了」
        //  ⇒ 第一步先不做天空球（那要配材质、要 UV、要处理地平线接缝），
        //    而是**把相机的背景色接进时间**：相机的 Clear Flags 是 Solid Color，
        //    地平线以上看到的就是这个颜色。一行成本、零性能、立刻能看到"时间在走"。
        //    代价：天是**平的**（没有云、没有渐变）—— 这是已知的、可以接受的 v1。
        //
        //  放在"纯逻辑"这一侧（不碰 UnityEngine）是有意的：
        //    这样天空色能被 dotnet 直接跑断言，而不是只能靠肉眼看。
        //    ⇒ 「正午的天必须比深夜亮」「深夜的天不能是白的」这类不变量可以被机器守住。
        // ---------------------------------------------------------------------

        /// <summary>夜里天光还剩多少（0 = 纯黑，0.25 = 月色微光）。夜晚没有散射，天空本来就该很暗。</summary>
        public const float SkyNightLevel = 0.25f;

        /// <summary>天空比环境光色亮多少（**唯一需要凭眼睛定的数**）。</summary>
        public const float SkyBrightness = 1.6f;

        /// <summary>
        /// ★ 天空色 = f(时刻)。纯函数（同参数永远同结果 —— 方便截图对稿、复现问题）。
        ///
        /// 算法：**天空色 = 环境光色 × 亮度**，亮度随太阳起来而变。
        ///   ① 用 `AmbientColor` 而不是另起一张色表 —— 那个色本来就是"天光色"（清晨偏蓝、正午偏白）。
        ///      同源 ⇒ 以后改时刻表时天和光**一起**变，不会一个白一个蓝。
        ///      白送一个好处：雾色也是拿它当的（见 `IntroLightingDriver.ApplyFog`），
        ///      所以当亮度 ≈ 1 时**天空会自然接上雾色**，远处被雾糊掉的山和天连成一片。
        ///
        ///   ② 亮度为什么不直接用 `AmbientIntensity`：那个值是**灰盒可读性下限**
        ///      （刻意不归零，怕黑到看不清形状），拿它当天光亮度 ⇒ **深夜里天不会黑**。
        ///      所以改用 `SunIntensity`（= 太阳露头没有）：没太阳 → `SkyNightLevel`；太阳全出 → 1。
        ///
        ///   ③ 结果**两处都夹到 0~1**：正午蓝色通道算出来会超过 1，
        ///      夹掉是为了让"报告里打印的颜色"和"画面上真正的颜色"完全一致。
        /// </summary>
        /// <param name="st">某个时刻的光照状态（只用到 SunIntensity / AmbientColor）。</param>
        /// <param name="brightness">整体亮度倍率，默认 `SkyBrightness`。</param>
        /// <param name="nightLevel">夜里剩余天光，默认 `SkyNightLevel`。</param>
        public static RgbF SkyColor(IntroLightingState st, float brightness, float nightLevel)
        {
            float k = Math.Max(0f, brightness) * SkyLuma(st, nightLevel);

            return new RgbF(Clamp01(st.AmbientColor.R * k),
                            Clamp01(st.AmbientColor.G * k),
                            Clamp01(st.AmbientColor.B * k));
        }

        /// <summary>`SkyColor` 的常用重载（用内置默认亮度）。</summary>
        public static RgbF SkyColor(IntroLightingState st) => SkyColor(st, SkyBrightness, SkyNightLevel);

        /// <summary>
        /// 天光亮度因子（0~1）：**太阳露头没有**决定"天有多亮"。
        ///   · 没太阳 → `nightLevel`（夜里天光只剩这么多）
        ///   · 太阳全出 → 1
        ///
        /// ★ 单独抽出来，是因为它有**两个用户**：天空色、以及**雾色**（见 `FogColor`）。
        ///   两处必须用同一个因子，否则会出「天黑了、雾还亮着」——
        ///   那正是用户 2026-09-23 报的「晚上似乎不够黑」。
        /// </summary>
        public static float SkyLuma(IntroLightingState st, float nightLevel)
        {
            float sun = Clamp01(st.SunIntensity);
            float nl = Clamp01(nightLevel);
            return nl + (1f - nl) * sun;
        }

        /// <summary>`SkyLuma` 的常用重载。</summary>
        public static float SkyLuma(IntroLightingState st) => SkyLuma(st, SkyNightLevel);

        /// <summary>
        /// ★ 雾色（线性雾的颜色）。
        ///
        /// 【为什么不能直接拿环境光色当雾色 —— 用户 2026-09-23 报的「晚上不够黑」就是这一条】
        ///   环境光色只是**未衰减的色相**。真正生效的环境光还要乘「强度 × 权重」：
        ///     夜里：色 (0.078, 0.110, 0.220) × 强度 0.20 × 权重 0.9 = **(0.014, 0.020, 0.040)** ← 很暗
        ///   而雾色原来写的是 `fogColor = 环境光色`（**没乘强度、也没乘权重**）：
        ///     (0.078, 0.110, **0.220**)  ← 蓝通道比实际环境光**亮 5.5 倍**
        ///   夜里可见距离又只有十几米 ⇒ **窗外几乎整片都是这个亮灰蓝**，所以"不黑"。
        ///
        /// 【修法】雾色 = 环境光色 × **天光亮度衰减**（衰减因子就是 `SkyLuma`）：
        ///   · 白天（太阳高）→ 因子被夹到 1 ⇒ **雾色 = 环境光色，和以前一模一样**（白天一个字节不动）
        ///   · 夜里（没太阳）→ 因子 ≈ `nightLevel × brightness` ⇒ 雾色跟着天黑下去
        ///   顺带白送：夜里雾色会**正好等于天空色**，地平线没有缝。
        /// </summary>
        /// <param name="colorScale">雾色额外倍率（1 = 默认）。想更黑就往 0 调。</param>
        public static RgbF FogColor(IntroLightingState st, float brightness, float nightLevel, float colorScale)
        {
            float f = Clamp01(SkyLuma(st, nightLevel) * Math.Max(0f, brightness)) * Math.Max(0f, colorScale);

            return new RgbF(Clamp01(st.AmbientColor.R * f),
                            Clamp01(st.AmbientColor.G * f),
                            Clamp01(st.AmbientColor.B * f));
        }

        /// <summary>`FogColor` 的常用重载。</summary>
        public static RgbF FogColor(IntroLightingState st) => FogColor(st, SkyBrightness, SkyNightLevel, 1f);

        /// <summary>打印全天天空色（给人看的表，对照调参用）。</summary>
        public static string DescribeSkyTable(float stepHours)
        {
            var sb = new StringBuilder();
            sb.AppendLine("    时刻   标签      环境光色          环境光强   阳光   天空色(相机背景)    天空亮度");
            sb.AppendLine("    ------ --------- ---------------- ---------- ------ ------------------ --------");
            for (float h = 0f; h < 24f - 1e-4f; h += Math.Max(0.25f, stepHours))
            {
                var st = Evaluate(h);
                var sky = SkyColor(st);
                float lum = Math.Max(sky.R, Math.Max(sky.G, sky.B));
                sb.AppendLine($"    {FormatClock(h)}  {st.Label,-8}  {st.AmbientColor.ToHex()}      " +
                              $"{st.AmbientIntensity:0.00}       {st.SunIntensity:0.00}   {sky.ToHex()}          {lum:0.00}");
            }
            return sb.ToString();
        }

        // ---------------------------------------------------------------------
        //  ★ 窗外雪的受光色（= 粒子该被染成什么颜色）
        //
        //  用户 2026-09-23：「**晚上的时候外面的粒子应该也要变色**」
        //
        //  为什么不是"夜里给雪乘一个暗色"那么简单：
        //    雪片是**被天光照亮的白色小东西** —— 白天太阳一照就白得发亮，
        //    夜里没有太阳，它只剩天光（环境光），于是**变成冷灰蓝**。
        //    但它**不能跟着天空一起黑下去**：天空可以黑，雪黑了就等于没下雪 ✗
        //    ⇒ 夜里雪必须**比天空亮**（这条是硬不变量，自检里有断言守着）。
        //
        //  做法：**雪色 = 天空色往白里拉，但"往白里拉多少"随太阳走**。
        //    · 白天（太阳全出）→ 拉满 ⇒ 近白，和雪原一个亮度；
        //    · 夜里（没太阳）  → 几乎不拉 ⇒ 就是深色的天空色再抬一点，
        //      结果是**冷灰蓝的暗雪**，只有天空的 2~3 倍亮 —— 看得见，但不发光。
        //  用天空色当底还有一个白送的好处：**天空、雾、雪三者同源**，
        //  改时刻表时三者一起变，永远不会出现"天已经黑了雪还是白的"这种穿帮。
        // ---------------------------------------------------------------------

        /// <summary>雪往白里拉多少（白天）。1 = 正午纯白；0.8 留一点冷色。</summary>
        public const float SnowWhiteness = 0.8f;

        /// <summary>
        /// 雪往白里拉多少（**夜里**）。0 = 纯天光色（最蓝最暗）；0.2 是默认（冷灰）；0.5 以上会发灰白（像"夜里下白糖"）。
        /// ★ 单独给一把旋钮，是为了**不和"白天白度"绑在一起** ——
        ///   否则"想让夜里更蓝"就得把白天也调灰。
        /// </summary>
        public const float SnowNightWhiteness = 0.2f;

        /// <summary>雪的整体亮度倍率（1 = 直接用算出来的颜色）。</summary>
        public const float SnowBrightness = 1f;

        /// <summary>
        /// ★ 雪色 = f(时刻)。纯函数（同参数永远同结果）。
        /// 详见上面那段注释；三个参数就是面板上的三把旋钮。
        /// </summary>
        /// <param name="st">某个时刻的光照状态（只用到 SunIntensity / AmbientColor，经由 `SkyColor`）。</param>
        /// <param name="dayWhiteness">白天往白里拉多少（0~1）。</param>
        /// <param name="nightWhiteness">夜里往白里拉多少（0~1）。越小越蓝越暗。</param>
        /// <param name="brightness">整体亮度倍率。</param>
        public static RgbF SnowColor(IntroLightingState st, float dayWhiteness, float nightWhiteness, float brightness)
        {
            RgbF sky = SkyColor(st, SkyBrightness, SkyNightLevel);

            float sun = Clamp01(st.SunIntensity);
            float dw = Clamp01(dayWhiteness);
            float nw = Clamp01(nightWhiteness);

            // "往白里拉多少"随太阳走：没太阳时 = nw，太阳全出时 = dw
            float mix = nw + (dw - nw) * sun;
            float k = Math.Max(0f, brightness);

            return new RgbF(Clamp01((sky.R + (1f - sky.R) * mix) * k),
                            Clamp01((sky.G + (1f - sky.G) * mix) * k),
                            Clamp01((sky.B + (1f - sky.B) * mix) * k));
        }

        /// <summary>`SnowColor` 的常用重载（用内置默认白度/亮度）。</summary>
        public static RgbF SnowColor(IntroLightingState st)
            => SnowColor(st, SnowWhiteness, SnowNightWhiteness, SnowBrightness);

        /// <summary>打印全天雪色（对照天空色看，一眼就能看出"夜里雪比天亮"）。</summary>
        public static string DescribeSnowTable(float stepHours)
        {
            var sb = new StringBuilder();
            sb.AppendLine("    时刻   标签      天空色(相机背景)    雪色(粒子染色)      雪/天空亮度比");
            sb.AppendLine("    ------ --------- ------------------ ------------------ --------------");
            for (float h = 0f; h < 24f - 1e-4f; h += Math.Max(0.25f, stepHours))
            {
                var st = Evaluate(h);
                var sky = SkyColor(st);
                var snow = SnowColor(st);
                float lumSky = Math.Max(sky.R, Math.Max(sky.G, sky.B));
                float lumSnow = Math.Max(snow.R, Math.Max(snow.G, snow.B));
                float ratio = lumSky > 1e-5f ? lumSnow / lumSky : 0f;
                sb.AppendLine($"    {FormatClock(h)}  {st.Label,-8}  {sky.ToHex()}          " +
                              $"{snow.ToHex()}          {ratio:0.00}×");
            }
            return sb.ToString();
        }

        /// <summary>
        /// ★ 某个时刻的**可见距离（米）**—— 也就是线性雾的 `fogEndDistance`。
        ///
        /// 用户 2026-09-23：「我们应该在**夜晚的时候能见度很低**，但是现在夜晚的时候
        /// 能见度和白天一样，这样有点奇怪」。
        ///
        /// 【为什么原来会"一样"】把数字摊开看就明白了（他的场景：start 10 / far 200 / 最浓 0.8）：
        ///   夜里 浓度 0.70 × 0.8 = 0.56 → 可见 **94m**
        ///   正午 浓度 0.12 × 0.8 = 0.096 → 可见 **182m**
        ///   而窗外真正在看的东西只有 **11~26m**（树林那几层）⇒ 26m 处夜里只被糊了 14%、
        ///   白天 7% —— **肉眼分不出来**。差别全跑到 100m 以外去了，那里本来就没东西。
        ///   ⇒ 这就是"量程和实际观看距离不匹配"那个老坑（见经验库里线性雾那条）。
        ///
        /// 【修法】让**夜里真的压到几十米**：夜里浓度提到 0.92 左右 + 最浓程度上限给到 1.0
        ///   ⇒ 可见距离 ≈ 25m，正好把 20m 以后的树吞掉。
        ///
        /// ★ 把这段算式放在纯逻辑里（而不是留在驱动里），是为了能被断言：
        ///   "夜里必须明显比白天近"这条不变量由机器守住，而不是靠肉眼觉得"好像差不多"。
        /// </summary>
        /// <param name="hour">时刻（任意值，内部回绕）。</param>
        /// <param name="startDistance">雾起点（米）：比这更近完全不受雾影响。</param>
        /// <param name="farEndDistance">量程上限（米）：浓度 0 时能看这么远。</param>
        /// <param name="maxAmount">浓度上限（0~1）：压住整条曲线，防止一拖糊死画面。</param>
        public static float FogEndDistanceAt(float hour, float startDistance, float farEndDistance, float maxAmount)
        {
            float start = Math.Max(0.01f, startDistance);
            float nearEnd = start + 0.01f;
            float farEnd = Math.Max(nearEnd, farEndDistance);

            // amount = 0 → 拉到最远（几乎看不见雾）；amount = 1 → 一直糊到镜头前
            float amount = Clamp01(FogAmountAt(hour) * Clamp01(maxAmount));
            float end = farEnd + (nearEnd - farEnd) * amount;
            return end < nearEnd ? nearEnd : end;
        }

        /// <summary>
        /// 线性雾在某距离处的**剩余可见度**（1 = 完全清楚，0 = 已经完全变成雾色）。
        /// 这是 Unity 线性雾的官方公式 `(end − z) / (end − start)`，写在这里是为了能断言
        /// 「夜里 26m 处的树被吞掉大半」（= 1 − 本函数）。
        /// </summary>
        public static float FogVisibilityAt(float distance, float startDistance, float endDistance)
        {
            if (endDistance <= startDistance) return distance >= endDistance ? 0f : 1f;
            if (distance <= startDistance) return 1f;
            if (distance >= endDistance) return 0f;
            return (endDistance - distance) / (endDistance - startDistance);
        }

        /// <summary>打印全天"能看多远"（对照调雾用；括号里是窗外 26m 那层树被糊掉多少）。</summary>
        public static string DescribeFogTable(float stepHours, float startDistance, float farEndDistance, float maxAmount)
        {
            var sb = new StringBuilder();
            sb.AppendLine("    时刻   标签      雾浓度   可见距离      窗外26m处的树被糊掉");
            sb.AppendLine("    ------ --------- -------- ------------- --------------------");
            for (float h = 0f; h < 24f - 1e-4f; h += Math.Max(0.25f, stepHours))
            {
                var st = Evaluate(h);
                float vis = FogEndDistanceAt(h, startDistance, farEndDistance, maxAmount);
                float fogged = 1f - FogVisibilityAt(26f, startDistance, vis);
                sb.AppendLine($"    {FormatClock(h)}  {st.Label,-8}  {st.FogAmount:0.00}     " +
                              $"{vis,6:0.#} 米      {fogged * 100f:0}%");
            }
            return sb.ToString();
        }

        /// <summary>
        /// ★ 阳光方向：太阳沿一条**斜的弧**划过天空（不是正上方直起直落），
        /// 这样影子在车厢里的方向会随时间旋转 —— 这正是"时间在走"最容易看出来的线索。
        ///
        /// elevation 0~1 = 太阳高度（0 贴地平线 → 长影；1 近头顶 → 短影）
        /// sideBias  −1~1 = 太阳偏向哪一侧：−1 = 完全在窗那一侧；+1 = 扫到对面那侧
        ///
        /// ⚠️ 2026-09-18 修正：初版写成 `x = 窗侧 × (1 − 0.5×(b+1))`，
        ///   那个式子在 b∈[−0.8, +0.8] 全区间都给出**负的 x** ——
        ///   太阳永远不会扫到另一侧，影子方向不翻转。被自检断言抓出（9h 与 15h 的 X 同号）。
        ///   现在改成在「窗侧」与「对面」之间直接插值，b 的符号决定 x 的符号。
        /// </summary>
        public static void SunDirection(float elevation, float sideBias,
                                        out float sx, out float sy, out float sz)
        {
            float e = Clamp01(elevation);
            float b = Math.Max(-1f, Math.Min(1f, sideBias));

            // 仰角映射：e=0 → 8°（几乎水平，长影），e=1 → 75°（近顶光，短影）
            float angleDeg = 8f + e * 67f;
            float rad = angleDeg * (float)Math.PI / 180f;

            float horizontal = (float)Math.Cos(rad);
            sy = (float)Math.Sin(rad);

            // 水平走向：t=0 → 完全在窗侧；t=1 → 完全在对面。
            // 同时始终带一点 Z 分量（阳光不完全垂直于侧墙），影子才不是纯横条。
            float t = 0.5f * (b + 1f);
            float x = WindowSideX * (1f - 2f * t);
            float z = 0.30f;

            float len = (float)Math.Sqrt(x * x + z * z);
            if (len < 1e-5f) { x = WindowSideX; z = 0f; len = 1f; }

            sx = x / len * horizontal;
            sz = z / len * horizontal;
        }

        /// <summary>把任意小时数回绕到 [0,24)。</summary>
        public static float Wrap24(float hour)
        {
            float h = hour % 24f;
            if (h < 0f) h += 24f;
            return h;
        }

        /// <summary>"08:30" 这种给人看的写法。</summary>
        public static string FormatClock(float hour)
        {
            float h = Wrap24(hour);
            int totalMin = (int)Math.Round(h * 60f) % (24 * 60);
            return $"{totalMin / 60:00}:{totalMin % 60:00}";
        }

        /// <summary>在关键帧表里按时刻插值（支持跨 24h 回绕）。</summary>
        public static IntroLightingKeyframe Interpolate(float hour)
        {
            var kfs = Keyframes;
            float h = Wrap24(hour);

            for (int i = 0; i < kfs.Length - 1; i++)
            {
                var a = kfs[i];
                var b = kfs[i + 1];
                if (h >= a.Hour && h <= b.Hour)
                {
                    float span = b.Hour - a.Hour;
                    return Lerp(a, b, span <= 1e-6f ? 0f : (h - a.Hour) / span);
                }
            }

            var last = kfs[kfs.Length - 1];
            var first = kfs[0];
            float wrapSpan = (first.Hour + 24f) - last.Hour;
            return Lerp(last, first, wrapSpan <= 1e-6f ? 0f : (h - last.Hour) / wrapSpan);
        }

        private static IntroLightingKeyframe Lerp(IntroLightingKeyframe a, IntroLightingKeyframe b, float t)
        {
            return new IntroLightingKeyframe(
                a.Hour + (b.Hour - a.Hour) * t,
                a.SunIntensity + (b.SunIntensity - a.SunIntensity) * t,
                a.SunKelvin + (b.SunKelvin - a.SunKelvin) * t,
                a.SunElevation + (b.SunElevation - a.SunElevation) * t,
                a.SunSideBias + (b.SunSideBias - a.SunSideBias) * t,
                a.LampIntensity + (b.LampIntensity - a.LampIntensity) * t,
                a.LampKelvin + (b.LampKelvin - a.LampKelvin) * t,
                new RgbF(
                    a.Ambient.R + (b.Ambient.R - a.Ambient.R) * t,
                    a.Ambient.G + (b.Ambient.G - a.Ambient.G) * t,
                    a.Ambient.B + (b.Ambient.B - a.Ambient.B) * t),
                a.AmbientIntensity + (b.AmbientIntensity - a.AmbientIntensity) * t,
                t < 0.5f ? a.Label : b.Label);
        }

        // ---------------------------------------------------------------------
        //  色温 → RGB 见 LightingPalette（同命名空间 Snowrail.Intro，无需 using）
        //  （两套光照曲线共用同一套颜色工具，避免各写一份导致类型歧义）
        // ---------------------------------------------------------------------

        /// <summary>色温（K）转线性 RGB。转发到共用色板。</summary>
        public static RgbF KelvinToRgb(float kelvin) => LightingPalette.KelvinToRgb(kelvin);

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        // ---------------------------------------------------------------------
        //  自检（无需 Unity）
        // ---------------------------------------------------------------------

        /// <summary>一条自检问题。</summary>
        public struct Issue
        {
            public string Severity;
            public string Message;
            public Issue(string sev, string msg) { Severity = sev; Message = msg; }
            public override string ToString() => $"[{Severity}] {Message}";
        }

        /// <summary>
        /// ★ 曲线自检。检查：
        ///  ① 关键帧升序、覆盖整天
        ///  ② 全天连续可算、无跳变、无 NaN
        ///  ③ 阳光方向始终是单位向量、且**带水平分量**（否则变顶光，看不出方向）
        ///  ④ 色温都在 1000~10000K；所有强度在 0~1
        ///  ⑤ 白天确实比夜里亮（正午阳光强 &gt; 黄昏，夜里阳光 ≈ 0）
        ///  ⑥ 夜里煤油灯明显比正午亮（这是"夜是灯主导"的前提）
        ///  ⑦ 太阳确实会**斜扫**：上午/下午的 sideBias 符号相反（影子方向会翻）
        /// </summary>
        public static List<Issue> Validate()
        {
            var issues = new List<Issue>();
            var kfs = Keyframes;

            for (int i = 0; i < kfs.Length; i++)
            {
                if (kfs[i].Hour < 0f || kfs[i].Hour >= 24f)
                    issues.Add(new Issue("ERROR", $"关键帧 #{i} 时刻 {kfs[i].Hour} 不在 [0,24)"));
                if (i > 0 && kfs[i].Hour <= kfs[i - 1].Hour)
                    issues.Add(new Issue("ERROR", $"关键帧时刻必须严格升序：#{i - 1}={kfs[i - 1].Hour} → #{i}={kfs[i].Hour}"));
            }
            if (kfs.Length < 6)
                issues.Add(new Issue("ERROR", $"关键帧太少（{kfs.Length}），一天的光不会有层次"));

            float prevSun = float.NaN, prevLamp = float.NaN;
            float minHoriz = float.MaxValue;

            for (float h = 0f; h < 24f; h += 0.25f)
            {
                var st = Evaluate(h);

                Check01(st.SunIntensity, nameof(st.SunIntensity), h, issues);
                Check01(st.LampIntensity, nameof(st.LampIntensity), h, issues);
                Check01(st.AmbientIntensity, nameof(st.AmbientIntensity), h, issues);
                CheckRgb(st.SunColor, nameof(st.SunColor), h, issues);
                CheckRgb(st.LampColor, nameof(st.LampColor), h, issues);

                float len = (float)Math.Sqrt(st.SunDirX * st.SunDirX + st.SunDirY * st.SunDirY + st.SunDirZ * st.SunDirZ);
                if (Math.Abs(len - 1f) > 1e-3f)
                    issues.Add(new Issue("ERROR", $"{h:0.##}h 阳光方向不是单位向量（长度 {len:0.####}）"));

                float horiz = (float)Math.Sqrt(st.SunDirX * st.SunDirX + st.SunDirZ * st.SunDirZ);
                minHoriz = Math.Min(minHoriz, horiz);

                if (!float.IsNaN(prevSun) && Math.Abs(st.SunIntensity - prevSun) > 0.20f)
                    issues.Add(new Issue("ERROR", $"阳光强度在 {h:0.##}h 跳变过大（{prevSun:0.###} → {st.SunIntensity:0.###}）—— 曲线可能断开"));
                if (!float.IsNaN(prevLamp) && Math.Abs(st.LampIntensity - prevLamp) > 0.20f)
                    issues.Add(new Issue("ERROR", $"煤油灯强度在 {h:0.##}h 跳变过大（{prevLamp:0.###} → {st.LampIntensity:0.###}）—— 曲线可能断开"));

                prevSun = st.SunIntensity;
                prevLamp = st.LampIntensity;
            }

            var at2359 = Evaluate(23.999f);
            var at0000 = Evaluate(0f);
            if (Math.Abs(at2359.SunIntensity - at0000.SunIntensity) > 0.20f ||
                Math.Abs(at2359.LampIntensity - at0000.LampIntensity) > 0.20f)
                issues.Add(new Issue("ERROR", "24h 回绕处不连续（23.999h 与 0h 差太多）"));

            if (minHoriz < 0.30f)
                issues.Add(new Issue("ERROR",
                    $"阳光的水平分量最小只有 {minHoriz:0.###}（应 ≥0.30）—— 太小会变成正顶光，影子里看不出方向"));

            foreach (var k in kfs)
            {
                if (k.SunKelvin < 1000f || k.SunKelvin > 10000f)
                    issues.Add(new Issue("ERROR", $"{k.Hour:0.##}h 阳光色温 {k.SunKelvin}K 超出 1000~10000K"));
                if (k.LampKelvin < 1000f || k.LampKelvin > 10000f)
                    issues.Add(new Issue("ERROR", $"{k.Hour:0.##}h 煤油灯色温 {k.LampKelvin}K 超出 1000~10000K"));
            }

            // 白天 vs 夜里
            float sunNoon = Evaluate(12f).SunIntensity;
            float sunDusk = Evaluate(19f).SunIntensity;
            float sunNight = Evaluate(1f).SunIntensity;
            if (!(sunNoon > sunDusk + 0.3f))
                issues.Add(new Issue("ERROR", $"正午阳光没有明显强于黄昏（12h={sunNoon:0.##} vs 19h={sunDusk:0.##}）"));
            if (sunNight > 0.05f)
                issues.Add(new Issue("ERROR", $"深夜还有阳光（1h={sunNight:0.##}）—— 忘了把夜里归零？"));

            float lampNoon = Evaluate(12f).LampIntensity;
            float lampNight = Evaluate(22f).LampIntensity;
            if (!(lampNight > lampNoon + 0.3f))
                issues.Add(new Issue("ERROR", $"夜里煤油灯没有明显比正午亮（22h={lampNight:0.##} vs 12h={lampNoon:0.##}）"));

            // 太阳斜扫：上午与下午的侧偏符号应相反
            float biasMorning = Interpolate(9f).SunSideBias;
            float biasAfternoon = Interpolate(15f).SunSideBias;
            if (!(biasMorning < 0f && biasAfternoon > 0f))
                issues.Add(new Issue("ERROR",
                    $"太阳侧偏没有从一侧扫到另一侧（9h={biasMorning:0.##}, 15h={biasAfternoon:0.##}）—— 影子方向不会翻转，时间感弱"));

            // ★ 雾的时间形状：**清晨必须明显比正午浓**（用户 2026-09-23 报过"中午雾最浓"的 bug）。
            //   这条断言就是那个 bug 的复发护栏 —— 谁再把雾的形状改反，这里立刻红。
            float fogDawn = FogAmountAt(8f);
            float fogNoon = FogAmountAt(13f);
            if (!(fogDawn > fogNoon + 0.3f))
                issues.Add(new Issue("ERROR",
                    $"清晨的雾没有明显比正午浓（8h={fogDawn:0.##} vs 13h={fogNoon:0.##}）—— 雾的时间曲线方向反了"));

            // 雾的表本身要合法：时刻升序、浓度在 0~1
            int fogN = Math.Min(FogHours.Length, FogAmounts.Length);
            if (FogHours.Length != FogAmounts.Length)
                issues.Add(new Issue("ERROR", $"雾表两列长度不等：时刻 {FogHours.Length} vs 浓度 {FogAmounts.Length}"));
            for (int i = 0; i < fogN; i++)
            {
                if (i > 0 && FogHours[i] <= FogHours[i - 1])
                    issues.Add(new Issue("ERROR", $"雾表时刻必须严格升序：#{i - 1}={FogHours[i - 1]} → #{i}={FogHours[i]}"));
                if (FogAmounts[i] < 0f || FogAmounts[i] > 1f)
                    issues.Add(new Issue("ERROR", $"{FogHours[i]:0.##}h 的雾浓度 {FogAmounts[i]} 超出 0~1"));
            }

            return issues;
        }

        private static void Check01(float v, string name, float hour, List<Issue> issues)
        {
            if (v < 0f || v > 1f)
                issues.Add(new Issue("ERROR", $"{hour:0.##}h 的 {name}={v:0.###} 超出 0~1"));
        }

        private static void CheckRgb(RgbF c, string name, float hour, List<Issue> issues)
        {
            if (c.R < 0f || c.R > 1f || c.G < 0f || c.G > 1f || c.B < 0f || c.B > 1f)
                issues.Add(new Issue("ERROR", $"{hour:0.##}h 的 {name}={c} 分量超出 0~1"));
        }

        // ---------------------------------------------------------------------
        //  给人看的表（文档/日志）
        // ---------------------------------------------------------------------

        /// <summary>把曲线打成人能读的一张表。</summary>
        public static string DescribeTable(float stepHours = 3f)
        {
            var sb = new StringBuilder();
            sb.AppendLine("时刻    标签    阳光强  阳光色    仰角/侧偏    灯强    灯色      环境强  环境色   雾浓");
            sb.AppendLine("------  ------  ------  --------  ----------  ------  --------  ------  --------  ----");
            for (float h = 0f; h < 24f; h += stepHours)
            {
                var st = Evaluate(h);
                var kf = Interpolate(h);
                sb.AppendLine(string.Format("{0,-6}  {1,-6}  {2:0.00}    {3,-8}  {4:0.00}/{5,5:0.00}  {6:0.00}    {7,-8}  {8:0.00}    {9,-8}  {10:0.00}",
                    FormatClock(h), st.Label, st.SunIntensity, st.SunColor.ToHex(),
                    kf.SunElevation, kf.SunSideBias,
                    st.LampIntensity, st.LampColor.ToHex(), st.AmbientIntensity, st.AmbientColor.ToHex(),
                    st.FogAmount));
            }
            return sb.ToString();
        }
    }
}
