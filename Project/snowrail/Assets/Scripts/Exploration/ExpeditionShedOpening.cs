using System.Collections;
using System.Collections.Generic;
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
        GuideRuntime openCanGuide;
        GuideRuntime readMapGuide;
        HandCardHud handHud;
        GuideRuntime hideHandGuide;
        GuideRuntime moveGuide;
        GuideRuntime taskGuide;
        GuideRuntime storageGuide;
        GuideRuntime goHomeGuide;
        bool prompted, radioStarted;
        float radioDelayRemaining;
        float drinkGuideAt;
        bool drinkScheduled, drinkTriggered, openCanStarted, readMapStarted, hideHandStarted;
        bool storageEventFinished;
        readonly Dictionary<string, string> chainSources = new Dictionary<string, string>();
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
            openCanGuide = guideDirector != null ? guideDirector.Get("open-can") : null;
            readMapGuide = guideDirector != null ? guideDirector.Get("read-map") : null;
            hideHandGuide = guideDirector != null ? guideDirector.Get("hide-hand") : null;
            moveGuide = guideDirector != null ? guideDirector.Get("move-right") : null;
            taskGuide = guideDirector != null ? guideDirector.Get("task-panel") : null;
            storageGuide = guideDirector != null ? guideDirector.Get("go-storage") : null;
            goHomeGuide = guideDirector != null ? guideDirector.Get("go-home") : null;
            if (openCanGuide != null) openCanGuide.Closed += OnOpenCanClosed;
            if (hideHandGuide != null) hideHandGuide.Closed += OnHideHandClosed;
            if (moveGuide != null) moveGuide.Closed += OnMoveGuideClosed;
            if (taskGuide != null) taskGuide.Closed += OnTaskGuideClosed;
            if (storageGuide != null) storageGuide.Closed += OnStorageGuideClosed;
            if (goHomeGuide != null) goHomeGuide.Closed += OnGoHomeClosed;
        }
        void OnEnable()
        {
            GameEvents.CardUsed += OnCardUsed;
            BindHand();
            if (Snowrail.Events.EventSystem.Instance != null)
            {
                Snowrail.Events.EventSystem.Instance.ChainStarted += OnChainStarted;
                Snowrail.Events.EventSystem.Instance.ChainFinished += OnChainFinished;
            }
        }
        void OnDisable()
        {
            GameEvents.CardUsed -= OnCardUsed;
            if (handHud) handHud.ReadingOpened -= OnReadingOpened;
            handHud = null;
            if (Snowrail.Events.EventSystem.Instance != null)
            {
                Snowrail.Events.EventSystem.Instance.ChainStarted -= OnChainStarted;
                Snowrail.Events.EventSystem.Instance.ChainFinished -= OnChainFinished;
            }
            if (openCanGuide != null) openCanGuide.Closed -= OnOpenCanClosed;
            if (hideHandGuide != null) hideHandGuide.Closed -= OnHideHandClosed;
            if (moveGuide != null) moveGuide.Closed -= OnMoveGuideClosed;
            if (taskGuide != null) taskGuide.Closed -= OnTaskGuideClosed;
            if (storageGuide != null) storageGuide.Closed -= OnStorageGuideClosed;
            if (goHomeGuide != null) goHomeGuide.Closed -= OnGoHomeClosed;
        }
        void Update()
        {
            BindHand();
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
                var drinkGuide = guideDirector != null ? guideDirector.Get("drink-water") : null;
                if (HasWater())
                {
                    drinkGuide?.Trigger();
                }
                else
                {
                    drinkGuide?.CompleteSilently();
                    StartOpenCanAfterGap();
                }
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
            var hideHand = guideDirector != null ? guideDirector.Get("hide-hand") : null;
            var finalGuide = goHomeGuide ?? storageGuide ?? moveGuide ?? hideHand;
            if (finalGuide == null || finalGuide.HasTriggered) enabled = false;
        }

        bool HasWater()
        {
            var state = GameManager.Instance?.State;
            var hand = Services.Hand;
            if (state == null || hand == null || settings == null || settings.water == null) return true;
            var cards = hand.GetHandList(state.ControlledCharacterId);
            if (cards == null) return true;
            for (int i = 0; i < cards.Count; i++)
                if (cards[i] != null && cards[i].Data == settings.water) return true;
            return false;
        }

        void StartOpenCanAfterGap()
        {
            if (openCanStarted) return;
            openCanStarted = true;
            StartCoroutine(OpenCanAfterGap());
        }

        void OnOpenCanClosed(GuideRuntime guide)
        {
            if (readMapStarted || guideDirector == null) return;
            readMapStarted = true;
            StartCoroutine(ReadMapAfterGap());
        }

        void BindHand()
        {
            if (handHud == HandCardHud.Instance) return;
            if (handHud) handHud.ReadingOpened -= OnReadingOpened;
            handHud = HandCardHud.Instance;
            if (handHud) handHud.ReadingOpened += OnReadingOpened;
        }

        void OnReadingOpened(CardInstance card)
        {
            if (readMapGuide == null || card?.Data != readMapGuide.Entry.card) return;
            readMapGuide.CompleteSilently();
            readMapGuide.Close();
        }

        bool HasGuideMap()
        {
            var state = GameManager.Instance?.State;
            return state != null && readMapGuide?.Entry.card != null &&
                Services.Hand?.GetHandList(state.ControlledCharacterId)?
                    .Any(card => card?.Data == readMapGuide.Entry.card) == true;
        }

        IEnumerator ReadMapAfterGap()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0, settings.guideSequenceGapSeconds));
            if (readMapGuide != null && !readMapGuide.HasTriggered && HasGuideMap())
            {
                FindObjectOfType<HandPanelToggleView>(true)?.Expand();
                readMapGuide.Trigger();
                while (readMapGuide.IsOpen && HasGuideMap()) yield return null;
            }
            // A discarded/stored map must not strand the remaining opening tutorials.
            readMapGuide?.CompleteSilently();
            readMapGuide?.Close();
            while (CardReadingWindow.IsOpen) yield return null;
            if (hideHandStarted) yield break;
            hideHandStarted = true;
            yield return HideHandAfterGap();
        }

        void OnHideHandClosed(GuideRuntime guide)
        {
            StartCoroutine(MoveAfterGap());
        }

        void OnMoveGuideClosed(GuideRuntime guide)
        {
            StartCoroutine(TaskAfterGap());
        }

        void OnTaskGuideClosed(GuideRuntime guide)
        {
            StartCoroutine(StorageAfterGap());
        }

        void OnStorageGuideClosed(GuideRuntime guide)
        {
            if (storageEventFinished) StartCoroutine(GoHomeAfterGap());
        }

        void OnGoHomeClosed(GuideRuntime guide)
        {
            enabled = false;
        }

        void OnChainStarted(string instanceId)
        {
            var events = Snowrail.Events.EventSystem.Instance;
            var source = events?.ActiveEvents?
                .FirstOrDefault(e => e.InstanceId == instanceId)?.SourceNodeId;
            if (!string.IsNullOrEmpty(source)) chainSources[instanceId] = source;
        }

        void OnChainFinished(string instanceId)
        {
            if (!chainSources.TryGetValue(instanceId, out var source) || string.IsNullOrEmpty(source))
                OnChainStarted(instanceId);
            chainSources.TryGetValue(instanceId, out source);
            chainSources.Remove(instanceId);
            if (string.IsNullOrEmpty(source)) return;
            if (!source.EndsWith("/A2", System.StringComparison.Ordinal) &&
                source != "A2") return;
            storageEventFinished = true;
            if (storageGuide != null && storageGuide.HasTriggered && !storageGuide.IsOpen)
                StartCoroutine(GoHomeAfterGap());
        }

        IEnumerator HideHandAfterGap()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0, settings.guideSequenceGapSeconds));
            guideDirector?.Get("hide-hand")?.Trigger();
        }

        IEnumerator MoveAfterGap()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0, settings.guideSequenceGapSeconds));
            guideDirector?.Get("move-right")?.Trigger();
        }

        IEnumerator TaskAfterGap()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0, settings.guideSequenceGapSeconds));
            guideDirector?.Get("task-panel")?.Trigger();
        }

        IEnumerator StorageAfterGap()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0, settings.guideSequenceGapSeconds));
            guideDirector?.Get("go-storage")?.Trigger();
        }

        IEnumerator GoHomeAfterGap()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0, settings.guideSequenceGapSeconds));
            guideDirector?.Get("go-home")?.Trigger();
        }

        void OnCardUsed(string owner, CardData card)
        {
            if (!settings || card != settings.water || openCanStarted) return;
            drinkTriggered = true;
            var drinkGuide = guideDirector != null ? guideDirector.Get("drink-water") : null;
            drinkGuide?.CompleteSilently();
            drinkGuide?.Close();
            StartOpenCanAfterGap();
        }

        IEnumerator OpenCanAfterGap()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0, settings.guideSequenceGapSeconds));
            guideDirector?.Get("open-can")?.Trigger();
        }
    }
}
