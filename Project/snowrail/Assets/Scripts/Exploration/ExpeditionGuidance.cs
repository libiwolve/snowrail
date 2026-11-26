using System.Collections.Generic;
using System.Linq;
using Snowrail.Core;
using Snowrail.Events;
using Snowrail.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Exploration
{
    // Presentation only: reads existing story state; never advances or grants anything.
    [DisallowMultipleComponent]
    public sealed class ExpeditionGuidance : MonoBehaviour
    {
        ExpeditionGuidanceSettings settings;
        ExplorationSystem exploration;
        Snowrail.Events.EventSystem events;
        HandPanelToggleView hand;
        EventTableWindowView table;
        readonly HashSet<string> arrived=new HashSet<string>();
        readonly HashSet<string> finished=new HashSet<string>();
        readonly HashSet<string> finishedPlaces=new HashSet<string>();
        Text subtitle,objective,hint;
        GameObject overlay;
        ExpeditionRewardFeedback receipt;
        ExpeditionBoardWalk walk;
        AudioSource voice;
        ExpeditionGuidanceSettings.Place pendingDeparture;
        string explorationObjective;
        float subtitleUntil,nextPoll;
        HandCardHud observedHand;
        readonly HashSet<string> openedContainers=new HashSet<string>();
        void ContainerOpened(CardInstance card){if(card?.Data)openedContainers.Add(card.Id);}
        string HandLearningHint()
        {
            if(!settings.showHandLearning || RepairOpeningSession.Active || Services.Hand==null || !GameManager.Instance)return "";
            var cards=Services.Hand.GetHandList(GameManager.Instance.State.ControlledCharacterId);
            var bag=cards.FirstOrDefault(c=>c.Contents!=null && !openedContainers.Contains(c.Id));
            if(bag!=null)return settings.containerHint.Replace("{0}",bag.DisplayName);
            var crafting=Snowrail.Cards.HandCraftingSettings.Current;
            if(crafting)foreach(var recipes in crafting.Tables ?? System.Array.Empty<Snowrail.Cards.CardRecipeTable>())
            {
                if(!recipes)continue;
                foreach(var recipe in recipes.Recipes ?? System.Array.Empty<Snowrail.Cards.CardRecipeTable.Recipe>())
                    if(recipe!=null && recipe.Enabled && recipe.IsValid &&
                        cards.Any(c=>c.Data==recipe.First) && cards.Any(c=>c.Data==recipe.Second))
                        return settings.craftingHint.Replace("{0}",recipe.First.DisplayName).Replace("{1}",recipe.Second.DisplayName);
            }
            return "";
        }
        float nextBoardingVoice;
        bool remindHandAfterSettlement;
        public string CurrentHint => hint ? hint.text : "";
        public string CurrentObjective => objective ? objective.text : "";
        public string CurrentSubtitle => subtitle ? subtitle.text : "";
        public string CompletedVisitHint(string nodeId) => settings && finishedPlaces.Contains(nodeId)
            ? settings.completedVisitHint : "";

        public void Bind(ExplorationSystem system,ExpeditionGuidanceSettings config)
        {
            exploration=system;settings=config;
            overlay=new GameObject("开局引导",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            overlay.transform.SetParent(transform,false);
            var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=145;
            var scaler=overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            // No raycaster: guidance must never intercept a card or map click.
            subtitle=Label("念白",new Vector2(.5f,0),new Vector2(0,390),new Vector2(900,62),22,TextAnchor.MiddleCenter);
            objective=Label("当前方向",new Vector2(1,1),new Vector2(-260,-108),new Vector2(440,62),19,TextAnchor.MiddleLeft);
            hint=Label("操作提示",new Vector2(.5f,0),new Vector2(0,390),new Vector2(1000,70),22,TextAnchor.MiddleCenter);
            explorationObjective=settings.initialObjective;
            objective.text=explorationObjective;
            voice=gameObject.AddComponent<AudioSource>();voice.playOnAwake=false;voice.spatialBlend=0;voice.volume=settings.voiceVolume;
        }
        Text Label(string name,Vector2 anchor,Vector2 position,Vector2 size,int fontSize,TextAnchor alignment)
        {
            var panel=new GameObject(name,typeof(RectTransform),typeof(Image));panel.transform.SetParent(overlay.transform,false);
            var rt=(RectTransform)panel.transform;rt.anchorMin=rt.anchorMax=anchor;rt.anchoredPosition=position;rt.sizeDelta=size;
            var bg=panel.GetComponent<Image>();bg.color=new Color(.08f,.12f,.15f,.85f);bg.raycastTarget=false;
            var go=new GameObject("Text",typeof(RectTransform),typeof(Text));go.transform.SetParent(rt,false);
            var tr=(RectTransform)go.transform;tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=new Vector2(16,6);tr.offsetMax=new Vector2(-16,-6);
            var text=go.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize=fontSize;text.alignment=alignment;text.color=new Color(.92f,.88f,.75f);text.raycastTarget=false;
            return text;
        }
        void Speak(string text,AudioClip clip)
        {
            if(string.IsNullOrWhiteSpace(text) && !clip)return;
            if(ExpeditionDialogue.Current)
            {
                ExpeditionDialogue.Current.Replace(text,clip,settings.subtitleSeconds,settings.voiceVolume);
                subtitle.text="";subtitleUntil=0;return;
            }
            subtitle.text=text;subtitleUntil=Time.unscaledTime+Mathf.Max(settings.subtitleSeconds,clip ? clip.length+.5f : 0);
            voice.Stop();if(clip)voice.PlayOneShot(clip);
        }
        bool SpeechBusy => (ExpeditionDialogue.Current && ExpeditionDialogue.Current.IsSpeaking) ||
            (voice && voice.isPlaying) || Time.unscaledTime<subtitleUntil;
        public void SpeakBoardingBlocked()
        {
            if(!settings || !settings.boardingBlockedVoice || !exploration ||
                exploration.BoardingVisitsComplete || Time.unscaledTime<nextBoardingVoice)return;
            Speak(settings.boardingBlockedCaption,settings.boardingBlockedVoice);
            nextBoardingVoice=Time.unscaledTime+settings.boardingBlockedVoice.length+.5f;
        }
        // Map cues use the same quiet subtitle/voice channel, never a second event table.
        public void ShowEnvironmentLine(string text,AudioClip clip)
        {
            if(!isActiveAndEnabled || !settings || !exploration || !exploration.IsExploring ||
                SpeechBusy || (events && events.InChain) || (table && table.isActiveAndEnabled))return;
            Speak(text,clip);
        }
        void Discovered(IReadOnlyList<string> ids)
        {
            var profile=ExpeditionContextSlot.Station?.Profile;
            if(!profile || string.IsNullOrEmpty(settings.discoveryHint))return;
            var names=profile.nodes.Where(p=>ids.Contains(p.id)).Select(p=>p.label).ToArray();
            if(names.Length>0)ShowEnvironmentLine(settings.discoveryHint.Replace("{0}",string.Join("、",names)),null);
        }
        void Update()
        {
            if(!settings||!exploration)return;
            if(Time.unscaledTime<nextPoll)return;nextPoll=Time.unscaledTime+.1f;
            if(!events)
            {
                events=Snowrail.Events.EventSystem.Instance;
                if(events)events.ChainFinished+=Finished;
            }
            if(!hand)hand=FindObjectOfType<HandPanelToggleView>(true);
            if(observedHand!=HandCardHud.Instance)
            {
                if(observedHand)observedHand.ContainerOpened-=ContainerOpened;
                observedHand=HandCardHud.Instance;
                if(observedHand)observedHand.ContainerOpened+=ContainerOpened;
            }
            if(!table)table=FindObjectOfType<EventTableWindowView>(true);
            if(!receipt)receipt=GetComponent<ExpeditionRewardFeedback>();
            if(walk!=exploration.BoardWalk)
            {
                if(walk)walk.LandmarksRevealed-=Discovered;
                walk=exploration.BoardWalk;
                if(walk)walk.LandmarksRevealed+=Discovered;
            }
            overlay.SetActive(exploration.IsExploring && !(receipt && receipt.IsPresenting));
            if(!exploration.IsExploring){pendingDeparture=null;return;}
            var place=settings.places.FirstOrDefault(p=>p.nodeId==exploration.CurrentNodeId);
            if (exploration.AtBoardingPoint && !exploration.BoardingVisitsComplete) place = null;
            if(place!=null && arrived.Add(place.nodeId) && !SpeechBusy)Speak(place.arrival,place.arrivalVoice);
            var focus=events ? events.Focused : null;
            bool tableOpen=table && table.isActiveAndEnabled;
            // Opening a story gives its card narration priority over the map arrival cue.
            if (tableOpen && voice.isPlaying) voice.Stop();
            // Let the player finish reading the receipt before giving the next direction.
            if(pendingDeparture!=null && !tableOpen && !(events && events.InChain) &&
                !(receipt && receipt.IsPresenting) && !SpeechBusy)
            {
                Speak(pendingDeparture.departure,pendingDeparture.departureVoice);
                pendingDeparture=null;
            }
            string instruction="";
            if(hand && hand.IsExpanded)remindHandAfterSettlement=false;
            if(events && events.InChain)
            {
                var view=focus!=null ? events.GetView(focus.InstanceId) : null;
                if(!tableOpen)instruction=settings.openEventHint;
                else if(view!=null && (view.Kind==ModuleKind.Node || view.ResponseLocked))instruction=settings.continueHint;
                else if(view!=null && view.Kind==ModuleKind.Settlement)instruction=settings.settlementHint;
                else if(focus!=null && table.Confirm && table.Confirm.interactable &&
                    events.GetTableCards(focus.InstanceId)?.Slots.Count>0)
                    instruction=settings.confirmActionHint;
                else if(hand && !hand.IsExpanded)instruction=settings.openHandHint;
                else if(view!=null)
                {
                    var action=settings.actions.FirstOrDefault(a=>a.moduleId==view.ModuleId);
                    if(action!=null)instruction=action.text;
                }
            }
            else if(table && table.isActiveAndEnabled)instruction=settings.closeTableHint;
            else if(remindHandAfterSettlement && !(receipt && receipt.IsPresenting))instruction=settings.settledHandHint;
            string learning=HandLearningHint();
            if(hand && hand.IsExpanded && !string.IsNullOrEmpty(learning))
            {
                var current=focus!=null ? events?.GetView(focus.InstanceId) : null;
                if(!tableOpen || string.IsNullOrEmpty(instruction)) instruction=learning;
                else if(current?.Kind==ModuleKind.Demand && !current.ResponseLocked &&
                    !(table.Confirm && table.Confirm.interactable)) instruction+="\n"+learning;
            }
            if(string.IsNullOrEmpty(instruction) && !tableOpen)instruction=settings.walkHint;
            bool dialogueVisible=Snowrail.Dialogue.DialogueUI.IsAnyShowing ||
                (ExpeditionDialogue.Current && !string.IsNullOrWhiteSpace(ExpeditionDialogue.Current.CurrentText));
            hint.text=instruction;
            hint.transform.parent.gameObject.SetActive(!dialogueVisible && !string.IsNullOrEmpty(instruction));
            // Keep the strip between the table and hand, never over their cards.
            // On the map, keep the instruction clear of the left context cards and hand button.
            var hintRect=(RectTransform)hint.transform.parent;
            hintRect.anchorMin=hintRect.anchorMax=new Vector2(.5f,0);
            hintRect.anchoredPosition=tableOpen ? new Vector2(0,270) : new Vector2(0,150);
            hintRect.sizeDelta=tableOpen ? new Vector2(1100,90) : new Vector2(800,70);
            subtitle.transform.parent.gameObject.SetActive(!tableOpen && Time.unscaledTime<subtitleUntil && !string.IsNullOrEmpty(subtitle.text));
            // A persistent direction is useful on the map, but not over the card table.
            // Boarding is a temporary location cue; walking away restores the investigation direction.
            objective.text=exploration.CanBoardNow && !string.IsNullOrEmpty(settings.boardingObjective)
                ? settings.boardingObjective : explorationObjective;
            if (!exploration.BoardingVisitsComplete) objective.text = exploration.BoardingBlockReason;
            objective.transform.parent.gameObject.SetActive(!(table && table.isActiveAndEnabled) && !string.IsNullOrEmpty(objective.text));
        }
        void Finished(string instance)
        {
            if(!isActiveAndEnabled || !exploration.IsExploring)return;
            if(!finished.Add(instance))return;
            remindHandAfterSettlement=true;
            var source=events.ActiveEvents.FirstOrDefault(e=>e.InstanceId==instance)?.SourceNodeId;
            if(source!=null && source.StartsWith("boarding/",System.StringComparison.Ordinal))return;
            var place=settings.places.FirstOrDefault(p=>source==p.nodeId ||
                (source!=null && source.EndsWith("/"+p.nodeId,System.StringComparison.Ordinal)));
            if(place==null)return;
            finishedPlaces.Add(place.nodeId);
            var next=settings.places.FirstOrDefault(p=>!p.optional && !finishedPlaces.Contains(p.nodeId));
            explorationObjective=!string.IsNullOrEmpty(place.completionObjective) ? place.completionObjective :
                next!=null ? next.objective : settings.allCompleteObjective;
            pendingDeparture=place;
        }
        void OnDisable(){pendingDeparture=null;if(overlay)overlay.SetActive(false);if(voice)voice.Stop();}
        void OnDestroy(){if(observedHand)observedHand.ContainerOpened-=ContainerOpened;if(events)events.ChainFinished-=Finished;if(walk)walk.LandmarksRevealed-=Discovered;if(overlay)Destroy(overlay);if(voice)Destroy(voice);}
    }
}
