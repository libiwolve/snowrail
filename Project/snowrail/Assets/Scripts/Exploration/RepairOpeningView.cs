using Snowrail.Core;
using Snowrail.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Exploration
{
    // Presentation belongs to the prologue; the shared table remains the gameplay owner.
    public sealed class RepairOpeningView : MonoBehaviour
    {
        GameObject room, captions;
        Text caption;
        RawImage background;
        Image backdrop;
        Color oldColor;
        Sprite oldSprite;
        RectTransform windowRect;
        Vector2 oldPosition, oldSize;
        RectTransform content;
        Vector2 oldContentPosition;
        Vector3 oldContentScale;
        Text title;
        string oldTitle;
        AudioSource voice;
        GameObject wood;
        RepairOpeningSettings settings;
        float visibleSeconds, requiredSeconds;
        double lastReadingTime;
        bool voicePaused;
        public bool ReadyToContinue => visibleSeconds >= requiredSeconds && !voice.isPlaying && !voicePaused;
        public bool VoicePlaying => voice && voice.isPlaying;

        public void Build(RepairOpeningSettings config, EventTableWindowView window)
        {
            settings = config;
            windowRect = (RectTransform)window.transform;
            oldPosition = windowRect.anchoredPosition; oldSize = windowRect.sizeDelta;
            content = window.Table; oldContentPosition = content.anchoredPosition; oldContentScale = content.localScale;
            windowRect.anchoredPosition += new Vector2(100, 0);
            windowRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1420);
            title = window.transform.Find("Panel/TitleBar/Title")?.GetComponent<Text>();
            if (title) { oldTitle = title.text; title.text = "最后一个夜班"; }
            room = Canvas("修理室 · 黎明", UISortingOrder.UILayer - 1);
            var image = new GameObject("室内背景", typeof(RectTransform), typeof(RawImage));
            image.transform.SetParent(room.transform, false);
            Stretch((RectTransform)image.transform);
            background = image.GetComponent<RawImage>(); background.texture = config.roomBackground;
            image.GetComponent<RawImage>().raycastTarget = false;
            captions = Canvas("修理室 · 剧情字幕", UISortingOrder.DragLayer + 1);
            captions.AddComponent<GraphicRaycaster>();
            var panel = new GameObject("字幕", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(captions.transform, false);
            var r = (RectTransform)panel.transform;
            r.anchorMin = r.anchorMax = new Vector2(.5f, 0);
            r.anchoredPosition = new Vector2(0, 388); r.sizeDelta = new Vector2(1000, 105);
            panel.GetComponent<Image>().color = new Color(.06f, .08f, .09f, .92f);
            panel.GetComponent<Image>().raycastTarget = false;
            var text = new GameObject("正文", typeof(RectTransform), typeof(Text));
            text.transform.SetParent(r, false); Stretch((RectTransform)text.transform);
            ((RectTransform)text.transform).offsetMin = new Vector2(20, 8);
            ((RectTransform)text.transform).offsetMax = new Vector2(-20, -8);
            caption = text.GetComponent<Text>(); caption.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            caption.fontSize = 23; caption.alignment = TextAnchor.MiddleCenter;
            caption.color = new Color(.93f, .91f, .85f); caption.raycastTarget = false;
            voice = gameObject.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.spatialBlend = 0;
            voice.volume = config.voiceVolume;
            backdrop = window.transform.Find("Panel/Viewport/TableBackdrop")?.GetComponent<Image>();
            if (backdrop) { oldColor = backdrop.color; oldSprite = backdrop.sprite; backdrop.sprite = null; backdrop.color = config.tabletop; }
            if(backdrop && config.tabletopTexture)
            {
                wood=new GameObject("木质桌面",typeof(RectTransform),typeof(RawImage));
                wood.transform.SetParent(backdrop.transform,false);Stretch((RectTransform)wood.transform);
                var grain=wood.GetComponent<RawImage>();grain.texture=config.tabletopTexture;grain.raycastTarget=false;
                grain.color=Color.white;grain.uvRect=new Rect(0,0,2,1);
            }
        }

        public void Show(RepairOpeningSettings.Beat beat)
        {
            caption.text = beat?.caption ?? "";
            visibleSeconds = 0;
            lastReadingTime = Time.realtimeSinceStartupAsDouble;
            int characters = 0;
            foreach (char c in caption.text) if (!char.IsWhiteSpace(c)) characters++;
            requiredSeconds = Mathf.Max(settings.minimumCaptionSeconds,
                characters / Mathf.Max(1, settings.captionCharactersPerSecond));
            if(beat==null || !beat.voice)requiredSeconds=Mathf.Min(requiredSeconds,settings.maximumSilentCaptionSeconds);
            requiredSeconds = Mathf.Max(requiredSeconds, beat?.minimumVisibleSeconds ?? 0);
            if(!string.IsNullOrWhiteSpace(beat?.continueHint))caption.text+="\n"+beat.continueHint;
            voicePaused = false;
            voice.Stop();
            voice.clip=beat?.voice;
            if (voice.clip) voice.Play();
            if (beat != null && beat.platform && settings.platformBackground)
                background.texture = settings.platformBackground;
        }

        public void TickReading(bool visible)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            float elapsed = (float)System.Math.Max(0, now - lastReadingTime);
            lastReadingTime = now;
            captions.SetActive(visible && !string.IsNullOrWhiteSpace(caption.text));
            if (!visible)
            {
                if (voice.isPlaying) { voice.Pause(); voicePaused = true; }
                return;
            }
            if (voicePaused) { voice.UnPause(); voicePaused = false; }
            // A newly shown caption must not inherit the long frame spent loading its scene.
            visibleSeconds += elapsed;
        }

        GameObject Canvas(string title, int order)
        {
            var go = new GameObject(title, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = .5f;
            return go;
        }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        public void Release()
        {
            if(wood){Destroy(wood);wood=null;}
            if (backdrop) { backdrop.sprite = oldSprite; backdrop.color = oldColor; backdrop = null; }
            if (windowRect) { windowRect.anchoredPosition = oldPosition; windowRect.sizeDelta = oldSize; windowRect = null; }
            if (content) { if (content.parent.GetComponent<TablePanZoom>()?.HasUserView != true) { content.anchoredPosition = oldContentPosition; content.localScale = oldContentScale; } content = null; }
            if (title) { title.text = oldTitle; title = null; }
            if (room) { Destroy(room); room = null; }
            if (captions) { Destroy(captions); captions = null; }
            if (voice) { voice.Stop(); Destroy(voice); voice = null; }
        }
        void OnDestroy() => Release();
    }
}
