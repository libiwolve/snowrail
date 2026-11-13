using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 地热温泉的蒸汽粒子（温泉光看地面色认不出来，要靠往上冒的白汽当标识）。
    /// 哪些群落冒气由 `PcgBiomeSettings` 里那条规则的 `steamPerCell` 决定，这里只管参数。
    /// 2026-11-05 从 `PcgSettings` 拆出来的零件之一。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/PCG/蒸汽", fileName = "PcgSteam")]
    public sealed class PcgSteamSettings : ScriptableObject
    {
        [Tooltip("蒸汽粒子用的材质（PcgMaterials 会自动建 Assets/Materials/PCG/Steam.mat）。留空则不冒气")]
        public Material steamMaterial;

        [Tooltip("每个「要冒气」的格子上，真的冒气的概率。128 图温泉约 233 格 ⇒ 0.12 大约 28 股")]
        [Range(0f, 1f)]
        public float steamChance = 0.12f;

        [Tooltip("每股气每秒发射几个粒子。想更成片就往上（10~14），想稀疏就往下（4）")]
        public float steamRate = 9f;

        [Tooltip("粒子最大直径（米）。它会从 0.35 倍长到这个值再淡出 ⇒ 这是「长大之后」的尺寸。1.0 以上会很糊")]
        public float steamSize = 0.85f;

        [Tooltip("上升速度（米/秒）。1.2~2.2 像热气，超过 3 就像烟囱冒烟")]
        public float steamRise = 1.60f;

        [Tooltip("一个粒子活多久（秒）。× 上升速度 ≈ 气柱高度：2.8 × 1.6 ≈ 4.5 米")]
        public float steamLife = 2.80f;

        [Tooltip("喷口半径（米）。0.35 ≈ 一股柱；调到 0.6 以上会摊成一片雾")]
        public float steamRadius = 0.35f;

        [Tooltip("气柱相对地面的抬高，避免第一个粒子埋在地里")]
        public float steamLift = 0.10f;

        public static PcgSteamSettings CreateDefault() => CreateInstance<PcgSteamSettings>();
    }
}
