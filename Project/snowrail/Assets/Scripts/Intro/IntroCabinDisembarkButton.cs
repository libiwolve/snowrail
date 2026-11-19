// =============================================================================
//  IntroCabinDisembarkButton.cs —— ★【下车探险·按钮】开场运镜演完 → 点一下 → 演下车转场 → 切外出探险
//  归属：Scripts/Intro/
//
//  挂在哪：intro-cabin 的「[intro]」空物体上（`Tools/Snowrail/给 intro-cabin 加「下车探险」按钮` 会自动挂）。
//
//  ★ 它只做两件事，别的都不管：
//      ① 什么时候把按钮放出来 —— 开场运镜**飞到终点之后**（订阅 `CameraMoveDriver.Finished`）。
//         本局已经演过开场（`IntroCabinSceneView.HasPlayedIntroMove`，比如从剖面切回来）则直接就绪。
//      ② 点了以后干什么 —— 调 `IntroOutroDirector.Play()`。
//         之后的一切（关运镜、Timeline、白闪、切场景）全在 `IntroOutroDirector` 里，
//         本组件**不碰**相机/遮罩/切场景，避免出现第二个写者。
//
//  ★ 为什么 UI 是运行时现造的：
//      intro-cabin 场景里**没有 Canvas**（只有一个 EventSystem），而场景文件有 6 万多行，
//      手写 Canvas/Button 的 YAML 既易错又难维护。这里照 `IntroOutroDirector` 现造粒子/白闪
//      的同样思路，运行时建一个最小的 Canvas + Button，用完即弃。
//
//  ★ 切到哪个场景不在这里配：那是 `IntroOutroDirector` 的 `_nextSceneId`
//     （编辑器菜单会把它设成 `GameSceneId.Exploration`，对应 GameSceneCatalog → ExpeditionDiorama）。
// =============================================================================
using Snowrail.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/下车探险按钮 (IntroCabinDisembarkButton)")]
    public sealed class IntroCabinDisembarkButton : MonoBehaviour
    {
        [Header("接线（留空 = 场景里自动找）")]
        [Tooltip("下车转场的导演。点按钮 = 调它的 Play()。")]
        [SerializeField] private IntroOutroDirector _director;

        [Tooltip("开场运镜驱动。订阅它的 Finished，飞完了才把按钮放出来。")]
        [SerializeField] private CameraMoveDriver _move;

        [Header("按钮外观")]
        [SerializeField] private string _label = "Stop";
        [SerializeField] private Vector2 _size = new Vector2(300f, 92f);
        [Tooltip("距屏幕**右上角**的边距（像素，按 1920×1080 参考分辨率）。")]
        [SerializeField] private Vector2 _margin = new Vector2(56f, 56f);
        [SerializeField] private Color _background = new Color(0.86f, 0.88f, 0.93f, 0.96f);
        [SerializeField] private Color _textColor = new Color(0.12f, 0.11f, 0.10f, 1f);

        [Header("调试")]
        [Tooltip("勾上 = 不等运镜，一进 Play 就能看到按钮（调试用）。")]
        [SerializeField] private bool _showWithoutMove;
        [SerializeField] private bool _log = true;

        private GameObject _root;
        private bool _clicked;

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            Resolve();
            if (_move != null) _move.Finished += OnMoveFinished;
        }

        private void OnDisable()
        {
            if (_move != null) _move.Finished -= OnMoveFinished;
        }

        private void Start()
        {
            Resolve();

            if (_move == null && !_showWithoutMove)
            {
                Debug.LogWarning("[下车按钮] 场景里没找到 CameraMoveDriver ⇒ 没法判断开场运镜演完没有。" +
                                 "勾上 `_showWithoutMove` 可以强制显示。", this);
            }

            // 本局已经演过开场（从别的场景切回来），或者调试强制显示 ⇒ 立刻放出来。
            if (_showWithoutMove || IntroCabinSceneView.HasPlayedIntroMove) Reveal();

            // Map's Disembark button sent us here: play the door sequence once the arrival fade is done.
            if (PlayOnArrival) StartCoroutine(PlayWhenArrived());
        }

        /// <summary>Set before switching to intro-cabin (e.g. SandboxMap's Disembark button) to play the door sequence on arrival.</summary>
        public static bool PlayOnArrival;

        private System.Collections.IEnumerator PlayWhenArrived()
        {
            PlayOnArrival = false;
            while (Services.Director != null && Services.Director.IsTransitioning) yield return null;
            OnClick();
        }

        private void OnMoveFinished()
        {
            if (_log) Debug.Log("[下车按钮] 开场运镜飞到终点 ⇒ 放出「下车探险」按钮。", this);
            Reveal();
        }

        // ---------------------------------------------------------------------
        //  显示 / 点击
        // ---------------------------------------------------------------------

        private void Reveal()
        {
            if (_clicked) return;
            EnsureUi();
            if (_root != null && !_root.activeSelf) _root.SetActive(true);
        }

        private void OnClick()
        {
            if (_clicked) return;

            if (_director == null)
            {
                Debug.LogError("[下车按钮] 没有 IntroOutroDirector ⇒ 点了不会演转场。", this);
                return;
            }

            _clicked = true;
            if (_root != null) _root.SetActive(false);   // 演出一开始就把按钮藏掉

            if (_log)
            {
                Debug.Log("[下车按钮] 点了「下车探险」⇒ 交给 IntroOutroDirector.Play()。" +
                          "转场演完会切到它 `_nextSceneId` 指定的场景。", this);
            }

            _director.Play();
        }

        // ---------------------------------------------------------------------
        //  运行时建 UI
        // ---------------------------------------------------------------------

        private void EnsureUi()
        {
            if (_root != null) return;

            EnsureEventSystem();

            _root = new GameObject("[下车探险按钮]",
                                   typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _root.transform.SetParent(transform, false);

            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // 低于转场黑幕（UISortingOrder.FadeOverlay），高于普通 HUD。
            canvas.sortingOrder = UISortingOrder.IntroOverlay;

            var scaler = _root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var buttonGo = new GameObject("Btn_Disembark",
                                          typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(_root.transform, false);

            var rt = (RectTransform)buttonGo.transform;
            // 锚在右上角：anchor 与 pivot 都取 (1,1)，于是 anchoredPosition 是"距右上角往内缩多少"。
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-_margin.x, -_margin.y);
            rt.sizeDelta = _size;

            var image = buttonGo.GetComponent<Image>();
            image.color = _background;
            image.raycastTarget = true;

            var button = buttonGo.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(OnClick);   // 代码挂监听，不用在 Inspector 里拖 UnityEvent

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(buttonGo.transform, false);

            var labelRt = (RectTransform)labelGo.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;

            var label = labelGo.GetComponent<TextMeshProUGUI>();
            label.text = _label;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 34f;
            label.color = _textColor;
            label.raycastTarget = false;

            _root.SetActive(false);
        }

        /// <summary>uGUI 的按钮要有 EventSystem 才点得动；场景里没有就补一个。</summary>
        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            if (FindObjectOfType<EventSystem>() != null) return;

            var go = new GameObject("[EventSystem]", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(go);
            Debug.LogWarning("[下车按钮] 场景里没有 EventSystem，已自动补一个。", go);
        }

        private void Resolve()
        {
            if (_director == null) _director = FindObjectOfType<IntroOutroDirector>();
            if (_move == null) _move = FindObjectOfType<CameraMoveDriver>();
        }
    }
}
