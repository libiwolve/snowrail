using Snowrail.Core;
using Snowrail.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>受控角色死亡时淡入黑幕和 "you died"，随后返回 intro-cabin。</summary>
    public sealed class CharacterDeathOverlay : MonoBehaviour
    {
        private const float FadeInSeconds = 1.2f;
        private const float HoldSeconds = 2.5f;
        private const float RetrySeconds = .5f;

        private GameObject overlay;
        private CanvasGroup group;
        private bool shown;
        private float elapsed;
        private float nextTry;

        private void Awake()
        {
            GameEvents.CharacterDied += OnCharacterDied;
            GameEvents.SceneChanged += OnSceneChanged;
            BuildUI();
        }

        private void OnDestroy()
        {
            GameEvents.CharacterDied -= OnCharacterDied;
            GameEvents.SceneChanged -= OnSceneChanged;
        }

        private void OnCharacterDied(CharacterState character)
        {
            if (shown || character == null) return;
            var manager = GameManager.Instance;
            if (manager == null || manager.State.ControlledCharacter != character) return;

            shown = true;
            elapsed = 0f;
            nextTry = 0f;
            group.alpha = 0f;
            overlay.SetActive(true);

            manager.SetTimePause(true, "death");
            CursorController.RequestFree(this);
            var player = FindObjectOfType<PlayerFirstPerson>(true);
            if (player != null) player.SetInputEnabled(false);
        }

        private void Update()
        {
            if (!shown) return;

            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(elapsed / FadeInSeconds);

            if (elapsed < FadeInSeconds + HoldSeconds) return;
            if (Services.Director == null || Services.Director.IsTransitioning) return;
            if (Time.unscaledTime < nextTry) return;

            nextTry = Time.unscaledTime + RetrySeconds;
            Snowrail.Intro.IntroCabinSceneView.ResetIntroMove();
            Services.Director.RequestSwitch(GameSceneId.IntroCabin, Color.black);
        }

        private void OnSceneChanged(GameSceneId from, GameSceneId to)
        {
            if (to != GameSceneId.IntroCabin || !shown) return;
            shown = false;
            elapsed = 0f;
            group.alpha = 0f;
            overlay.SetActive(false);
            var manager = GameManager.Instance;
            if (manager != null)
            {
                manager.SetTimePause(false, "death");
                manager.ResetRun();
            }
            CursorController.ReleaseFree(this);
        }

        private void BuildUI()
        {
            overlay = new GameObject("DeathOverlay",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(CanvasGroup));
            overlay.transform.SetParent(transform, false);

            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = UISortingOrder.FadeOverlay - 1;

            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            group = overlay.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = true;

            var maskGo = new GameObject("BlackMask", typeof(RectTransform), typeof(Image));
            maskGo.transform.SetParent(overlay.transform, false);
            var maskRect = (RectTransform)maskGo.transform;
            maskRect.anchorMin = Vector2.zero;
            maskRect.anchorMax = Vector2.one;
            maskRect.offsetMin = maskRect.offsetMax = Vector2.zero;
            var mask = maskGo.GetComponent<Image>();
            mask.color = Color.black;
            mask.raycastTarget = true;

            var textGo = new GameObject("DeathText", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(overlay.transform, false);
            var textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            var text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 110;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = "you died";
            text.raycastTarget = false;
            var outline = textGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, .65f);
            outline.effectDistance = new Vector2(3f, -3f);

            overlay.SetActive(false);
        }
    }
}
