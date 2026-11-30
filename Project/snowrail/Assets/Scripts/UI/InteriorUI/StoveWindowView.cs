using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Snowrail.Core;
using Snowrail.Cards;

namespace Snowrail.UI
{
    /// <summary>火炉窗口内容：时间、火焰、燃料槽、剩余燃料条、下一块冷却条。</summary>
    [DisallowMultipleComponent]
    public sealed class StoveWindowView : MonoBehaviour, IDropHandler
    {
        private const float CardWidth = 180f;
        private const float CardHeight = 250f;

        private IFacilitySystem _facilities;
        private bool _built;
        private bool _subscribed;

        private Text _timeText;
        private Text _flameText;
        private Text _slotHint;
        private RectTransform _slotRoot;
        private RectTransform _dragLayer;
        private Image _fuelFill;
        private Image _cooldownFill;
        private Text _fuelLabel;
        private Text _cooldownLabel;
        private StoveFuelCardView _slotCard;
        public RectTransform FuelSlotRect => _slotRoot;
        public event System.Action<CardInstance> FuelAdded;

        [Header("贴图（留空 = 退回程序占位：文字「火/灭」+ 纯色块）")]
        [Tooltip("燃料条满格对应多少游戏分钟。1 游戏分钟 = 1 秒真实时间，300 ≈ 5 分钟。")]
        [SerializeField] private float _fuelBarFullGameMinutes = 300f;

        [SerializeField] private Sprite _flameOnSprite;
        [SerializeField] private Sprite _flameOffSprite;
        [Tooltip("可选：叠加在火焰上的发光（Additive）。留空不加。")]
        [SerializeField] private Sprite _flameGlowSprite;
        [SerializeField] private Sprite _slotEmptySprite;
        [Tooltip("可选：可放入 / 悬停 / 冷却锁定三态。留空则一直用空槽图。")]
        [SerializeField] private Sprite _slotValidSprite;
        [SerializeField] private Sprite _slotLockedSprite;
        [SerializeField] private Sprite _barTrackSprite;
        [SerializeField] private Sprite _barFuelSprite;
        [SerializeField] private Sprite _barCooldownSprite;
        [SerializeField] private Sprite _timeIconSprite;

        private Image _flameImage;
        private Image _flameGlow;
        private Image _slotImage;
        private Image _timeIcon;

        public void Bind(FacilityState state, IFacilitySystem facilities)
        {
            _facilities = facilities;
            EnsureBuilt();
            Subscribe();
            Refresh();
        }

        private void OnEnable()
        {
            if (_built) Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerDrag == null || _facilities == null)
                return;
            var handCard = eventData.pointerDrag.GetComponent<HandCardView>();
            if (handCard == null || handCard.Card == null) return;

            if (!_facilities.TryAddFuel(CurrentCharacterId(), handCard.Card, out string reason))
            {
                Debug.LogWarning($"[Facilities][Stove] 加燃料失败：{reason}");
                return;
            }
            CardInstance added = handCard.Card;
            CardSfx.PlayDrop(handCard.Card.Data);
            Refresh();
            FuelAdded?.Invoke(added);
        }

        public void TryTakeFuelCard(StoveFuelCardView view)
        {
            if (view == null || view.Card == null || _facilities == null) return;
            if (!_facilities.TryTakeFuel(CurrentCharacterId(), view.Card, out string reason))
            {
                Debug.LogWarning($"[Facilities][Stove] 取回燃料失败：{reason}");
                return;
            }
            Refresh();
        }

        public void OnFuelDragEnd(StoveFuelCardView view)
        {
            if (view != null && view == _slotCard) Refresh();
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;

            var bg = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.001f);
            bg.raycastTarget = true;

