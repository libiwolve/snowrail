// =============================================================================
//  CameraMoveProfile.cs —— ★【开场运镜】纯逻辑：缓动 + 三次贝塞尔
//  归属：Scripts/Intro/（**不依赖 UnityEngine**，可被 dotnet 直接跑断言）
//
//  用户 2026-09-23：「我们从开始界面到我们沙盘那个地方的一个运镜……你拟合一条运镜曲线
//                   让摄像机从我们现在的位置到新位置」
//
//  ---------------------------------------------------------------------------
//  ★ 为什么不是简单的 Lerp
//    直线插值 + 匀速，读起来是"被人推着平移"，不像运镜。两件事要分开做：
//      ① **位置走一条曲率可控的路径** —— 三次贝塞尔，两个控制点（手柄）由两端的
//         **朝向**推出来：起点顺着它自己看的方向"出"，终点顺着它自己看的方向"入"。
//         ⇒ 看起来像摄影机自己在飞，而不是"从一个点挪到另一个点"。
//      ② **进度用缓动** —— 起步慢、中间快、结尾稳（EaseInOutCubic），
//         端点速度≈0 ⇒ 不会"啪"地停住。
//
//  ★ 两个手柄是可调的（`handleScale`）：
//      · scale 太小 → 退化成直线（拐弯生硬）
//      · scale 太大 → 绕一大圈（可能撞墙/绕远）
//    **本文件不猜哪个值好看** —— 交给拖拽预览（见 CameraMoveDriver 的进度滑块）。
//
//  ★ 为什么这些算式要放在"纯逻辑"这一侧：
//    端点必须**精确**落在起点/终点（t=0 给 p0、t=1 给 p3），缓动必须真的对称单调 ——
//    这些都能被机器守住（自检 Stage 4），而不是靠肉眼看"好像到了"。
// =============================================================================
using System;

namespace Snowrail.Intro
{
    public static class CameraMoveProfile
    {
        /// <summary>手柄长度的默认比例（= 两端距离 × 这个值）。0.35 大约给出"顺出顺入"的自然弧。</summary>
        public const float DefaultHandleScale = 0.35f;

        /// <summary>缓动强度默认值：3 = 标准 EaseInOutCubic。</summary>
        public const float DefaultEasePower = 3f;

        /// <summary>
        /// 三次贝塞尔（**单轴**）。调用方对 x / y / z 各调一次。
        /// 端点性质（自检里断言的就是这两条）：`t=0 → p0`、`t=1 → p3`，且**精确相等**。
        /// </summary>
        public static float Bezier(float p0, float p1, float p2, float p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0
                 + 3f * u * u * t * p1
                 + 3f * u * t * t * p2
                 + t * t * t * p3;
        }

        /// <summary>
        /// 手柄长度 = 两端距离 × `scale`（两端距离用三轴分量给，避免依赖 UnityEngine.Vector3）。
        /// `scale = 0` ⇒ 长度 0 ⇒ 退化成直线。
        /// </summary>
        public static float HandleLength(float dx, float dy, float dz, float scale)
        {
            float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            return dist * Math.Max(0f, scale);
        }

        /// <summary>缓动：起步慢、中间快、结尾稳。`t` 会被夹到 0~1。</summary>
        public static float Ease(float t, float power)
        {
            float u = Clamp01(t);
            float k = Math.Max(0.01f, power);

            // k=1 ⇒ 线性；k=3 ⇒ 标准 easeInOutCubic
            if (k <= 1.0001f) return u;

            float half = (float)Math.Pow(2f, k - 1f);          // 让中点的斜率好看
            return u < 0.5f
                ? half * (float)Math.Pow(u, k)
                : 1f - half * (float)Math.Pow(1f - u, k);
        }

        /// <summary>`Ease` 的常用重载。</summary>
        public static float Ease(float t) => Ease(t, DefaultEasePower);

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
