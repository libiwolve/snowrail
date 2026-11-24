using System.Collections;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Intro
{
    /// <summary>
    /// 开场「left click to start」提示：屏幕右下角，缓慢淡入淡出循环；
    /// 玩家任意位置左键（= <see cref="CameraMoveTrigger.HasFired"/>）后淡出并让位给正常流程。
    /// <para>自建 Screen Space Overlay 画布，排序比标题蒙版高 1，所以显示在蒙版之上；不拦截点击。</para>
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/点击提示 (IntroClickHintView)")]
    public sealed class IntroClickHintView : MonoBehaviour
    {
        [Header("贴图")]
        [Tooltip("右下角的提示条（宽高比按贴图自动算）。留空 = 显示纯色占位块。")]
        [SerializeField] private Sprite _sprite;

        [Header("布局（UI 单位，1920×1080 参考）")]
        [Tooltip("显示高度；宽度按贴图长宽比自动算（这张图 34.7:1，78 高 → 约 2710 宽，两侧横线会伸出屏幕外）。")]
        [SerializeField] private float _height = 78f;
        [Tooltip("距屏幕下方的距离；X 一般保持 0 = 水平居中。")]
        [SerializeField] private Vector2 _margin = new Vector2(0f, 32f);

        [Header("呼吸")]
        [Tooltip("一次完整淡入淡出的时长（秒）。")]
        [SerializeField] private float _cycleSeconds = 2.6f;
        [Tooltip("最暗时的不透明度（0 = 完全消失）。")]
        [Range(0f, 1f)]
        [SerializeField] private float _minAlpha = 0f;
        [Tooltip("最亮时的不透明度。")]
        [Range(0f, 1f)]
        [SerializeField] private float _maxAlpha = 0.5f;

        [Header("水平蒙版")]
        [Tooltip("中心 alpha=1，向两侧按 sin 衰减，到**屏幕端点**降为 0。这个值是断点相对屏幕端点的内缩量：0=正好在端点淡完，>0 提前，<0 延后。断点算出来 ≤0 时整条不可见。")]
        [SerializeField] private float _breakpointInset = 0f;

        [Header("淡出")]
        [SerializeField] private float _fadeOutSeconds = 0.35f;

        private Canvas _canvas;
        private CanvasGroup _group;
        private Image _image;
        private CameraMoveTrigger _trigger;
        private bool _leaving;

        private void Awake()
        {
            Build();
        }

        private void Start()
        {
            if (IntroCabinSceneView.HasPlayedIntroMove)
            {
                HideImmediate();
                return;
            }

            _trigger = FindObjectOfType<CameraMoveTrigger>();
            if (_trigger == null)
                Debug.LogWarning("[开场提示] 场景里没有 CameraMoveTrigger，点击后提示不会淡出。", this);
        }

        private void Update()
        {
            if (_group == null || _leaving) return;

            // 呼吸：sin 曲线在 minAlpha..maxAlpha 之间来回
            if (_cycleSeconds > 0.01f)
            {
                float phase = Mathf.Repeat(Time.unscaledTime / _cycleSeconds, 1f);
                float wave = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);
                _group.alpha = Mathf.Lerp(_minAlpha, _maxAlpha, wave);
            }

            if (_trigger != null && _trigger.HasFired) StartCoroutine(Leave());
        }

        private void Build()
        {
            var canvasGo = new GameObject("[IntroClickHint]",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = UISortingOrder.IntroOverlay + 1;   // 压在标题蒙版之上

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _group = canvasGo.GetComponent<CanvasGroup>();
            _group.alpha = _minAlpha;
            _group.blocksRaycasts = false;      // 不拦点击，玩家点哪都算
            _group.interactable = false;

            var imageGo = new GameObject("Hint", typeof(RectTransform), typeof(Image));
            imageGo.transform.SetParent(canvasGo.transform, false);

            var rect = (RectTransform)imageGo.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);   // 底部居中
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = _margin;

            // 以高度为准算宽度：换更长的横线图时文字大小不变，只是往两侧延伸
            float width = _height;
            if (_sprite != null && _sprite.rect.height > 0.01f)
                width = _height * (_sprite.rect.width / _sprite.rect.height);
            rect.sizeDelta = new Vector2(width, _height);

            _image = imageGo.GetComponent<Image>();
            _image.sprite = _sprite;
            _image.color = _sprite != null ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            _image.preserveAspect = true;
            _image.raycastTarget = false;

            // 水平 alpha 蒙版：屏幕中心 1，到屏幕端点降为 0（断点可内缩/延后）
            var fade = imageGo.AddComponent<HorizontalAlphaFade>();
            fade.breakpointInset = _breakpointInset;
        }

        private IEnumerator Leave()
        {
            _leaving = true;
            float duration = Mathf.Max(0.01f, _fadeOutSeconds);
            float from = _group.alpha;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                _group.alpha = Mathf.Lerp(from, 0f, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            HideImmediate();
        }

        private void HideImmediate()
        {
            if (_group != null) _group.alpha = 0f;
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }
    }
}