            _timeText = NewText(root, "Time", "00:00", 28, Color.white, TextAnchor.UpperLeft);
            SetRect(_timeText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -18f), new Vector2(180f, 42f));
            _timeText.rectTransform.pivot = new Vector2(0f, 1f);

            // 时间图标：有贴图才建，贴在时间文字左侧
            if (_timeIconSprite != null)
            {
                _timeIcon = NewRect("TimeIcon", root).gameObject.AddComponent<Image>();
                _timeIcon.sprite = _timeIconSprite;
                _timeIcon.color = Color.white;
                _timeIcon.raycastTarget = false;
                SetRect((RectTransform)_timeIcon.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(24f, -60f), new Vector2(32f, 32f));
                _timeIcon.transform.SetSiblingIndex(_timeText.transform.GetSiblingIndex());
            }

            _flameText = NewText(root, "Flame", "火", 80, Color.gray, TextAnchor.MiddleCenter);
            SetRect(_flameText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 120f), new Vector2(140f, 140f));

            // 火焰贴图：有图就把文字当兜底藏起来
            if (_flameOnSprite != null || _flameOffSprite != null)
            {
                _flameImage = NewRect("FlameArt", root).gameObject.AddComponent<Image>();
                _flameImage.color = Color.white;
                _flameImage.raycastTarget = false;
                SetRect((RectTransform)_flameImage.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 120f), new Vector2(140f, 140f));
                _flameText.gameObject.SetActive(false);

                if (_flameGlowSprite != null)
                {
                    var glow = NewRect("FlameGlow", root).gameObject.AddComponent<Image>();
                    glow.sprite = _flameGlowSprite;
                    glow.color = new Color(1f, 1f, 1f, 0.55f);
                    glow.raycastTarget = false;
                    SetRect((RectTransform)glow.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, 120f), new Vector2(180f, 180f));
                    glow.transform.SetSiblingIndex(_flameImage.transform.GetSiblingIndex());
                    _flameGlow = glow;
                }
            }

            _slotRoot = NewRect("FuelSlot", root);
            SetRect(_slotRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -55f), new Vector2(CardWidth, CardHeight));
            var slotBg = _slotRoot.gameObject.AddComponent<Image>();
            slotBg.raycastTarget = true;
            if (_slotEmptySprite != null)
            {
                slotBg.sprite = _slotEmptySprite;
                slotBg.type = Image.Type.Sliced;
                slotBg.color = Color.white;
                _slotImage = slotBg;
            }
            else
            {
                slotBg.color = new Color(0.10f, 0.11f, 0.13f, 0.85f);
            }

            _slotHint = NewText(_slotRoot, "Empty", "空槽\n拖入木材 / 煤", 18,
                new Color(0.7f, 0.72f, 0.75f, 1f), TextAnchor.MiddleCenter);
            FullStretch(_slotHint.rectTransform);

            _fuelFill = NewBar(root, "FuelBar", new Vector2(-220f, 0f), _barTrackSprite, _barFuelSprite, out _fuelLabel);
            _cooldownFill = NewBar(root, "CooldownBar", new Vector2(220f, 0f), _barTrackSprite, _barCooldownSprite, out _cooldownLabel);

            _labelLayout(_fuelLabel, "燃料剩余", new Vector2(-220f, -235f));
            _labelLayout(_cooldownLabel, "下一块冷却", new Vector2(220f, -235f));

            BuildDragLayer(root);
            BindHandDropTarget();
        }

        private void BuildDragLayer(RectTransform root)
        {
            var layer = NewRect("StoveDragLayer", root);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            var canvas = layer.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = UISortingOrder.DragLayer;
            layer.gameObject.AddComponent<GraphicRaycaster>();
            _dragLayer = layer;
        }

        private void BindHandDropTarget()
        {
            var hud = HandCardHud.Instance != null ? HandCardHud.Instance : FindObjectOfType<HandCardHud>();
            if (hud == null || hud.Panel == null)
            {
                Debug.LogWarning("[Facilities][Stove] 找不到手牌区，火炉木材无法拖回手牌。");
                return;
            }

            var panel = hud.Panel;
            if (panel.GetComponent<Graphic>() == null)
            {
                var image = panel.gameObject.AddComponent<Image>();
                image.color = new Color(0f, 0f, 0f, 0.001f);
                image.raycastTarget = true;
            }

            var target = panel.GetComponent<WarehouseHandDropTarget>();
            if (target == null) target = panel.gameObject.AddComponent<WarehouseHandDropTarget>();
            target.BindStove(this);
        }

        private void Refresh()
        {
            if (!_built || _facilities == null || _facilities.Stove == null) return;
            StoveState stove = _facilities.Stove;

            float remaining = Mathf.Max(0f, stove.RemainingFuelGameMinutes);
            float cooldown = Mathf.Max(0f, stove.CooldownGameMinutes);
            bool burning = remaining > 0f;

            if (_timeText != null) _timeText.text = FormatMinutes(remaining);
            if (_flameText != null)
            {
                _flameText.color = burning
                    ? new Color(1f, 0.45f, 0.12f, 1f)
                    : new Color(0.35f, 0.35f, 0.38f, 1f);
                _flameText.text = burning ? "火" : "灭";
            }

            // 有贴图就用贴图；没有就继续用上面的文字占位
            if (_flameImage != null)
            {
                Sprite flame = burning ? _flameOnSprite : _flameOffSprite;
                if (flame != null) _flameImage.sprite = flame;
                _flameImage.enabled = flame != null;
            }
            if (_flameGlow != null) _flameGlow.enabled = burning;

            // 燃料条：满格 = _fuelBarFullGameMinutes（默认 300 游戏分钟 ≈ 5 现实分钟），超过直接满。
            float fuelFull = Mathf.Max(1f, _fuelBarFullGameMinutes);
            float cdTotal = Mathf.Max(1f, stove.CooldownTotalGameMinutes);

            if (_fuelFill != null)
                SetBarFill(_fuelFill, remaining / fuelFull);
            if (_cooldownFill != null)
                SetBarFill(_cooldownFill, cooldown / cdTotal);

            // 拖拽中的槽位卡不要被每分钟的燃烧刷新销毁。
            if (_slotCard != null && _slotCard.IsDragging) return;

            if (_slotCard != null) Destroy(_slotCard.gameObject);
            _slotCard = null;

            bool hasFuel = stove.FuelSlot != null && stove.FuelSlot.Count > 0;
            if (_slotHint != null) _slotHint.gameObject.SetActive(!hasFuel);

            // 槽位三态：冷却中 > 有燃料 > 空
            if (_slotImage != null)
            {
                // 冷却中也能放燃料，所以不再用"锁"图标表示冷却。
                Sprite slotSprite = hasFuel && _slotValidSprite != null ? _slotValidSprite
                                  : _slotEmptySprite;
                if (slotSprite != null) _slotImage.sprite = slotSprite;
            }
            if (hasFuel)
            {
                var card = stove.FuelSlot[0];
                var go = new GameObject("StoveSlotCard", typeof(RectTransform), typeof(CanvasGroup));
                var rt = (RectTransform)go.transform;
                rt.SetParent(_slotRoot, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(3f, 3f);
                rt.offsetMax = new Vector2(-3f, -3f);
                _slotCard = go.AddComponent<StoveFuelCardView>();
                _slotCard.Configure(card, this, _dragLayer);
            }
        }

        private void Subscribe()
        {
            if (_subscribed || _facilities == null) return;
            _facilities.Changed += OnFacilityChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            if (_facilities != null) _facilities.Changed -= OnFacilityChanged;
            _subscribed = false;
        }

        private void OnFacilityChanged(FacilityState state)
        {
            if (state is StoveState) Refresh();
        }

        private Image NewBar(RectTransform root, string name, Vector2 position,
                             Sprite trackSprite, Sprite fillSprite, out Text label)
        {
            var track = NewRect(name, root);
            SetRect(track, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(24f, 300f));
            var trackImage = track.gameObject.AddComponent<Image>();
            if (trackSprite != null)
            {
                trackImage.sprite = trackSprite;
                trackImage.type = Image.Type.Sliced;
                trackImage.color = Color.white;
            }
            else
            {
                trackImage.color = new Color(0.08f, 0.09f, 0.11f, 0.9f);
            }

            var fill = NewRect("Fill", track);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(3f, 3f);
            fill.offsetMax = new Vector2(-3f, -3f);
            var fillImage = fill.gameObject.AddComponent<Image>();
            if (fillSprite != null)
            {
                fillImage.sprite = fillSprite;
                fillImage.type = Image.Type.Sliced;
                fillImage.color = Color.white;
            }
            else
            {
                fillImage.color = new Color(0.85f, 0.42f, 0.16f, 1f);
                fillImage.type = Image.Type.Simple;
            }
            fillImage.raycastTarget = false;
            SetBarFill(fillImage, 0f);

            label = NewText(root, name + "Label", "", 16, Color.white, TextAnchor.MiddleCenter);
            return fillImage;
        }

        private void _labelLayout(Text label, string text, Vector2 position)
        {
            if (label == null) return;
            label.text = text;
            SetRect(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                position, new Vector2(140f, 26f));
        }

        private static string FormatMinutes(float minutes)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(minutes));
            return $"{total / 60}:{total % 60:00}";
        }

        private static string CurrentCharacterId()
        {
            var manager = GameManager.Instance;
            return manager != null && manager.State != null ? manager.State.ControlledCharacterId : null;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Text NewText(Transform parent, string name, string value, int size, Color color, TextAnchor anchor)
        {
            var rt = NewRect(name, parent);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            return text;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        private static void SetBarFill(Image fill, float value)
        {
            if (fill == null) return;
            var rt = fill.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, Mathf.Clamp01(value));
            rt.offsetMin = new Vector2(3f, 3f);
            rt.offsetMax = new Vector2(-3f, -3f);
        }

        private static void FullStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
