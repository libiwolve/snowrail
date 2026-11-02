using UnityEngine;

namespace Snowrail.Map
{
    /// <summary>
    /// 沙盘布设控制器：把它挂在场景里一个空物体上，之后所有布设/光照参数都在这个组件的 Inspector 里调，
    /// 按钮也在这个 Inspector 上（不用再去翻 Tools 菜单）。
    ///
    /// 为什么参数放在组件上而不是塞进 Editor 脚本：
    ///   Editor 脚本里的常量改一次要重编译、而且场景里看不见。放组件上 ⇒ 场景序列化、能拖、能存、能对比。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/沙盘布设控制器 (SandboxSetDriver)")]
    public sealed class SandboxSetDriver : MonoBehaviour
    {
        [Header("台面")]
        [Tooltip("台面木色")]
        public Color tableColor = new Color(0.400f, 0.300f, 0.215f);

        [Tooltip("台面厚度 = 地图宽度 × 这个比例（下限 0.15 m）")]
        [Range(0.01f, 0.20f)] public float thicknessRatio = 0.05f;

        [Tooltip("台面比地图每边外扩：地图宽 × 比例")]
        [Range(0f, 0.20f)] public float marginRatio = 0.03f;

        [Tooltip("台面每边再固定加多少米")]
        [Range(0f, 3f)] public float marginAbs = 0.5f;

        [Tooltip("桌腿高度 = 台面厚度 × 这个倍数")]
        [Range(1f, 20f)] public float legHeightRatio = 7f;

        [Header("道具（天气球/煤油灯/时钟/温度计）")]
        [Tooltip("道具缩放 = 地图宽度 / 这个值。40 ⇒ 40 米宽的地图里道具是 1:1 原尺寸")]
        [Range(5f, 200f)] public float propScaleBaseMapWidth = 40f;

        [Tooltip(">0 时直接用它当道具缩放，忽略上面的自动换算式")]
        [Range(0f, 10f)] public float propScaleOverride = 0f;

        [Header("光照修复（⑤ 按钮用）")]
        [Tooltip("主光阴影强度。0 = 看不见影子，1 = 最重")]
        [Range(0f, 1f)] public float shadowStrength = 0.85f;

        [Tooltip("阴影偏移，出现阴影失真/漏光时微调（0.01~0.05）")]
        [Range(0f, 0.1f)] public float shadowBias = 0.02f;

        [Tooltip("阴影法线偏移，薄物体（树叶/雪片）出现条纹时调大")]
        [Range(0f, 2f)] public float shadowNormalBias = 0.2f;

        [Tooltip("勾上 = 除最亮那盏之外的其它方向光全部关掉（避免双重打光把画面冲平）")]
        public bool disableExtraLights = true;

        [Tooltip("环境光颜色。中性灰 (0.40,0.40,0.40)；偏蓝会把白材质染成蓝灰")]
        public Color ambientColor = new Color(0.40f, 0.40f, 0.40f);

        [Tooltip("环境光强度")]
        [Range(0f, 3f)] public float ambientIntensity = 1f;

        [Header("天空（点 Inspector 的 ⑧ 生效）")]
        [Tooltip("天顶色：画面上方的天空颜色")] public Color skyZenith = new Color(0.145f, 0.245f, 0.400f, 1f);
        [Tooltip("地平线色：远景最亮的那条带")] public Color skyHorizon = new Color(0.620f, 0.660f, 0.700f, 1f);
        [Tooltip("地平线以下的地面反照色")] public Color skyGround = new Color(0.185f, 0.190f, 0.210f, 1f);
        [Tooltip("太阳光晕颜色")] public Color sunGlowColor = new Color(1f, 0.920f, 0.800f, 1f);
        [Tooltip("光晕收紧：越大光晕越小、越集中")] [Range(1f, 64f)] public float sunGlowPower = 10f;
        [Tooltip("光晕强度")] [Range(0f, 3f)] public float sunGlowStrength = 0.55f;
        [Tooltip("地平线过渡：越大过渡越快（天顶整片纯色）")] [Range(0.2f, 3f)] public float horizonSoft = 0.9f;

        [Header("相机（① 搭布设时用）")]
        [Tooltip("俯角（度）。55 = 开场同款俯视；想看得更立体可以试 38~45")]
        [Range(10f, 89f)] public float cameraPitch = 55f;

        [Tooltip("取景留边：1.12 ≈ 四周各留 6%")]
        [Range(1f, 1.6f)] public float cameraFramePadding = 1.12f;
    }
}
