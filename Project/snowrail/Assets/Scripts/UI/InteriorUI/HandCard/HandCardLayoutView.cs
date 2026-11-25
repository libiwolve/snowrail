// =============================================================================
// HandCardLayoutView.cs —— 手牌布局的"视图侧"
//
// 职责：推进窗口 → 算槽位 → 把结果写到透明代理（位置 / 射线 / 层级）→ 摆感应区。
// 不碰手牌数据、不碰拖拽、不碰 3D 模型；这些由 HandCardHud / HandCardModelPresenter 负责。
//
// ★ 纯 C# 类（不是 MonoBehaviour）：可以在编辑器里 new 出来做断言，不必进 Play。
// ★ 坐标口径：CardRoot 局部坐标，x=0 是容器中心；显示区左缘 = _originX。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Snowrail.Cards;

namespace Snowrail.UI
{
    /// <summary>
    /// 手牌布局的表现应用层：窗口推进、槽位落位、射线开关、感应区摆放。
    /// 由 <see cref="HandCardHud"/> 在 Awake 里创建并每帧喂入视图列表。
    /// </summary>
    public sealed class HandCardLayoutView
    {
        private HandCardLayoutSettings _settings;
        private RectTransform _cardRoot;
        private RectTransform _viewport;
        private HandScrollZone _scrollLeft;
        private HandScrollZone _scrollRight;

        private readonly HandLayoutController _controller = new HandLayoutController();
        private HandSlot[] _slots = new HandSlot[0];
        private readonly Dictionary<HandCardView, int> _depths = new Dictionary<HandCardView, int>();
        private readonly HashSet<HandCardView> _stacked = new HashSet<HandCardView>();

        private float _originX;              // 显示区左缘在 CardRoot 局部坐标里的 x
        private bool _centeredOnce;
        private bool _userInteracted;        // 卷过/排序过之后，重建时不再自动居中

        private bool _warnedNoSettings;
        private bool _warnedNoZones;
        private bool _logged;
        private HandScrollZone _activeScrollZone;

        // 脏检查：窗口 / 张数 / 宽度都没变时不重算、不写 RectTransform
        private bool _dirty = true;
        private float _lastScroll = float.NaN;
        private float _lastRootWidth = -1f;

        /// <summary>TickAndApply 跑过多少帧（诊断用：0 = HUD 的 Update 没跑到）。</summary>
        public int LayoutTicks { get; private set; }

        /// <summary>窗口状态（只读，给诊断/外部查询）。</summary>
        public HandWindowState Window { get { return _controller.Window; } }

        /// <summary>是否已完成接线（有 CardRoot）。</summary>
        public bool Configured { get { return _cardRoot != null; } }

        /// <summary>
        /// 接线：禁用容器上的 HorizontalLayoutGroup、读取配置、订阅左右感应区。
        /// ★ 位置全部由 HandLayoutController 写；布局组会把写进去的位置拉回去，必须关掉。
        /// </summary>
        public void Configure(HandCardLayoutSettings settings, RectTransform cardRoot,
                              RectTransform viewport, HandScrollZone scrollLeft, HandScrollZone scrollRight)
        {
            _settings = settings;
            _cardRoot = cardRoot;
            _viewport = viewport;
            _scrollLeft = scrollLeft;
            _scrollRight = scrollRight;

            if (_cardRoot != null)
            {
                var group = _cardRoot.GetComponent<HorizontalLayoutGroup>();
                if (group != null && group.enabled)
                {
                    group.enabled = false;
                    Debug.LogWarning("[Cards] 手牌容器上有 HorizontalLayoutGroup，已禁用（布局改由 HandLayoutController 接管）。");
                }
            }

            if (_settings == null)
            {
                if (!_warnedNoSettings)
                {
                    _warnedNoSettings = true;
                    Debug.LogWarning("[Cards] 没有指定 HandCardLayoutSettings：用默认参数且不能卷动。" +
                                     "在 Assets/Settings/Cards/ 建一份并拖到 HandCardHud 上。");
                }
                _controller.Configure(new LinearHandLayout(), 168f, 10f, 8f, 0.12f);
            }
            else
            {
                _controller.Configure(new LinearHandLayout(), _settings.Pitch, _settings.StackPeek,
                                      _settings.ScrollSpeed, _settings.SnapTime);
            }

            // 方向由这里统一保证：左 = -1、右 = +1（避免 Inspector 配反）
            if (_scrollLeft != null)
            {
                if (_scrollLeft.Direction != -1) _scrollLeft.Configure(-1);
                _scrollLeft.HoverChanged += OnScrollHover;
            }
            if (_scrollRight != null)
            {
                if (_scrollRight.Direction != 1) _scrollRight.Configure(1);
                _scrollRight.HoverChanged += OnScrollHover;
            }

            if (!_warnedNoZones && (_scrollLeft == null || _scrollRight == null))
            {
                _warnedNoZones = true;
                Debug.LogWarning("[Cards] 没有接满左右 HandScrollZone：手牌溢出时不能卷动（仍会铺开显示）。");
            }

            _dirty = true;
        }

