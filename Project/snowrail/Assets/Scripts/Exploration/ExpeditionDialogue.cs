using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Snowrail.UI;
using Snowrail.Core;

namespace Snowrail.Exploration
{
    // Scene-owned speech: walking and table state never gate it. New dialogue replaces old speech.
    public sealed class ExpeditionDialogue : MonoBehaviour
    {
        public static ExpeditionDialogue Current { get; private set; }
        struct Line { public string text; public AudioClip clip; public float seconds, volume; }
        readonly Queue<Line> pending = new Queue<Line>();
        GameObject overlay;
        RectTransform panel;
        Text caption;
        AudioSource voice;
        EventTableWindowView table;
        float remaining;
        bool paused;
        Transform voiceOrigin, voiceListener;
        float baseVolume, nearDistance, farDistance;
        public bool IsSpeaking => remaining > 0 || (voice && voice.isPlaying);
        public bool VoicePlaying => voice && voice.isPlaying;
        public string CurrentText => caption ? caption.text : "";

        void Awake()
        {
            Current = this;
            Snowrail.Dialogue.DialogueUI.Shown += Interrupt;
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.spatialBlend = 0;
            overlay = new GameObject("探险 · 连续独白", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            overlay.transform.SetParent(transform, false);
            var canvas = overlay.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = UISortingOrder.DragLayer + 1;
            var scaler = overlay.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080); scaler.matchWidthOrHeight = .5f;
            var box = new GameObject("字幕", typeof(RectTransform), typeof(Image)); box.transform.SetParent(overlay.transform,false);
            panel = (RectTransform)box.transform; panel.anchorMin = panel.anchorMax = new Vector2(.5f,0);
            panel.sizeDelta = new Vector2(1000,105);
            var bg = box.GetComponent<Image>(); bg.color = new Color(.06f,.08f,.09f,.92f); bg.raycastTarget = false;
            var text = new GameObject("正文", typeof(RectTransform), typeof(Text)); text.transform.SetParent(panel,false);
            var rt = (RectTransform)text.transform; rt.anchorMin=Vector2.zero; rt.anchorMax=Vector2.one;
            rt.offsetMin=new Vector2(20,8); rt.offsetMax=new Vector2(-20,-8);
            caption=text.GetComponent<Text>(); caption.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            caption.fontSize=23; caption.alignment=TextAnchor.MiddleCenter; caption.color=new Color(.93f,.91f,.85f);
            caption.raycastTarget=false; overlay.SetActive(false);
        }

        public void Replace(string text, AudioClip clip, float seconds = 0, float volume = .85f)
        {
            Interrupt();
            Enqueue(text,clip,seconds,volume);
        }
        // A fixed world source heard from the walking pawn, independent of camera zoom.
        // Only this line is positional; subsequent inner monologue keeps its own volume.
        public void ReplaceFrom(string text, AudioClip clip, Transform origin, Transform listener,
            float near, float far, float seconds = 0, float volume = .85f)
        {
            Replace(text,clip,seconds,volume);
            voiceOrigin=origin; voiceListener=listener;
            nearDistance=Mathf.Max(0,near); farDistance=Mathf.Max(nearDistance+.01f,far);
            UpdateVolume();
        }
        void UpdateVolume()
        {
            float gain=1;
            if(voiceOrigin && voiceListener)
            {
                var offset=voiceListener.position-voiceOrigin.position;
                offset.y=0;
                gain=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(nearDistance,farDistance,offset.magnitude));
            }
            voice.volume=baseVolume*gain;
        }
        void Interrupt()
        {
            pending.Clear(); voice.Stop(); paused=false; remaining=0;
            voiceOrigin=voiceListener=null;
            caption.text=""; overlay.SetActive(false);
        }
        public void Enqueue(string text, AudioClip clip, float seconds = 0, float volume = .85f)
        {
            if(string.IsNullOrWhiteSpace(text) && !clip)return;
            pending.Enqueue(new Line { text=text,clip=clip,seconds=Mathf.Max(seconds,Mathf.Max(4,(text?.Length??0)/5f)),volume=volume });
            if(!IsSpeaking) Next();
        }
        void Next()
        {
            voice.Stop();
            voiceOrigin=voiceListener=null;
            if(pending.Count==0){remaining=0;caption.text="";overlay.SetActive(false);return;}
            Snowrail.Dialogue.DialogueUI.HideAll();
            var line=pending.Dequeue(); caption.text=line.text??"";
            remaining=Mathf.Max(line.seconds,line.clip?line.clip.length:0);
            baseVolume=line.volume;
            voice.clip=line.clip;voice.volume=baseVolume;if(line.clip)voice.Play();
            overlay.SetActive(!string.IsNullOrWhiteSpace(caption.text));
        }
        void Update()
        {
            bool hold=Time.timeScale<=0 || AudioListener.pause;
            if(hold){if(!paused){voice.Pause();paused=true;}return;}
            if(paused){voice.UnPause();paused=false;}
            UpdateVolume();
            if(!table)table=FindObjectOfType<EventTableWindowView>(true);
            panel.anchoredPosition=new Vector2(0,table&&table.isActiveAndEnabled?390:270);
            remaining-=Time.unscaledDeltaTime;
            if(remaining<=0&&!voice.isPlaying)Next();
        }
        void OnDestroy(){Snowrail.Dialogue.DialogueUI.Shown-=Interrupt;if(Current==this)Current=null;if(overlay)Destroy(overlay);if(voice)Destroy(voice);}
    }
}
