using UnityEngine;

namespace Snowrail.UI
{
    [CreateAssetMenu(menuName="Snowrail/UI/收获展示")]
    public sealed class RewardSummaryStyle : ScriptableObject
    {
        [Header("奖励展示（秒）")]
        [InspectorName("逐张出现间隔"), Tooltip("相邻奖励卡开始出现的间隔。只影响展示，不改变实际发牌。")]
        [Min(.05f)] public float cardInterval = .18f;
        [InspectorName("单张出现时长"), Tooltip("奖励卡从小到大展开的时间；全部出现后才允许确认。")]
        [Min(.2f)] public float revealSeconds = .45f;
        [InspectorName("收回卡组时长"), Tooltip("点击收好后，奖励展示收向卡组的时间。奖励已经由事件系统发放，不会再次发牌。")]
        [Min(.2f)] public float flySeconds = .65f;
        [Header("经历牌收拢与上滑（秒）")]
        [InspectorName("横排收拢时长"), Tooltip("实际经历牌从原位置收紧为一排的时间。")]
        [Min(.1f)] public float chainGatherSeconds = .32f;
        [InspectorName("从左到右错开上限"), Tooltip("第一张与最后一张开始上滑的最大时间差。短链按牌数缩短，不是每张都等待这么久。")]
        [Min(.1f)] public float chainSweepSeconds = .5f;
        [InspectorName("单张上滑时长"), Tooltip("每张经历牌向上离场的时间；全部离场后才展示奖励。")]
        [Min(.1f)] public float chainLiftSeconds = .38f;
        [Header("结算配色")]
        [InspectorName("金光与按钮")]
        public Color gold = new Color(.96f,.76f,.34f,1);
        [InspectorName("面板底色")]
        public Color panel = new Color(.07f,.12f,.16f,.98f);
        [InspectorName("文字颜色")]
        public Color ink = new Color(.91f,.9f,.82f,1);
    }
}
