// =============================================================================
//  IndoorLightSlot.cs —— ★ 室内光源的"可配置条目"（开始界面用，也留给未来的锅炉等）
//  归属：Scripts/Intro/（运行期，持有 UnityEngine.Light 引用，不能进 Core 纯逻辑层）
//
//  为什么做成 [Serializable] 普通类、而不是 ScriptableObject：
//    当前只有「开始界面」一个场景、一个 IntroLightingDriver 用它，没有"一份配置多处复用"
//    的需求；做成普通类，在驱动组件的 Inspector 里直接点 + / 填字段，手接线最顺。
//    将来若"开始界面 / 主沙盘"要共用同一份光源配置，再升级成 ScriptableObject（.asset）。
//
//  时间行为目前只做【阈值形态】：
//    onHour ~ offHour 之间亮（可跨零点，如 18:00 亮到次日 8:00 = 夜窗）。
//    "亮的时候"给一个恒定强度 + 色温。适合锅炉火口这类"要么点着、要么灭"的简单光源。
//    （太阳/煤油灯仍走 IntroLightingProfile 的完整曲线，本条目不碰它们。）
//
//  ★ 依然守住"时间只改参数、不动 transform"：本条目只写 Light 的 intensity/颜色，
//    位置、朝向、类型、Range、阴影等全部由你在场景里摆。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    [System.Serializable]
    public class IndoorLightSlot
    {
        [Header("灯")]
        [Tooltip("拖场景里的那盏灯（点光/聚光都行，类型你自己定）。")]
        public Light light;

        [Header("阈值（几点亮 / 几点灭，可跨零点）")]
        [Tooltip("几点开始亮（0~24）。例如锅炉夜里亮 = 18。")]
        [Range(0f, 24f)] public float onHour = 18f;

        [Tooltip("几点熄灭（0~24）。若比 onHour 小，表示跨零点（如 18 亮到次日 8 灭）。")]
        [Range(0f, 24f)] public float offHour = 8f;

        [Header("亮的时候")]
        [Tooltip("亮的时候的强度（0~1）。")]
        [Range(0f, 1f)] public float intensity = 0.8f;

        [Tooltip("色温（K）。锅炉火光偏 1700~2200，橙红。")]
        public float colorKelvin = 1900f;

        [Header("混合")]
        [Tooltip("在「室内总权重」里的比重（0~1）。室内灯整体多亮由相机距离决定，这里是各灯之间的主次。")]
        [Range(0f, 1f)] public float weight = 0.5f;

        [Tooltip("总亮度倍率（上面算出的 0~1 再乘这个）。调整体亮暗改这里。")]
        public float intensityScale = 1f;

        /// <summary>此刻这盏灯该不该亮（纯逻辑，方便自检）。</summary>
        public bool IsOn(float hour)
        {
            float h = hour % 24f;
            if (h < 0f) h += 24f;

            if (onHour < offHour)
                return h >= onHour && h < offHour;   // 白天窗：如 8 → 18
            return h >= onHour || h < offHour;       // 跨零点（夜窗）：如 18 → 次日 8
        }

        /// <summary>此刻的强度（0~1；没到阈值就是 0）。</summary>
        public float EvaluateIntensity(float hour) => IsOn(hour) ? intensity : 0f;
    }
}
