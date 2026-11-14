// =============================================================================
// HandLayoutController.cs —— 每帧推进窗口标记 + 算槽位（不碰视图）
//
// 职责只有三件：
//   · 卷动：hover 感应区时按速度移动标记；松手/移出后吸附到最近整数
//   · 计数：手牌张数 / 显示区容量变化时夹取窗口
//   · 出槽位：调 IHandLayoutStrategy 得到 HandSlot[]
//
// ★ 写 RectTransform、开关射线、层级换算都在 HandCardHud 里做；
//   本类不引用任何场景对象，方便单测与替换布局。
// =============================================================================
using UnityEngine;

namespace Snowrail.Cards
{
    /// <summary>手牌窗口的运行时控制器。</summary>
    public sealed class HandLayoutController
    {
        private readonly HandWindowState _window = new HandWindowState();
        private IHandLayoutStrategy _strategy = new LinearHandLayout();

        private float _pitch = 168f;
        private float _peek = 10f;
        private float _speed = 8f;
        private float _snapTime = 0.12f;

        private int _direction;        // -1 = 往左卷（露出前面的牌），+1 = 往右卷，0 = 停
        private bool _snapping;
        private float _snapTarget;

        public HandWindowState Window { get { return _window; } }
        public int Total { get { return _window.Total; } }
        public int VisibleCount { get { return _window.VisibleCount; } }
        public float Scroll { get { return _window.Scroll; } }
        public int First { get { return _window.First; } }
        public float Pitch { get { return _pitch; } }
        public float Peek { get { return _peek; } }
        public bool IsScrolling { get { return _direction != 0; } }

        public void Configure(IHandLayoutStrategy strategy, float pitch, float peek, float speed, float snapTime)
        {
            _strategy = strategy != null ? strategy : new LinearHandLayout();
            _pitch = Mathf.Max(1f, pitch);
            _peek = Mathf.Max(0f, peek);
            _speed = Mathf.Max(0.05f, speed);
            _snapTime = Mathf.Max(0.01f, snapTime);
        }

        /// <summary>张数/容量变化。center = true 时开局居中（只在初始化用）。</summary>
        public void SetCounts(int total, int visibleCount, bool center)
        {
            visibleCount = Mathf.Max(1, visibleCount);
            if (center) _window.Reset(total, visibleCount, true);
            else _window.SetCounts(total, visibleCount);

            _direction = 0;
            _snapping = false;
        }

        /// <summary>hover 感应区时设方向（-1/+1）；0 = 停止并吸附。</summary>
        public void SetScrollDirection(int direction)
        {
            direction = Mathf.Clamp(direction, -1, 1);
            if (direction == _direction) return;

            _direction = direction;
            if (direction != 0)
            {
                _snapping = false;
                return;
            }
            BeginSnap();
        }

        /// <summary>拖拽开始等需要"立刻停住并吸附"的场合。</summary>
        public void StopAndSnap()
        {
            _direction = 0;
            BeginSnap();
        }

        /// <summary>直接跳到某个窗口左端（排序后保证目标可见）。</summary>
        public void JumpTo(int first)
        {
            _window.JumpTo(first);
            _direction = 0;
            _snapping = false;
        }

        /// <summary>每帧推进。deltaTime 由调用方传入（测试可以喂固定值）。</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            if (_direction != 0)
            {
                _window.ScrollBy(_direction * _speed * deltaTime);

                bool atEnd = (_direction < 0 && !_window.CanScrollLeft)
                          || (_direction > 0 && !_window.CanScrollRight);
                if (atEnd)
                {
                    _direction = 0;
                    BeginSnap();
                }
                return;
            }

            if (!_snapping) return;

            float current = _window.Scroll;
            float target = _snapTarget;

            if (Mathf.Abs(target - current) < 0.0005f)
            {
                _window.SetScroll(target);
                _snapping = false;
                return;
            }

            // 按"剩余距离 / 吸附时长"给速度：近距离不会拖很久，远距离也不会瞬移
            float span = Mathf.Max(1f, Mathf.Abs(target - current));
            float step = span / _snapTime * deltaTime;
            _window.SetScroll(Mathf.MoveTowards(current, target, step));
        }

        /// <summary>算这一帧每张牌的槽位。</summary>
        public HandSlot[] Arrange()
        {
            return _strategy.Arrange(new HandLayoutInput
            {
                Total = _window.Total,
                VisibleCount = _window.VisibleCount,
                Scroll = _window.Scroll,
                Pitch = _pitch,
                StackPeek = _peek,
            });
        }

        private void BeginSnap()
        {
            _snapTarget = _window.SnapTarget;
            _snapping = true;
        }
    }
}
