// =============================================================================
//  UiHoverHintView.cs —— HUD 按钮的悬停提示框（表现层，单例）
//  归属：UI（跨模块共用）。
//
//  ★ 这一版换了实现路径，原因是上一版"自建 Canvas"在实际工程里不渲染：
//      旧做法：new GameObject + Canvas(Overlay) + CanvasScaler + TMP
//      新做法：**挂到场景里已有的根 Canvas 下面**（UiRoot 那块），用 legacy Text
//              + 思源黑体（Resources 里的 .otf 直接当 Font 用）。
//    这样提示框和别的 UI 走同一条渲染路径、同一套缩放，不再有"独立画布不显示"的可能。
//
//  手感（2026-11-27 用户定）：
//    · 延迟 0.25s 才弹出；
//    · 光标右上方 +18px，贴边翻到另一侧；
//    · 中文，思源黑体；
//    · 光标被锁（第一人称）时不显示。
//
//  调试：按 F10 强制弹一个样例框（验证"能不能渲染"和"悬停逻辑"分开排查）。
// =============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class UiHoverHintView : MonoBehaviour
    {
        private const string CjkFontResource = "Fonts & Materials/SourceHanSansSC-VF SDF";
        private const float PanelWidth = 320f;
        private const float PanelHeight = 72f;
        private const int FontSize = 20;

        [Header("手感")]
        [SerializeField] private float _delay = 0.25f;
        [SerializeField] private float _offset = 18f;

        [Header("配色")]
        [SerializeField] private Color _plateColor = new Color(0.06f, 0.07f, 0.09f, 0.95f);
        [SerializeField] private Color _borderColor = new Color(0.91f, 0.85f, 0.73f, 0.45f);
        [SerializeField] private Color _titleColor = new Color(0.91f, 0.85f, 0.73f, 1f);
        [SerializeField] private Color _bodyColor = new Color(0.84f, 0.80f, 0.70f, 0.92f);

        private static UiHoverHintView _instance;

        private RectTransform _panel;
        private Image _plate;
        private TextMeshProUGUI _titleText;
        private TMP_FontAsset _font;

        private HudInteractView _target;
        private float _hoverTime;

        public static UiHoverHintView EnsureExists()
        {
            if (_instance != null) return _instance;

            var existing = FindObjectOfType<UiHoverHintView>(true);
            if (existing != null) { _instance = existing; return _instance; }

            var go = new GameObject("[UiHoverHint]");
            _instance = go.AddComponent<UiHoverHintView>();
            return _instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap() => EnsureExists();

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);

            _font = Resources.Load<TMP_FontAsset>(CjkFontResource);
            if (_font == null)
            {
                _font = TMP_Settings.defaultFontAsset;
                Debug.LogWarning($"[UI] 没找到中文字体 {CjkFontResource}，悬停提示会退回默认字体（中文会缺字）。");
            }

            BuildPanel();
        }

        // ------------------------------------------------------------------ 构建

        private void BuildPanel()
        {
            var go = new GameObject("HintPanel", typeof(RectTransform), typeof(Image), typeof(Outline));
            _panel = (RectTransform)go.transform;
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0f, 0f);
            _panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            _plate = go.GetComponent<Image>();
            _plate.color = _plateColor;
            _plate.raycastTarget = false;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = _borderColor;
            outline.effectDistance = new Vector2(1f, -1f);
            outline.useGraphicAlpha = true;

            // ★ 单栏：标题和正文合成一行（2026-11-27 用户要求）
            _titleText = NewText("Text", 12f, -10f, FontSize, _titleColor, FontStyles.Normal);
        }

        private TextMeshProUGUI NewText(string name, float x, float y, int size,
            Color color, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_panel, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(PanelWidth - 24f, 28f);
            rt.anchoredPosition = new Vector2(x, y);

            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            text.fontStyle = style;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>
        /// 把面板挂到当前场景的根 Canvas 下（UiRoot 那块）。
        /// 场景切换后原来的 Canvas 会销毁，所以每次需要显示时都检查一次。
        /// </summary>
        private bool EnsureAttached()
        {
            // 切场景会把挂在场景画布下的面板一起销毁 → 这里重建一个
            if (_panel == null) BuildPanel();

            Canvas canvas = FindRootCanvas();
            if (canvas == null) return false;

            if (_panel.parent != canvas.transform)
            {
                _panel.SetParent(canvas.transform, false);
                _panel.SetAsLastSibling();
                _panel.localScale = Vector3.one;
            }
            return true;
        }

        private static Canvas FindRootCanvas()
        {
            Canvas best = null;
            var canvases = FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                var c = canvases[i];
                if (c == null || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;

                // 优先 UiRoot 那块（其它 UI 都挂在它下面，排序和缩放都一致）
                if (c.gameObject.name == "UiRoot") return c;
                if (best == null || c.sortingOrder > best.sortingOrder) best = c;
            }
            return best;
        }

        // ------------------------------------------------------------------ 每帧

        private void Update()
        {
            HudInteractView hovered = Cursor.lockState == CursorLockMode.Locked ? null : FindHovered();

            if (hovered != _target)
            {
                _target = hovered;
                _hoverTime = 0f;
                Hide();
            }

            if (_target == null) { Hide(); return; }

            _hoverTime += Time.unscaledDeltaTime;
            if (_hoverTime < _delay) { Hide(); return; }

            if (!EnsureAttached()) return;
            SetText(_target.Title, _target.BodyText);
            PlaceAt(Input.mousePosition);
            Show();
        }

        private static HudInteractView FindHovered()
        {
            var all = HudInteractView.All;
            for (int i = 0; i < all.Count; i++)
            {
                var view = all[i];
                if (view != null && view.IsHovered) return view;
            }
            return null;
        }

        private void SetText(string title, string body)
        {
            string line = string.IsNullOrEmpty(body) ? (title ?? string.Empty)
                       : string.IsNullOrEmpty(title) ? body
                       : title + " · " + body;

            if (_titleText != null) _titleText.text = line;
            if (_titleText != null) _titleText.ForceMeshUpdate();
            FitPanel();
        }

        /// <summary>
        /// 面板尺寸跟着文字走：不再固定 320×72（那样字会显得很小）。
        /// legacy Text 的 preferredWidth 直接给宽度，取标题/正文里更宽的那个。
        /// </summary>
        private void FitPanel()
        {
            if (_panel == null || _titleText == null) return;

            float textW = _titleText.preferredWidth;
            float width = Mathf.Clamp(textW + 26f, 100f, 460f);
            const float height = 44f;

            _panel.sizeDelta = new Vector2(width, height);

            _titleText.rectTransform.sizeDelta = new Vector2(width - 24f, 28f);
            _titleText.rectTransform.anchoredPosition = new Vector2(12f, -9f);
        }

        private void PlaceAt(Vector2 screenPoint)
        {
            var canvasRect = _panel != null ? _panel.parent as RectTransform : null;
            if (canvasRect == null) return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect, screenPoint, null, out Vector2 local))
                return;

            Vector2 size = _panel.sizeDelta;
            float x = local.x + _offset;
            float y = local.y + _offset;

            Rect rect = canvasRect.rect;
            if (x + size.x > rect.xMax - 8f) x = local.x - _offset - size.x;
            if (y + size.y > rect.yMax - 8f) y = local.y - _offset - size.y;

            x = Mathf.Clamp(x, rect.xMin + 8f, rect.xMax - size.x - 8f);
            y = Mathf.Clamp(y, rect.yMin + 8f, rect.yMax - size.y - 8f);

            _panel.anchoredPosition = new Vector2(x, y);
        }

        private void Show()
        {
            if (_panel == null) return;
            if (!_panel.gameObject.activeSelf) _panel.gameObject.SetActive(true);
            _panel.SetAsLastSibling();
        }

        private void Hide()
        {
            if (_panel != null && _panel.gameObject.activeSelf) _panel.gameObject.SetActive(false);
        }
    }
}