        /// <summary>每帧：推进卷动窗口并落位。HUD 的 Update 调用。</summary>
        public void TickAndApply(IReadOnlyList<HandCardView> views, float deltaTime)
        {
            LayoutTicks++;
            _controller.Tick(deltaTime);
            Apply(views);
        }

        /// <summary>下一帧强制重算（增删牌 / 排序 / 拖拽回位后调用）。</summary>
        public void Invalidate()
        {
            _dirty = true;
        }

        /// <summary>拖拽开始：停卷动并吸附。</summary>
        public void StopAndSnap()
        {
            _controller.StopAndSnap();
            _dirty = true;
        }

        /// <summary>用户卷过/排序过：之后重建不再自动居中。</summary>
        public void MarkUserInteracted()
        {
            _userInteracted = true;
        }

        public void RevealFirst()
        {
            _userInteracted = true;
            _activeScrollZone = null;
            _controller.JumpTo(0);
            _dirty = true;
        }

        public void ScrollWheel(float delta)
        {
            _userInteracted = true;
            _activeScrollZone = null;
            _controller.JumpTo(Mathf.RoundToInt(_controller.Scroll) +
                (delta > 0 ? 1 : -1) * Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(delta))));
            _dirty = true;
        }

        /// <summary>3D 卡层级：越大越靠前（与 CardStageRenderer.Place 的 order 语义一致）。</summary>
        public int OrderOf(HandCardView view, HandCardView hovered)
        {
            if (view.IsDragging) return 480;
            if (view == hovered) return 460;
            int depth = _depths.TryGetValue(view, out int value) ? value : 0;
            return Mathf.Clamp(depth, 0, 449);
        }

        /// <summary>拖回手牌区时，落点 localX 应插入到第几张之前。</summary>
        public int ComputeInsertIndex(float localX, IReadOnlyList<HandCardView> views)
        {
            for (int i = 0; i < views.Count && i < _slots.Length; i++)
            {
                var v = views[i];
                if (v == null || v.Rect == null) continue;

                float center = _originX + _slots[i].X + v.Rect.rect.width * 0.5f;
                if (localX < center) return i;
            }
            return views.Count;   // 落在最后一张右边 → 末尾
        }

        /// <summary>视图被移除时清掉它的缓存（避免字典持有已销毁对象）。</summary>
        public void Forget(HandCardView view)
        {
            if (view == null) return;
            _depths.Remove(view);
            _stacked.Remove(view);
        }

        /// <summary>整批清空（手牌为空 / 换绑时）。</summary>
        public void ResetViews()
        {
            _slots = new HandSlot[0];
            _depths.Clear();
            _stacked.Clear();
            _dirty = true;
        }

        /// <summary>与 HUD 同生共死：退订感应区。</summary>
        public void Dispose()
        {
            if (_scrollLeft != null) _scrollLeft.HoverChanged -= OnScrollHover;
            if (_scrollRight != null) _scrollRight.HoverChanged -= OnScrollHover;
        }

        // ---------------------------------------------------------------------
        //  内部：算 + 写
        // ---------------------------------------------------------------------

        private void Apply(IReadOnlyList<HandCardView> views)
        {
            if (_cardRoot == null) return;

            int total = views.Count;
            int visible = ComputeVisibleCount();
            float rootWidth = _cardRoot.rect.width;

            bool countsChanged = total != _controller.Total || visible != _controller.VisibleCount;

            if (!_centeredOnce || (countsChanged && !_userInteracted))
            {
                _controller.SetCounts(total, visible, true);   // 开局居中（设计 §4.4）
                _centeredOnce = true;
            }
            else if (countsChanged)
            {
                _controller.SetCounts(total, visible, false);
            }

            bool scrollChanged = !Mathf.Approximately(_controller.Scroll, _lastScroll);
            bool widthChanged = !Mathf.Approximately(rootWidth, _lastRootWidth);
            if (!_dirty && !countsChanged && !scrollChanged && !widthChanged) return;

            _slots = _controller.Arrange();

            if (!_logged)
            {
                _logged = true;
                Debug.Log($"[Cards] 手牌布局：{total} 张 / 显示 {visible} / first {_controller.First} / " +
                          $"配置 {(_settings != null ? _settings.name : "默认（未指定资产）")}");
            }

            float displayWidth = visible * _controller.Pitch;
            _originX = -rootWidth * 0.5f + (rootWidth - displayWidth) * 0.5f;

            bool anyDragging = false;
            for (int i = 0; i < views.Count && i < _slots.Length; i++)
            {
                ApplySlot(views[i], _slots[i]);
                if (views[i] != null && views[i].IsDragging) anyDragging = true;
            }

            LayoutScrollZones(displayWidth);

            _lastScroll = _controller.Scroll;
            _lastRootWidth = rootWidth;
            _dirty = anyDragging;   // 拖拽中的牌这帧没被摆位，下一帧再来一次
        }

        private void ApplySlot(HandCardView view, HandSlot slot)
        {
            if (view == null || view.Rect == null) return;

            _depths[view] = slot.Depth;

            bool wasStacked = _stacked.Contains(view);
            if (wasStacked != slot.Stacked)
            {
                SetStacked(view, slot.Stacked);
                if (slot.Stacked) _stacked.Add(view);
                else _stacked.Remove(view);
            }

            if (view.IsDragging) return;   // 拖拽中的牌跟手，不要抢它的位置

            var rect = view.Rect;

            // ★ x 和 y 都要写：拖拽时卡片被摆到指针位置（y 已经变了），
            //   只写 x 会让它永远停在拖拽时的高度上，看起来"回不了位"。
            var target = new Vector2(_originX + slot.X + rect.rect.width * 0.5f, 0f);
            if (rect.anchoredPosition != target) rect.anchoredPosition = target;

            if (!Mathf.Approximately(slot.Rotation, 0f))
                rect.localRotation = Quaternion.Euler(0f, 0f, slot.Rotation);
            else if (rect.localRotation != Quaternion.identity)
                rect.localRotation = Quaternion.identity;
        }

        /// <summary>堆叠区的牌不接收射线（不可点击 / 拖拽 / 悬停）；进入显示区再打开。</summary>
        private static void SetStacked(HandCardView view, bool stacked)
        {
            var image = view.Background;
            if (image != null) image.raycastTarget = !stacked;

            var group = view.Group;
            if (group != null) group.blocksRaycasts = !stacked;
        }

        /// <summary>显示区容量：配置指定优先，否则按容器宽度 / 槽距算。</summary>
        private int ComputeVisibleCount()
        {
            if (_settings != null && _settings.MaxVisible > 0) return _settings.MaxVisible;

            var rect = _viewport != null ? _viewport : _cardRoot;
            float width = rect != null ? rect.rect.width : 0f;
            if (width <= 1f) return 1;
            return Mathf.Max(1, Mathf.FloorToInt(width / Mathf.Max(1f, _controller.Pitch)));
        }

        /// <summary>把左右感应区摆到显示区外侧，并只在"确实还能往这个方向卷"时启用。</summary>
        private void LayoutScrollZones(float displayWidth)
        {
            float extra = _settings != null ? _settings.StackHitExtra : 24f;
            float span = 2f * _controller.Peek + extra;

            // ★ 用"标记还能不能动"而不是"窗口左端是否 > 0"：
            //   后者在卷到 first=0 的瞬间会把感应区 SetActive(false)，指针被迫 Exit →
            //   吸附回 1 → 感应区又出现 → Enter，形成"抖动且滑不出来"的死循环。
            bool showLeft = _controller.Window.CanScrollLeft;
            bool showRight = _controller.Window.CanScrollRight;

            PlaceZone(_scrollLeft, showLeft, _originX - span * 0.5f, span);
            PlaceZone(_scrollRight, showRight, _originX + displayWidth + span * 0.5f, span);
        }

        private static void PlaceZone(HandScrollZone zone, bool show, float centerX, float width)
        {
            if (zone == null) return;

            if (!(zone.transform is RectTransform rt))
            {
                Debug.LogWarning($"[Cards] 感应区 {zone.name} 不是 UI 节点（缺 RectTransform），已忽略。", zone);
                return;
            }

            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, HandCardHud.CardHeight);
            rt.anchoredPosition = new Vector2(centerX, 0f);

            if (zone.gameObject.activeSelf != show) zone.gameObject.SetActive(show);
        }

        private void OnScrollHover(HandScrollZone zone, bool hovered)
        {
            if (hovered)
            {
                _activeScrollZone = zone;
                _userInteracted = true;
                _controller.SetScrollDirection(zone.Direction);
                _dirty = true;
            }
            else if (_activeScrollZone == zone)
            {
                _activeScrollZone = null;
                _controller.SetScrollDirection(0);
                _dirty = true;
            }
        }
    }
}
