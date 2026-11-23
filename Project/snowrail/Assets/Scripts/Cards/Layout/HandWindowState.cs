// =============================================================================
// HandWindowState.cs —— 卷动窗口（纯 C#）
//
// 三个数：Total（总张数）/ VisibleCount（显示区容量）/ Scroll（标记，浮点格）。
// 标记的整数点 = 稳定显示状态；First = floor(Scroll) 即窗口左端那张的下标。
//
// ★ 不引用 UnityEngine：窗口夹取、居中、吸附都要能脱离引擎断言
//   （自检见 Assets/Scripts/Cards/Editor/HandLayoutSelfCheck.cs）。
// =============================================================================
using System;

namespace Snowrail.Cards
{
    /// <summary>手牌窗口状态。所有修改都自带夹取，外部不需要再 clamp。</summary>
    public sealed class HandWindowState
    {
        /// <summary>总张数。</summary>
        public int Total { get; private set; }

        /// <summary>显示区容量（至少 1）。</summary>
        public int VisibleCount { get; private set; } = 1;

        /// <summary>卷动标记（格，浮点）。</summary>
        public float Scroll { get; private set; }

        /// <summary>窗口左端允许的最大下标（0 表示不需要卷动）。</summary>
        public int MaxFirst { get { return Math.Max(0, Total - VisibleCount); } }

        /// <summary>窗口左端下标 = floor(标记)，夹在合法范围。</summary>
        public int First { get { return ClampInt((int)Math.Floor(Scroll), 0, MaxFirst); } }

        public bool CanScrollLeft { get { return Scroll > 0.0001f; } }
        public bool CanScrollRight { get { return Scroll < MaxFirst - 0.0001f; } }

        /// <summary>
        /// 重设张数与容量。<paramref name="center"/> = 开局居中（设计 §4.4）。
        /// </summary>
        public void Reset(int total, int visibleCount, bool center)
        {
            SetCounts(total, visibleCount);
            Scroll = center ? CenterScroll(Total, VisibleCount) : 0f;
            Scroll = ClampFloat(Scroll, 0f, MaxFirst);
        }

        /// <summary>只改张数/容量，标记按新范围夹取（卷动中手牌变化走这条）。</summary>
        public void SetCounts(int total, int visibleCount)
        {
            Total = Math.Max(0, total);
            VisibleCount = Math.Max(1, visibleCount);
            Scroll = ClampFloat(Scroll, 0f, MaxFirst);
        }

        /// <summary>开局居中的标记值：floor((total - visible) / 2)。</summary>
        public static float CenterScroll(int total, int visibleCount)
        {
            int maxFirst = Math.Max(0, total - visibleCount);
            if (maxFirst <= 0) return 0f;
            return (float)Math.Floor((total - visibleCount) / 2f);
        }

        /// <summary>按格增量移动（卷动每帧调它）。</summary>
        public void ScrollBy(float delta)
        {
            if (float.IsNaN(delta) || float.IsInfinity(delta)) return;
            Scroll = ClampFloat(Scroll + delta, 0f, MaxFirst);
        }

        /// <summary>直接跳到某个整数窗口（排序/调试用）。</summary>
        public void JumpTo(int first)
        {
            Scroll = ClampFloat(first, 0f, MaxFirst);
        }

        /// <summary>直接设置标记（吸附补间每帧调它）。</summary>
        public void SetScroll(float scroll)
        {
            if (float.IsNaN(scroll)) return;
            Scroll = ClampFloat(scroll, 0f, MaxFirst);
        }

        /// <summary>吸附目标：最近的整数（四舍五入，.5 远离零），夹在合法范围。</summary>
        public float SnapTarget
        {
            get
            {
                float rounded = (float)Math.Round(Scroll, MidpointRounding.AwayFromZero);
                return ClampFloat(rounded, 0f, MaxFirst);
            }
        }

        /// <summary>立刻吸附到最近整数（不做补间；补间由控制器负责）。</summary>
        public void SnapToNearest()
        {
            Scroll = SnapTarget;
        }

        public static int ClampInt(int v, int min, int max)
        {
            if (max < min) max = min;
            if (v < min) return min;
            return v > max ? max : v;
        }

        public static float ClampFloat(float v, float min, float max)
        {
            if (float.IsNaN(v)) v = min;
            if (max < min) max = min;
            if (v < min) return min;
            return v > max ? max : v;
        }
    }
}
