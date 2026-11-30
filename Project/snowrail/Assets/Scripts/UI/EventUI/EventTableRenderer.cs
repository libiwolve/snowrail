// =============================================================================
//  EventTableRenderer.cs —— 把小牌桌的坐标画成 GameObject
//  归属：UI（表现层）。由 EventTableView 持有（不是 MonoBehaviour）。
//
//  ★ 每次 Render 清空重画。为什么够用：
//    坐标已经是"只增不改"的（EventTableLayout），所以重建出来的东西位置完全一样，
//    视觉上不会跳；节点最多十几个，重建比维护一套复用表便宜得多。
//
//  ★ 它不碰 IEventRegistry：卡牌图纸、暂存状态、是否已结束，全部从 EventTableView 读。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Cards;      // HandCardDropZone / HandCardDropAction / HandCardView
using Snowrail.Core;       // CardData
using Snowrail.Events;     // EventSlotPlacement / EventStatus
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    internal sealed partial class EventTableRenderer
    {
        private readonly EventTableView _view;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        // ---- 3D 化：牌桌自己的渲染层（第 3 个 Stage）----
        private static readonly Color Transparent = new Color(0f, 0f, 0f, 0f);
        private static GameObject _placeholderPrefab;

        private CardStageRenderer _stage;
        private readonly List<RectTransform> _proxyRects = new List<RectTransform>();
        private readonly List<CardData> _proxyCards = new List<CardData>();
        private readonly List<Transform> _models = new List<Transform>();
        private readonly Dictionary<int, RectTransform> _slotRects = new Dictionary<int, RectTransform>();
        private RectTransform _firstOfferRect;

        public bool TryGetOfferRect(out RectTransform rect)
        {
            rect = _firstOfferRect;
            return rect != null;
        }

        public EventTableRenderer(EventTableView view) => _view = view;

        public int SpawnedCount => _spawned.Count;

        public bool TryGetSlotRect(int slotIndex, out RectTransform rect) =>
            _slotRects.TryGetValue(slotIndex, out rect);

        // A read-only position snapshot for the end-of-chain presentation.
        public bool TryCaptureCard(CardData data, ref int after, out Rect screenRect)
        {
            screenRect=default;
            for(int i=after;i<_proxyCards.Count;i++)
            {
                if(_proxyCards[i]!=data || !_proxyRects[i])continue;
                var corners=new Vector3[4];_proxyRects[i].GetWorldCorners(corners);
                screenRect=Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
                after=i+1;return true;
            }
            return false;
        }

        public void Clear()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                GameObject go = _spawned[i];
                if (go == null) continue;
                go.SetActive(false);                       // ★ Destroy 是帧末才生效，先藏掉免得这一帧还画着
                if (Application.isPlaying) Object.Destroy(go);
                else Object.DestroyImmediate(go);
            }
            _spawned.Clear();
            _slotRects.Clear();

            // 3D 卡跟着一起清（Stage 不拆，下次直接复用）
            for (int i = 0; i < _models.Count; i++)
            {
                var model = _models[i];
                if (model == null) continue;
                if (_stage != null) _stage.Untrack(model);
                model.gameObject.SetActive(false);         // 同上：否则本帧相机还会找到它
                if (Application.isPlaying) Object.Destroy(model.gameObject);
                else Object.DestroyImmediate(model.gameObject);
            }
            _models.Clear();
            _proxyRects.Clear();
            _proxyCards.Clear();
        }

        /// <summary>牌桌彻底不用了（窗口销毁）：连 Stage 一起拆。</summary>
        public void Dispose()
        {
            Clear();
            if (_stage != null)
            {
                Object.Destroy(_stage.gameObject);
                _stage = null;
            }
        }

        // ---------------------------------------------------------------------
        //  3D 卡
        // ---------------------------------------------------------------------

        /// <summary>
        /// 建牌桌自己的渲染层：RawImage 挂在 <b>[Viewport]</b> 里（不是 [Table]）——
        /// 牌桌内容是滚动的，RawImage 得固定不动，卡的屏幕坐标每帧重算。
        /// </summary>
        private void EnsureStage()
        {
            if (_stage != null) return;

            var parent = _view.transform.parent as RectTransform;
            if (parent == null) parent = (RectTransform)_view.transform;

            _stage = CardStageRenderer.Create("[CardStage-Table]", parent, fullscreen: false);
        }

        /// <summary>
        /// 卡牌位置的透明代理（看不见，只负责“这张卡该在哪、多大”）。
        /// ★ 需要点击的调用方自己把 Image.raycastTarget 打开。
        /// </summary>
        private RectTransform CardProxy(CardData data, float x, float y, Vector2 size)
        {
            var rt = NewRect("CardProxy", size, x, y);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Transparent;
            img.raycastTarget = false;

            _proxyRects.Add(rt);
            _proxyCards.Add(data);
            return rt;
        }

        /// <summary>Render 末尾统一派发 3D 模型（代理和模型按下标一一对应，没模型的留 null）。</summary>
        private void SpawnModels()
        {
            EnsureStage();
            if (_stage == null) return;

            for (int i = 0; i < _proxyRects.Count; i++)
            {
                CardData data = _proxyCards[i];

                // ★ 没有卡牌的模块（demand / settlement 那类）不派发模型。
                //   以前用占位卡顶上，结果牌桌上凭空多出一张灰色方牌。
                if (data == null)
                {
                    _models.Add(null);
                    continue;
                }

                GameObject prefab = data.ModelPrefab != null ? data.ModelPrefab : Placeholder;
                if (prefab == null)
                {
                    _models.Add(null);
                    continue;
                }

                var model = Object.Instantiate(prefab, _stage.StageRoot, false);
                model.name = "Model_" + data.Id;
                _stage.Track(model.transform);
                _models.Add(model.transform);
            }
        }

        /// <summary>桌面上的节点牌（没有就返回 null，调用方退回图纸）。</summary>
        private static CardInstance NodeOf(EventSystem.TableCards table, int stepIndex)
        {
            if (table != null && table.Nodes.TryGetValue(stepIndex, out CardInstance card)) return card;
            return null;
        }

        /// <summary>每帧把代理的位置/尺寸写给 3D 卡 —— 牌桌滚动、槽位变宽都会自动跟随。</summary>
        public void SyncPositions()
        {
            if (_stage == null) return;

            for (int i = 0; i < _proxyRects.Count && i < _models.Count; i++)
            {
                var proxy = _proxyRects[i];
                var model = _models[i];
                if (proxy == null || model == null) continue;

                _stage.Place(model, proxy, proxy.GetSiblingIndex());
            }
        }

        private static GameObject Placeholder
        {
            get
            {
                if (_placeholderPrefab == null)
                    _placeholderPrefab = Resources.Load<GameObject>("Cards/Card_Placeholder");
                return _placeholderPrefab;
            }
        }

        // ---------------------------------------------------------------------
        //  主入口
        // ---------------------------------------------------------------------

        /// <param name="showNext">是否允许"剧透"下一跳（= 回应已锁定）。</param>
        /// <param name="isChainEnd">是不是链尾（由引擎算，别自己拿 edges.Count 判）。</param>
        public void Render(IReadOnlyList<StoryStep> history, IReadOnlyList<StorySlotView> slots,
                           IReadOnlyList<StoryExitView> edges, EventStatus status,
                           bool showNext, bool isChainEnd, IEventSnapshot snap,
                           IReadOnlyList<StoryOfferView> offers, IReadOnlyList<CardInstance> picked,
                           EventSystem.TableCards table, EventTableLayout layout)
        {
            Clear();

            int last = history != null ? history.Count - 1 : -1;
            int currentStart = 0;

            // ① 走过的路（含当前节点）
            for (int i = 0; i <= last; i++)
            {
                StoryStep step = history[i];
                EventTableStepLayout l = layout.Steps[i];
                bool isCurrent = i == last;
                if (isCurrent) currentStart = _spawned.Count;

                // ★ 优先用桌面上的那张实物；没有（历史重放/旧数据）就退回图纸
                Card(NodeOf(table, i), step.CardId, l.CardX, 0f, _view.CardSize,
                     isCurrent ? _view.CardColor : _view.CardColorPast);

                if (l.HasContainer) DrawContainer(_view.ResolveCard(step.CardId).Container, l, isCurrent);

                if (isCurrent)
                {
                    if (l.HasSlots) DrawCurrentSlots(slots, l);
                }
                else
                {
                    // 走过的步：玩家当时出的牌画在**槽位原来的位置**（东西不许挪）
                    DrawPlayedCards(step, l);

                    if (layout.Steps.TryGetValue(i + 1, out EventTableStepLayout next))
                        Arrow(l.ContentRight, next.CardX, 0f, step.TakenExitLabel, _view.EdgeLit);
                }

                // ★ 以下两条都**不能**挂在 else 里：结算正好是链尾/结算后没推进时，
                //   这一步永远是"当前步"，挂在 else 里就永远画不到。
                //   没确认时 Settled 还空着，多调一次是无害的空转。
                if (l.ArrowOnly) DrawRetained(table, i, l);

                // 结算步没有实体方框，内容就是那根箭头 ⇒ **无条件**画，
                // 否则确认之后那段预留宽度会变成一片空白。
                if (l.ArrowOnly) Arrow(l.CardX, l.ContentRight, 0f, null, _view.EdgeDim);
            }

            // ② 右侧那块：结束标记 / 奖励 / 下一跳
            //   ★ 系统发事件、还在等回应时**不剧透后续路径**（引擎语义：ResponseLocked 之后箭头才亮）
            float rightX = layout.CursorX;
            EventTableStepLayout cur = last >= 0 ? layout.Steps[last] : null;
            bool hasEdges = edges != null && edges.Count > 0;

            if (isChainEnd)
            {
                // ★ 终局优先：不再画 offers / 出口预览，避免 Resolved 后残留废弃箭头。
                Trunk(cur, rightX);
                DrawEndMark(rightX);
            }
            else if (offers != null && offers.Count > 0 && !showNext)
            {
                // 结算模块：还没提交 ⇒ 候选挂在箭头两侧（提交后 showNext 为真，走下面的出口/结束分支）
                Trunk(cur, rightX);
                DrawSettlement(offers, picked, table, cur != null ? cur.CardX : rightX);
            }
            else if (showNext && hasEdges)
            {
                Trunk(cur, rightX);
                for (int i = 0; i < edges.Count; i++)
                {
                    StoryExitView edge = edges[i];
                    float y = EventTableLayout.StackY(i, edges.Count, _view.SlotSize.y + _view.RowGap);

                    Arrow(rightX, rightX + _view.Gap, y, edge.Label,
                          edge.Available ? _view.EdgeLit : _view.EdgeDim);
                    // 下一跳还没发生 ⇒ 没有实例，只能拿图纸预览
                    Card(null, edge.ToCardId ?? edge.ToModuleId ?? "?",
                         rightX + _view.Gap, y, _view.CardSize,
                         edge.Available ? _view.CardColorPast : _view.GhostColor);
                }
            }
            // else：等待回应 + 有出边 ⇒ 什么都不画（不剧透）

            CaptureCurrentBounds(currentStart, offers != null && offers.Count > 0 && !showNext && !isChainEnd);

            // ★ 所有卡位都排好了，最后统一派发 3D 模型
            SpawnModels();

            // ★ 立刻摆一次：新模型刚实例化时在原点、scale=1，
            //   等 LateUpdate 才摆的话，本帧相机先跑的就会渲染出一张“原点上的小卡”。
            SyncPositions();
        }

        public Rect? CurrentBounds { get; private set; }

        private void CaptureCurrentBounds(int start, bool offers)
        {
            CurrentBounds = null;
            var corners = new Vector3[4];
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = start; i < _spawned.Count; i++)
            {
                var rt = _spawned[i].transform as RectTransform;
                if (!rt) continue;
                rt.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    Vector2 local = _view.transform.InverseTransformPoint(corner);
                    min = Vector2.Min(min, local);
                    max = Vector2.Max(max, local);
                }
            }
            if (float.IsInfinity(min.x)) return;
            // Reserve selected-card travel before picking, so selection never moves the table.
            if (offers) { min.y -= EventTableLayout.SlideOut; max.y += EventTableLayout.SlideOut; }
            CurrentBounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // ---------------------------------------------------------------------
        //  走过的步
        // ---------------------------------------------------------------------

        private void DrawCurrentSlots(IReadOnlyList<StorySlotView> slots, EventTableStepLayout l)
        {
            for (int k = 0; k < slots.Count; k++)
            {
                StorySlotView slot = slots[k];
                float y = l.SlotY.TryGetValue(slot.Index, out float sy) ? sy : 0f;

                // ★ 有事件牌才拉箭头；没卡的模块（demand）槽位就顶在卡位上
                if (l.HasCard && l.SlotsX > l.CardRight + 1f)
                    Arrow(l.CardRight, l.SlotsX, y, null, _view.EdgeDim);

                Slot(slot, l.SlotsX, y);
            }
        }

        /// <summary>把某一步玩家出过的牌画出来，连「事件牌 → 这张牌」的箭头一起补上。</summary>
        private void DrawPlayedCards(StoryStep step, EventTableStepLayout l)
        {
            if (step.Placements == null || step.Placements.Count == 0) return;

            float fromX = l.CardRight;

            for (int p = 0; p < step.Placements.Count; p++)
            {
                EventSlotPlacement placement = step.Placements[p];
                // 模型层不存实例，所以这里只能拿图纸；实例由 UI 侧另行持有（设计 A4-5）

                if (l.HasSlots && l.SlotY.TryGetValue(placement.SlotIndex, out float y))
                {
                    if (l.HasCard && l.SlotsX > fromX + 1f) Arrow(fromX, l.SlotsX, y, null, _view.EdgeDim);
                    Card(null, placement.CardDataId, l.SlotsX, y, _view.SlotSize, _view.PlayedColor);
                }
                else if (p < l.FallbackX.Count)
                {
                    Arrow(fromX, l.FallbackX[p], 0f, null, _view.EdgeDim);
                    Card(null, placement.CardDataId, l.FallbackX[p], 0f, _view.SmallSize, _view.PlayedColor);
                    fromX = l.FallbackX[p] + _view.SmallSize.x;
                }
            }
        }

        // ---------------------------------------------------------------------
        //  槽位
        // ---------------------------------------------------------------------

        private void Slot(StorySlotView slot, float x, float y)
        {
            int slotIndex = slot.Index;
            CardInstance staged = _view.StagedOf(slotIndex);
            CardData engineFilled = staged == null ? _view.ResolveCard(slot.FilledCardDataId) : null;
            bool filled = staged != null || !string.IsNullOrEmpty(slot.FilledCardDataId);
            CardData shown = staged != null ? staged.Data : engineFilled;

            var rt = NewRect("Slot", _view.SlotSize, x, y);
            _slotRects[slotIndex] = rt;

            // 热区：吃投放 / 点击。★ uGUI 射线不看 alpha，全透明也能命中
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            if (filled)
            {
                // ★ 打上牌就把那张牌照常画成 3D 卡（槽位只是个位置，不是"永远空着的框"）
                if (shown != null) CardProxy(shown, x, y, _view.SlotSize);

                if (staged != null && !_view.IsFinished)
                {
                    EventCardVisual.Label(
                        EventCardVisual.Child(rt, "Hint", new Vector2(0f, -20f), new Vector2(0f, -2f)),
                        "点一下取回", 13, EventCardVisual.WithAlpha(_view.LabelColor, 0.7f), TextAnchor.MiddleCenter);
                }
            }
            else
            {
                // 空槽：卡牌形状的闪烁虚线框（不铺底色，卡面上看到的还是牌桌）
                var dashRt = EventCardVisual.Child(rt, "Dash", Vector2.zero, Vector2.zero);
                var dash = DashedRectGraphic.Attach(dashRt, _view.LabelColor);

                string title = string.IsNullOrEmpty(slot.Label) ? "回应" : slot.Label;
                EventCardVisual.Label(
                    EventCardVisual.Child(rt, "Label", new Vector2(6f, 0f), new Vector2(-6f, -6f)),
                    title, 16, _view.LabelColor, TextAnchor.UpperCenter);
                EventCardVisual.Label(
                    EventCardVisual.Child(rt, "Hint", new Vector2(6f, 6f), new Vector2(-6f, -34f)),
                    slot.Optional ? "可选 · 拖牌进来" : "拖牌进来", 13,
                    EventCardVisual.WithAlpha(_view.LabelColor, 0.7f), TextAnchor.LowerCenter);

                rt.gameObject.AddComponent<EventTableSlotPulse>().Configure(dash, false);
            }

            // 点一下取回
            if (staged != null && !_view.IsFinished)
            {
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = hit;
                int captured = slotIndex;
                btn.onClick.AddListener(() => _view.ClearStaged(captured));
            }

            // 投放：★ 复用现成的 HandCardDropZone（Custom），不再自己写一套 IDropHandler
            //   平时不铺底色（只有虚线框），拖牌悬停时才亮成 SlotHoverColor
            if (!_view.IsFinished && !filled)
            {
                var zone = rt.gameObject.AddComponent<HandCardDropZone>();
                zone.Configure(HandCardDropAction.Custom, Color.clear, _view.SlotHoverColor);

                int captured = slotIndex;
                zone.DropRequested += (view, action, _) =>
                {
                    if (action != HandCardDropAction.Custom || view == null) return;
                    _view.StageCard(captured, view.Card);
                };
            }
        }

        // ---------------------------------------------------------------------
        //  奖励 / 结束
        // ---------------------------------------------------------------------

        /// <summary>一张结算候选：来自第几栏 + 图纸 id + 桌面上的实物。</summary>
        private struct OfferItem
        {
            public int Source;          // 第几栏（同栏的两张之间不画栏间隔）
            public string DataId;       // 图纸 id（实物缺失时退回）
            public CardInstance Card;   // 桌面上的实物（同图纸两张靠引用区分）
            public string Header;       // 只有每栏第一张带标题
        }

        /// <summary>
        /// 画结算候选：**挂在箭头两侧** —— 奖励在上、惩罚在下，候选相互重叠，点一条 = 选中/取消。
        /// ★ 候选的实物来自桌面（<c>table.Offers</c>，先栏后张），同图纸两张靠引用区分。
        /// </summary>
        private void DrawSettlement(IReadOnlyList<StoryOfferView> offers, IReadOnlyList<CardInstance> picked,
                                    EventSystem.TableCards table, float x)
        {
            _firstOfferRect = null;
            var up = new List<OfferItem>();
            var down = new List<OfferItem>();

            // ★ 扁平下标先栏后张，必须与 EventSystem.BuildOffers 的造牌顺序一致
            int flat = 0;

            for (int o = 0; o < offers.Count; o++)
            {
                StoryOfferView offer = offers[o];
                string[] ids = offer.CardIds != null ? offer.CardIds : System.Array.Empty<string>();
                if (ids.Length == 0) continue;

                List<OfferItem> row = offer.Kind == SettlementKind.Penalty ? down : up;
                string header = HeaderOf(offer);

                for (int c = 0; c < ids.Length; c++, flat++)
                {
                    row.Add(new OfferItem
                    {
                        Source = o,
                        DataId = ids[c],
                        Card = table != null && flat < table.Offers.Count ? table.Offers[flat] : null,
                        Header = c == 0 ? header : null,
                    });
                }
            }

            DrawOfferRow(up, +1f, picked, x, interactive: true);
            DrawOfferRow(down, -1f, picked, x, interactive: true);
        }

        /// <summary>已翻篇的结算步：没被选走的候选**留在原地**（只读，不可点、不滑出、无虚线框）。</summary>
        private void DrawRetained(EventSystem.TableCards table, int stepIndex, EventTableStepLayout l)
        {
            if (table == null || !table.Settled.TryGetValue(stepIndex, out List<EventSystem.TableCards.OfferRecord> records))
                return;
            if (records == null || records.Count == 0) return;

            var up = new List<OfferItem>();
            var down = new List<OfferItem>();
            for (int i = 0; i < records.Count; i++)
            {
                EventSystem.TableCards.OfferRecord rec = records[i];
                if (rec.Card == null) continue;

                var item = new OfferItem { Source = rec.OfferIndex, Card = rec.Card };
                if (rec.Kind == SettlementKind.Penalty) down.Add(item);
                else up.Add(item);
            }

            DrawOfferRow(up, +1f, null, l.CardX, interactive: false);
            DrawOfferRow(down, -1f, null, l.CardX, interactive: false);
        }

        /// <summary>
        /// 画一排候选。`side = +1` 在上（奖励）/ `-1` 在下（惩罚）。
        /// ★ 组内相邻两张只差一个步进：非最后一张的命中条宽 = `StepX`，正好对上它露出来的那一条，
        ///   互不重叠；**每组最后一张右侧没有下一张压着，命中条用整张卡宽**，否则右半边点不到。
        ///   命中条固定画在**滑出前**的行上，滑出去也点得回来。
        /// </summary>
        private void DrawOfferRow(List<OfferItem> items, float side, IReadOnlyList<CardInstance> picked,
                                  float x, bool interactive)
        {
            if (items == null || items.Count == 0) return;

            Vector2 size = _view.SmallSize;
            float stepX = EventTableLayout.StepX(size.x);
            float rowY = side * (EventTableLayout.ArrowGap + size.y * 0.5f);
            float headerY = side * (EventTableLayout.ArrowGap + size.y + EventTableLayout.HeaderGap);

            // ---- ① 标题 + 命中条（与"画哪张"无关，先摆好）----
            int slot = 0, groups = 0, lastSource = int.MinValue;

            for (int k = 0; k < items.Count; k++)
            {
                OfferItem it = items[k];
                if (it.Source != lastSource) { lastSource = it.Source; groups++; }

                float cardX = x + slot * stepX + (groups - 1) * EventTableLayout.GroupGap;
                slot++;

                if (!string.IsNullOrEmpty(it.Header)) Label(it.Header, cardX, headerY);

                // 没有实物（图纸缺失 / 已结束）就不给点
                if (!interactive || _view.IsFinished || it.Card == null) continue;
                if (_firstOfferRect == null)
                    _firstOfferRect = NewRect("GuideOfferTarget", size, cardX, rowY);

                bool lastOfGroup = k + 1 >= items.Count || items[k + 1].Source != it.Source;
                float hitWidth = lastOfGroup ? size.x : stepX;

                // 选中的牌会向上/下"滑出"一段；命中条跟着它走，
                // 否则玩家看到的是滑出去的贴图，点它却没反应（点到的只是原位那条看不见的缝）。
                bool isPicked = interactive && ContainsInstance(picked, it.Card);
                float hitY = rowY + (isPicked ? side * EventTableLayout.SlideOut : 0f);

                var hit = NewRect("Hit", new Vector2(hitWidth, size.y), cardX, hitY);
                var img = hit.gameObject.AddComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0.001f);   // 几乎全透明；★ uGUI 射线不看 alpha
                img.raycastTarget = true;

                var btn = hit.gameObject.AddComponent<Button>();
                btn.targetGraphic = img;
                CardInstance captured = it.Card;             // ★ 按实物，不按下标也不按 id
                btn.onClick.AddListener(() => _view.TogglePick(captured));
            }

            // ---- ② 卡片：按原顺序画 ----
            // ★ 选中只改变纵向位置（滑出），**不改变重叠关系**：
            //   如果按"没选先画、选中的后画"分两遍，选中一张就会把它抬到邻居上面，重叠关系跟着点选跳变。
            slot = 0;
            groups = 0;
            lastSource = int.MinValue;

            for (int k = 0; k < items.Count; k++)
            {
                OfferItem it = items[k];
                if (it.Source != lastSource) { lastSource = it.Source; groups++; }

                float cardX = x + slot * stepX + (groups - 1) * EventTableLayout.GroupGap;
                slot++;

                bool isPicked = interactive && ContainsInstance(picked, it.Card);
                float y = rowY + (isPicked ? side * EventTableLayout.SlideOut : 0f);
                Card(it.Card, it.DataId, cardX, y, size, _view.CardColor);

                if (!isPicked) continue;

                // 选中标记：比卡大一圈的虚线框。
                // ★ 必须比卡大 —— 3D 卡是 RawImage 画的，盖在 [Table] 的 UI 之上，
                //   正好同尺寸的框会被卡整个遮住；大一圈才能露出边框。
                // ★ 也不能和代理塞同一个 GameObject：两个 Graphic 抢一个 CanvasRenderer，后画的会赢。
                var frame = NewRect("PickFrame", size + new Vector2(12f, 12f), cardX, y);
                DashedRectGraphic.Attach(frame, _view.SlotHoverColor);
            }
        }

        /// <summary>「奖励 · 选 0~2 张（可以不选）」这类栏标题。</summary>
        private static string HeaderOf(StoryOfferView offer)
        {
            bool penalty = offer.Kind == SettlementKind.Penalty;
            string range = offer.AllOrNone ? $"整组 {offer.MaxPick} 张" : offer.MinPick == offer.MaxPick
                ? $"选 {offer.MinPick} 张"
                : $"选 {offer.MinPick}~{offer.MaxPick} 张";

            return (penalty ? "惩罚" : "奖励") + " · " + range +
                   (offer.MinPick == 0 ? "（可以不选）" : string.Empty);
        }

        private static bool ContainsInstance(IReadOnlyList<CardInstance> list, CardInstance card)
        {
            if (list == null || card == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], card)) return true;
            }
            return false;
        }

        private void DrawEndMark(float x)
        {
            var rt = NewRect("EndMark", new Vector2(160f, 56f), x, 0f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = _view.IsFinished ? EventCardVisual.WithAlpha(_view.EndColor, 0.45f) : _view.EndColor;
            bg.raycastTarget = true;

            var labelRt = EventCardVisual.Child(rt, "Label", Vector2.zero, Vector2.zero);
            EventCardVisual.Label(labelRt, "结束", 22, Color.white, TextAnchor.MiddleCenter);

            if (_view.IsFinished) return;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(_view.FinishEvent);
        }

        private void Trunk(EventTableStepLayout cur, float rightX)
        {
            if (cur == null || rightX <= cur.ContentRight + 8f) return;
            Arrow(cur.ContentRight, rightX, 0f, null, _view.EdgeDim);
        }

        // ---------------------------------------------------------------------
        //  零件
        // ---------------------------------------------------------------------

        /// <summary>
        /// 一张牌桌卡 = 透明代理 + 3D 模型。`color` 已不再用于绘制（字和图都在 face 贴图里）。
        /// ★ 优先用桌面上的**实物**；没有实物（下一跳预览 / 历史重放）就退回图纸。
        /// </summary>
        private void Card(CardInstance card, string fallbackId, float x, float y, Vector2 size, Color color)
        {
            CardData data = card != null ? card.Data : _view.ResolveCard(fallbackId);
            if (data == null) return;          // 没牌（demand / settlement 模块）就不占卡位
            CardProxy(data, x, y, size);
            // Temporary reused art must still identify the actual narrative result.
            if(data.Kind == CardKind.Event)
            {
                var title=NewRect("结果牌标题",new Vector2(size.x,28),x,y-size.y*.5f-18);
                EventCardVisual.Label(title,data.DisplayName,20,_view.LabelColor,TextAnchor.MiddleCenter);
            }
        }

        private void Arrow(float x0, float x1, float y, string label, Color color)
        {
            var rt = NewRect("Arrow", new Vector2(Mathf.Max(8f, x1 - x0), 3f), x0, y);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;

            if (string.IsNullOrEmpty(label)) return;

            var labelRt = EventCardVisual.Child(rt, "Label", Vector2.zero, Vector2.zero);
            labelRt.anchorMin = new Vector2(0f, 0.5f);
            labelRt.anchorMax = new Vector2(1f, 0.5f);
            labelRt.offsetMin = new Vector2(0f, 4f);
            labelRt.offsetMax = new Vector2(0f, 34f);
            EventCardVisual.Label(labelRt, label, 14, _view.LabelColor, TextAnchor.LowerCenter);
        }

        private void Label(string text, float x, float y)
        {
            var rt = NewRect("Label", new Vector2(Mathf.Max(220f, text.Length * 18f), 28f), x, y);
            EventCardVisual.Label(rt, text, 16, _view.LabelColor, TextAnchor.MiddleLeft);
        }

        private RectTransform NewRect(string name, Vector2 size, float x, float y)
        {
            var rt = EventCardVisual.NewRect(_view.transform, name, size, x, y);
            _spawned.Add(rt.gameObject);
            return rt;
        }
    }
}
