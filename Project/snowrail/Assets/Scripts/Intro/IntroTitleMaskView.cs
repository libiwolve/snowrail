using System.Collections;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Intro
{
    /// <summary>
    /// 开场点击前的全屏标题蒙版。
    /// 默认就是一张尺寸刚好等于屏幕的图片；图片未到位时显示半透明占位底。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/标题蒙版 (IntroTitleMaskView)")]
    public sealed class IntroTitleMaskView : MonoBehaviour
    {
        [Header("标题图")]
        [Tooltip("一张刚好铺满屏幕的标题/Logo 图。留空 = 显示半透明占位底。")]
        [SerializeField] private Sprite _titleSprite;

        [Tooltip("没有标题图时的占位颜色。")]
        [SerializeField] private Color _placeholderColor = new Color(0f, 0f, 0f, 0.45f);

        [Header("淡出")]
        [Tooltip("点击开始后淡出时间（秒）。")]
        [SerializeField] private float _fadeSeconds = 0.35f;

        private Canvas _canvas;
        private CanvasGroup _group;
        private CameraMoveTrigger _trigger;
        private bool _fading;

        private void Awake()
        {
            Build();
        }

        private void Start()
        {
            if (IntroCabinSceneView.HasPlayedIntroMove)
            {
                if (_canvas != null) _canvas.gameObject.SetActive(false);
                return;
            }

            _trigger = FindObjectOfType<CameraMoveTrigger>();
            if (_trigger == null)
                Debug.LogWarning("[开场标题] 场景里没有 CameraMoveTrigger，点击后标题不会淡出。", this);
        }

        private void Update()
        {
            if (_fading || _canvas == null || _trigger == null) return;
            if (_trigger.HasFired) StartCoroutine(FadeOut());
        }

        private void Build()
        {
            var canvasGo = new GameObject("[IntroTitleMask]",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = UISortingOrder.IntroOverlay;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _group = canvasGo.GetComponent<CanvasGroup>();
            _group.alpha = 1f;

            var imageGo = new GameObject("TitleMask", typeof(RectTransform), typeof(Image));
            imageGo.transform.SetParent(canvasGo.transform, false);

            var rect = (RectTransform)imageGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = imageGo.GetComponent<Image>();
            image.sprite = _titleSprite;
            image.color = _titleSprite != null ? Color.white : _placeholderColor;
            image.preserveAspect = false;
            image.raycastTarget = false;
        }

        private IEnumerator FadeOut()
        {
            _fading = true;
            float duration = Mathf.Max(0.01f, _fadeSeconds);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (_group != null)
                    _group.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            if (_group != null) _group.alpha = 0f;
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }
    }
}
