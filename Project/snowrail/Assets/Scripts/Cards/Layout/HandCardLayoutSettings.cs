// =============================================================================
// HandCardLayoutSettings.cs —— 手牌布局的可调参数（ScriptableObject）
//
// 设计见 Docs/CleverXiaobai/设计-手牌区布局-2026-11-13.md §9.4：
// 所有"感觉"旋钮集中在这里，代码里不写死。
//
// ★ 默认资产：Assets/Settings/Cards/HandCardLayoutSettings.asset
// ★ 只放数据，不做布局计算（计算在 LinearHandLayout / 将来的 FanHandLayout）。
// =============================================================================
using UnityEngine;

namespace Snowrail.Cards
{
    [CreateAssetMenu(menuName = "Snowrail/手牌/布局配置", fileName = "HandCardLayoutSettings")]
    public sealed class HandCardLayoutSettings : ScriptableObject
    {
        /// <summary>布局风格。Fan 只留了枚举值，实现排在扇形阶段。</summary>
        public enum LayoutStyle
        {
            Linear = 0,
            Fan = 1,
        }

        [Header("槽位")]
        [Tooltip("相邻槽位间距（px）= 卡宽 + 间隙。现役卡宽 150、间隙 18 → 168。")]
        [SerializeField] private float _pitch = 168f;

        [Header("堆叠区")]
        [Tooltip("露边宽度（px）。每侧两层，共 2×；只用来提示“还有牌”，不展示细节。")]
        [SerializeField] private float _stackPeek = 10f;

        [Tooltip("感应区在露边外侧再扩多少（px）。")]
        [SerializeField] private float _stackHitExtra = 24f;

        [Header("卷动")]
        [Tooltip("标记沿数轴滑动的速度（格/秒）。")]
        [SerializeField] private float _scrollSpeed = 8f;

        [Tooltip("取消 hover / 松手后的吸附补间时长（秒）。")]
        [SerializeField] private float _snapTime = 0.12f;

        [Header("容量")]
        [Tooltip("显示区固定容量；0 = 运行时按容器宽度自动算。")]
        [SerializeField] private int _maxVisible = 0;

        [Header("布局")]
        [SerializeField] private LayoutStyle _style = LayoutStyle.Linear;

        public float Pitch { get { return Mathf.Max(1f, _pitch); } }
        public float StackPeek { get { return Mathf.Max(0f, _stackPeek); } }
        public float StackHitExtra { get { return Mathf.Max(0f, _stackHitExtra); } }
        public float ScrollSpeed { get { return Mathf.Max(0.1f, _scrollSpeed); } }
        public float SnapTime { get { return Mathf.Max(0.01f, _snapTime); } }
        public int MaxVisible { get { return Mathf.Max(0, _maxVisible); } }
        public LayoutStyle Style { get { return _style; } }

        private void OnValidate()
        {
            Validate();
        }

        /// <summary>把非法值夹回可用范围（自检也会直接调它）。</summary>
        public void Validate()
        {
            if (_pitch < 1f) _pitch = 1f;
            if (_stackPeek < 0f) _stackPeek = 0f;
            if (_stackHitExtra < 0f) _stackHitExtra = 0f;
            if (_scrollSpeed < 0.1f) _scrollSpeed = 0.1f;
            if (_snapTime < 0.01f) _snapTime = 0.01f;
            if (_maxVisible < 0) _maxVisible = 0;
        }
    }
}
