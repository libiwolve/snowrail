using System.Collections.Generic;
using System.Globalization;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>Read-only status cards beside the character HUD; gameplay remains in SurvivalSystem.</summary>
    public sealed class CharacterStatusCards : HudWidgetBase
    {
        public CharacterStatusProfile settings;
        sealed class Entry { public CharacterStatusDefinition definition; public RectTransform root; public Text count; public bool active; }
        readonly List<Entry> entries = new List<Entry>();
        RectTransform row;
        Text details, notice;
        string selected;
        CharacterState shownCharacter;
        bool initialized;
        float noticeUntil;
        public int VisibleCount { get; private set; }

        void OnEnable() { GameEvents.CardsChanged += CardsChanged; }
        void OnDisable() { GameEvents.CardsChanged -= CardsChanged; selected = null; if (details) details.transform.parent.gameObject.SetActive(false); initialized = false; }
        void CardsChanged(CardZone zone) => Refresh(GetComponentInParent<InteriorHud>()?.BoundCharacter ?? Character);
        void Update() { if (notice && notice.transform.parent.gameObject.activeSelf && Time.unscaledTime > noticeUntil) notice.transform.parent.gameObject.SetActive(false); }

        protected override void OnRefresh(CharacterState character)
        {
            if (!settings) { Debug.LogError("人物状态小牌缺少配置。", this); enabled = false; return; }
            Build();
            bool same = initialized && ReferenceEquals(character, shownCharacter);
            shownCharacter = character;
            var rules = Resources.Load<SurvivalProfile>(SurvivalProfile.ResourcePath);
            int index = 0;
            var changes = new List<string>();
            foreach (var entry in entries)
            {
                var modifier = rules && rules.consumptionEnabled ? entry.definition.ActiveModifier(character) : null;
                bool active = modifier != null;
                if (same && active != entry.active) changes.Add(entry.definition.title + (active ? " · 获得" : " · 结束"));
                entry.active = active; entry.root.gameObject.SetActive(active);
                if (!active) { if (selected == entry.definition.id) selected = null; continue; }
                entry.root.anchoredPosition = new Vector2(index++ * (settings.cardSize.x + settings.gap), 0);
                entry.count.text = modifier.remainingActions > 0 ? "剩余 " + modifier.remainingActions + " 次行动" : "随身携带中";
            }
            VisibleCount = index;
            if (same && changes.Count > 0)
            {
                notice.text = string.Join("   ", changes); notice.transform.parent.gameObject.SetActive(true); noticeUntil = Time.unscaledTime + 3;
            }
            initialized = character != null;
            RefreshDetails();
        }
        void RefreshDetails()
        {
            var definition = settings.Find(selected);
            var modifier = definition?.ActiveModifier(shownCharacter);
            details.transform.parent.gameObject.SetActive(modifier != null);
            if (modifier == null) return;
            var effects = new List<string>();
            void Add(string label, float value)
            { if (Mathf.Abs(value) > .0001f) effects.Add(label + (value < 0 ? "减少 " : "增加 ") + (Mathf.Abs(value)*100).ToString("0.#",CultureInfo.InvariantCulture) + "%"); }
            Add("饱食消耗", modifier.satietyPercent); Add("水分消耗", modifier.hydrationPercent); Add("体温流失", modifier.coolingPercent);
            details.text = definition.title + "\n" + definition.description + "\n" + string.Join(" · ", effects) +
                (modifier.remainingActions > 0 ? "\n剩余 " + modifier.remainingActions + " 次耗时行动" : "\n放进仓库或不再携带后结束");
            ((RectTransform)details.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, details.preferredHeight + 18);
        }
        public void ToggleDetails(string id) { selected = selected == id ? null : id; RefreshDetails(); }
        void Build()
        {
            if (row) return;
            row = Rect("人物状态小牌", transform, settings.offset, new Vector2(420,settings.cardSize.y));
            foreach (var definition in settings.statuses)
            {
                if (definition == null || string.IsNullOrEmpty(definition.sourceId)) continue;
                var rect = Rect(definition.title, row, Vector2.zero, settings.cardSize);
                rect.gameObject.AddComponent<Image>().color = new Color(.80f,.75f,.61f,.98f);
                var button = rect.gameObject.AddComponent<Button>(); button.onClick.AddListener(()=>ToggleDetails(definition.id));
                var art = Rect("人物动作",rect,new Vector2(5,-5),new Vector2(settings.cardSize.x-10,settings.cardSize.x-10)).gameObject.AddComponent<RawImage>();
                art.texture = definition.illustration; art.raycastTarget = false;
                var title = Label("状态",rect,new Vector2(2,-settings.cardSize.x+3),new Vector2(settings.cardSize.x-4,26),22);title.text=definition.title;
                var count = Label("持续",rect,new Vector2(2,-settings.cardSize.x-23),new Vector2(settings.cardSize.x-4,23),16);
                entries.Add(new Entry{definition=definition,root=rect,count=count});
            }
            notice = Label("状态变化",row,new Vector2(0,-settings.cardSize.y-7),new Vector2(400,30),18);
            notice.color = new Color(.98f,.91f,.69f); Background(notice); notice.transform.parent.gameObject.SetActive(false);
            details = Label("状态说明",row,new Vector2(0,-settings.cardSize.y-43),new Vector2(420,150),20);
            details.alignment=TextAnchor.UpperLeft;details.color=new Color(.95f,.92f,.82f);Background(details);
            details.transform.parent.gameObject.AddComponent<Button>().onClick.AddListener(()=>{selected=null;RefreshDetails();});details.transform.parent.gameObject.SetActive(false);
        }
        static void Background(Text text)
        {
            var rect=text.rectTransform;
            var panel=Rect(text.name+"底色",rect.parent,rect.anchoredPosition,rect.sizeDelta);
            panel.gameObject.AddComponent<Image>().color=new Color(.10f,.14f,.14f,.96f);
            panel.GetComponent<Image>().raycastTarget=text.name=="状态说明";
            rect.SetParent(panel,false);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=new Vector2(8,5);rect.offsetMax=new Vector2(-8,-5);
        }
        static RectTransform Rect(string name,Transform parent,Vector2 pos,Vector2 size)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=pos;rect.sizeDelta=size;return rect;
        }
        static Text Label(string name,Transform parent,Vector2 pos,Vector2 size,int fontSize)
        {
            var label=Rect(name,parent,pos,size).gameObject.AddComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize=fontSize;label.color=new Color(.16f,.20f,.17f);label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;return label;
        }
    }
}
