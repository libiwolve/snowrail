using System.Collections;
using System.Linq;
using Snowrail.Core;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    // Non-blocking A3 broadcast: a timed world event, independent of drinking or the table.
    public sealed class ExpeditionShedOpening : MonoBehaviour
    {
        public const string Started = "act1.shed.drink-intro";
        public const string Radio = "act1.shed.radio-played";
        const string Completed = "act1.shed.intro-complete";
        RepairOpeningSettings settings;
        ExplorationSystem exploration;
        ExpeditionDialogue dialogue;
        GameGuideDirector guideDirector;
        bool prompted, radioStarted;
        float radioDelayRemaining;
        float drinkGuideAt;
        bool drinkScheduled, drinkTriggered, openCanStarted;
        static bool Has(string id) => GameManager.Instance?.State.Progress.StoryMilestones?.Contains(id) == true;
        static void Mark(string id)
        {
            var progress = GameManager.Instance.State.Progress;
            var markers = progress.StoryMilestones ?? (progress.StoryMilestones = new System.Collections.Generic.List<string>());
            if (!markers.Contains(id)) markers.Add(id);
        }

        public static void Begin(ExplorationSystem system)
        {
            Mark(Started);
            if (!system.GetComponent<ExpeditionShedOpening>()) system.gameObject.AddComponent<ExpeditionShedOpening>();
        }
        public static void Resume(ExplorationSystem system)
        {
            if (Has(Started) && !Has(Completed) && !system.GetComponent<ExpeditionShedOpening>())
                system.gameObject.AddComponent<ExpeditionShedOpening>();
        }
        void Awake()
        {
            settings = Resources.Load<RepairOpeningSettings>("Expedition/RepairOpening");
            exploration = GetComponent<ExplorationSystem>();
            dialogue = GetComponent<ExpeditionDialogue>();
            guideDirector = GetComponent<GameGuideDirector>();
        }
        void OnEnable()
        {
            GameEvents.CardUsed += OnCardUsed;
        }
        void OnDisable()
        {
            GameEvents.CardUsed -= OnCardUsed;
        }
        void Update()
        {
            if (!dialogue) dialogue = GetComponent<ExpeditionDialogue>();
            if (!settings || !exploration.IsExploring || !dialogue || RepairOpeningSession.Active ||
                Services.Director?.IsTransitioning == true) return;
            if (!prompted)
            {
                prompted = true;
                if (!Has(Radio))
                {
                    FindObjectOfType<HandPanelToggleView>(true)?.Expand();
                    float spokenSeconds = Mathf.Max(settings.minimumCaptionSeconds,
                        (settings.drinkCaption?.Length ?? 0) / Mathf.Max(1, settings.captionCharactersPerSecond));
                    if (settings.drinkVoice) spokenSeconds = Mathf.Max(spokenSeconds, settings.drinkVoice.length);
                    radioDelayRemaining = spokenSeconds + settings.radioDelayAfterDrinkCaption;
                    dialogue.Replace(settings.drinkCaption, settings.drinkVoice,
                        spokenSeconds, settings.voiceVolume);
                    drinkGuideAt = Time.unscaledTime + Mathf.Max(0, settings.drinkGuideDelaySeconds);
                    drinkScheduled = true;
                }
                return;
            }
            if (!drinkTriggered && drinkScheduled && Time.unscaledTime >= drinkGuideAt)
            {
                drinkTriggered = true;
                guideDirector?.Get("drink-water")?.Trigger();
            }
            if (Time.timeScale <= 0 || AudioListener.pause) return;
            if (!Has(Radio))
            {
                radioDelayRemaining -= Time.unscaledDeltaTime;
                if (radioDelayRemaining > 0) return;
                var station = ExpeditionContextSlot.Station;
                var node = station?.Profile.nodes.FirstOrDefault(n => n.id == settings.radioNodeId);
                var origin = node == null ? null : transform.Find("[PCG Generated]/" + node.anchorId + " · 同源展开");
                var pawn = FindObjectOfType<ExplorationPawnView>();
                if (!origin || !pawn) { Debug.LogError("A3 广播缺少修车棚锚点或棋子。", this); enabled = false; return; }
                Mark(Radio); radioStarted = true;
                dialogue.ReplaceFrom(settings.radioCaption, settings.radioVoice, origin, pawn.transform,
                    settings.radioNearDistance, settings.radioFarDistance, 0, settings.voiceVolume);
                return;
            }
            if (radioStarted && dialogue.IsSpeaking) return;
            if (!Has(Completed))
            {
                Mark(Completed);
                // Do not pull the player back if they walked away during the broadcast.
                if (exploration.CurrentNodeId == settings.radioNodeId) exploration.PublishCurrentPlace();
            }
            var openCan = guideDirector != null ? guideDirector.Get("open-can") : null;
            if (openCan == null || openCan.HasTriggered) enabled = false;
        }

        void OnCardUsed(string owner, CardData card)
        {
            if (!settings || card != settings.water || openCanStarted) return;
            drinkTriggered = true;
            guideDirector?.Get("drink-water")?.Close();
            openCanStarted = true;
            StartCoroutine(OpenCanAfterGap());
        }

        IEnumerator OpenCanAfterGap()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0, settings.guideSequenceGapSeconds));
            guideDirector?.Get("open-can")?.Trigger();
        }
    }
}
