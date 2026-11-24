using System;
using System.Collections;
using System.Linq;
using Snowrail.Core;
using Snowrail.Events;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    public sealed class RepairOpeningController : MonoBehaviour
    {
        RepairOpeningSettings settings;
        RepairOpeningView presentation;
        EventSystem events;
        EventTableWindowView window;
        ExpeditionContextCards places;
        ExpeditionGuidance guidance;
        CardInstance wrench;
        string instanceId, moduleId, owner;
        bool restored, finished, finishing;
        EventTableView table;
        RepairOpeningSettings.Beat currentBeat;
        RepairOpeningTransition arrival;
        bool arriving=true;
        bool radioStarted;
        public string InstanceId => instanceId;

        void Awake()
        {
            arrival=gameObject.AddComponent<RepairOpeningTransition>();
            StartCoroutine(arrival.Fade(1,0));
        }

        IEnumerator Start()
        {
            settings = Resources.Load<RepairOpeningSettings>("Expedition/RepairOpening");
            if (!settings || !settings.wrench || !settings.water || !settings.roomBackground || !settings.roomPlaceCard)
                throw new InvalidOperationException("修理室开场配置或卡面缺失：Expedition/RepairOpening。");
            var exploration = GetComponent<ExplorationSystem>();
            float deadline = Time.realtimeSinceStartup + 30;
            while (!exploration.IsExploring || !EventSystem.Instance || Services.Hand == null ||
                   !(window = FindObjectOfType<EventTableWindowView>(true)))
            {
                if (Time.realtimeSinceStartup > deadline) throw new InvalidOperationException("修理室等待探险与牌桌初始化超时。");
                yield return null;
            }
            events = EventSystem.Instance;
            if (events.Library.FindStory(settings.storyId) == null)
                throw new InvalidOperationException("缺少修理室剧情：" + settings.storyId);
            foreach (var beat in settings.beats.Where(b => b.automaticContinue))
            {
                var node = events.Library.FindStory(settings.storyId).Modules
                    .FirstOrDefault(m => m.Id == beat.moduleId) as EventNode;
                if (node == null || !node.WaitForContinue || string.IsNullOrWhiteSpace(beat.caption))
                    throw new InvalidOperationException("自动叙事需配置等待继续的 node 与完整字幕：" + beat.moduleId);
            }
            owner = GameManager.Instance.State.ControlledCharacterId;
            GameManager.Instance.State.World.TotalMinutes = settings.dawnMinutes;
            wrench = EnsureItem(settings.wrench); EnsureItem(settings.water);
            guidance = GetComponent<ExpeditionGuidance>(); if (guidance) guidance.enabled = false;
            places = GetComponent<ExpeditionContextCards>();
            places?.SetOpeningPlace(settings.roomPlaceCard, settings.roomTitle);
            presentation = gameObject.AddComponent<RepairOpeningView>(); presentation.Build(settings, window);
            instanceId = events.Publish(settings.storyId, ExpeditionContextSlot.Station.WorldId + "/opening/repair-intro", 0);
            if (string.IsNullOrEmpty(instanceId) || !events.Focus(instanceId))
                throw new InvalidOperationException("修理室剧情无法取得焦点。");
            // Keep the fault node visible before offering the wrench response slot.
            var pile = FindObjectOfType<EventPileView>();
            if (!pile) throw new InvalidOperationException("缺少原事件牌堆，无法打开修理牌桌。");
            pile.OpenEvent(instanceId);
            table = window.Table.GetComponent<EventTableView>();
            table.ExternalNarrationInstanceId = instanceId;
            table.ContinuationGate = CanContinue;
            table.ConfirmLabelOverride=(id,view)=>id==instanceId && view?.ModuleId=="NOD-opening-radio" ? "出棚" : null;
            // Start the first voice under black, then reveal the prepared room and table together.
            while(Services.Director!=null && Services.Director.IsTransitioning)yield return null;
            yield return arrival.Fade(0,settings.arrivalFadeSeconds);
            arrival.Release();Destroy(arrival);arrival=null;arriving=false;
            RepairOpeningLeadIn.Stop();
        }

        CardInstance EnsureItem(CardData data)
        {
            var hand = Services.Hand.GetHandList(owner);
            var backpack = Services.Hand.GetBackpackList(owner);
            var existing = hand.Concat(backpack).FirstOrDefault(c => c.Id == data.Id);
            if (existing != null)
            {
                if (existing.Zone != CardZone.Hand) Services.Hand.Move(existing, backpack, hand, CardZone.Hand);
                return existing;
            }
            return Services.Hand.Create(data, hand, CardZone.Hand)
                ?? throw new InvalidOperationException("开场手牌创建失败：" + data.Id);
        }

        void LateUpdate()
        {
            if (finished || finishing || arriving || string.IsNullOrEmpty(instanceId)) return;
            var snapshot = events.ActiveEvents.FirstOrDefault(e => e.InstanceId == instanceId);
            if (snapshot == null || snapshot.Status == EventStatus.Resolved) { FinishOpening(); return; }
            var view = events.GetView(instanceId);
            if (view == null) return;
            if (radioStarted && view.ModuleId != "NOD-opening-radio")
            {
                ResolveDeparture();
                return;
            }
            if (moduleId != view.ModuleId)
            {
                moduleId = view.ModuleId;
                var beat = currentBeat = settings.beats.FirstOrDefault(b => b.moduleId == moduleId);
                if (beat != null && beat.automaticContinue &&
                    (view.Kind != ModuleKind.Node || string.IsNullOrWhiteSpace(beat.caption)))
                    throw new InvalidOperationException("自动叙事须为有完整字幕的 node：" + moduleId);
                presentation.Show(moduleId=="NOD-opening-radio" ? null : beat);
                window.Table.GetComponent<EventTableView>()?.FrameCurrentStep(1f);
                if (beat != null && beat.platform) places?.SetOpeningPlace(null, null);
                if(moduleId=="NOD-opening-radio")
                {
                    StartRadio();
                    radioStarted=true;
                }
            }
            // EventTableView finishes moving the submitted instance during its callback.
            // Return that same tool afterwards, never mint a duplicate reward wrench.
            if (!restored && moduleId == settings.repairedNode)
            {
                if (!Services.Hand.Move(wrench, null, Services.Hand.GetHandList(owner), CardZone.Hand))
                    throw new InvalidOperationException("修理后归还扳手失败。");
                restored = true;
                if(settings.repairLeadSound)
                {
                    var repairSound=gameObject.AddComponent<AudioSource>();repairSound.playOnAwake=false;
                    repairSound.spatialBlend=0;repairSound.volume=settings.repairLeadVolume;
                    repairSound.PlayOneShot(settings.repairLeadSound);
                    Destroy(repairSound,settings.repairLeadSound.length+.1f);
                }
            }
            bool visible = window.gameObject.activeInHierarchy && table.ShownInstanceId == instanceId;
            presentation.TickReading(visible);
            if (!radioStarted && !arriving && visible && currentBeat != null && currentBeat.automaticContinue && presentation.ReadyToContinue)
                events.Respond(instanceId, owner, Array.Empty<CardInstance>());
        }

        bool CanContinue(string shownInstance, StoryGraphView view)
        {
            if (shownInstance != instanceId || view == null) return true;
            // A new result must first be shown, so a double click cannot skip its first frame.
            return !finishing && !arriving && view.ModuleId==moduleId;
        }

        void StartRadio()
        {
            var dialogue=GetComponent<ExpeditionDialogue>();
            bool first=true;
            // Speech may continue across the doorway. It never resolves the visible story card.
            foreach(var beat in settings.beats.SkipWhile(b=>b.moduleId!="NOD-opening-radio"))
            {
                float seconds=Mathf.Max(settings.minimumCaptionSeconds,beat.caption.Length/settings.captionCharactersPerSecond);
                if(first)
                {
                    var node=ExpeditionContextSlot.Station.Profile.nodes.FirstOrDefault(n=>n.id==settings.radioNodeId);
                    var origin=node==null ? null : transform.Find("[PCG Generated]/"+node.anchorId+" · 同源展开");
                    var pawn=FindObjectOfType<ExplorationPawnView>();
                    if(!origin || !pawn)throw new InvalidOperationException("棚内广播缺少房屋锚点或步行棋子："+settings.radioNodeId);
                    dialogue.ReplaceFrom(beat.caption,beat.voice,origin,pawn.transform,
                        settings.radioNearDistance,settings.radioFarDistance,seconds,settings.voiceVolume);
                    first=false;
                }
                else dialogue.Enqueue(beat.caption,beat.voice,seconds,settings.voiceVolume);
            }
        }

        void ResolveDeparture()
        {
            // Called only after the player's explicit departure response. Do not replay speech.
            for(int i=0;i<settings.beats.Length;i++)
            {
                var snapshot=events.ActiveEvents.FirstOrDefault(e=>e.InstanceId==instanceId);
                if(snapshot==null || snapshot.Status==EventStatus.Resolved)break;
                var view=events.GetView(instanceId);
                var beat=settings.beats.FirstOrDefault(b=>b.moduleId==view?.ModuleId);
                if(view==null || view.Kind!=ModuleKind.Node || beat==null || !beat.automaticContinue)
                    throw new InvalidOperationException("出棚只允许结束剩余叙事节点。");
                events.Respond(instanceId,owner,Array.Empty<CardInstance>());
            }
            FinishOpening();
        }

        void FinishOpening()
        {
            if (finishing || finished) return;
            finishing = true;
            StartCoroutine(RevealShed());
        }

        IEnumerator RevealShed()
        {
            var transition = gameObject.AddComponent<RepairOpeningTransition>();
            yield return transition.Fade(1, settings.departureFadeOutSeconds);
            if (table) { table.ContinuationGate = null; table.ConfirmLabelOverride = null; table.ExternalNarrationInstanceId = null; }
            presentation.Release(); places?.SetOpeningPlace(null, null);
            window.Close();
            FindObjectOfType<HandPanelToggleView>(true)?.Collapse();
            yield return new WaitForSecondsRealtime(Mathf.Max(0, settings.departureBlackSeconds));
            yield return transition.Fade(0, settings.departureFadeInSeconds);
            transition.Release(); Destroy(transition);
            finished = true; RepairOpeningSession.Complete();
            if (guidance) guidance.enabled = true;
            Debug.Log("[Opening] 修理完成并开放步行；广播与独白继续，新对话可打断。");
        }
        void OnDestroy()
        {
            RepairOpeningLeadIn.Stop();
            if (table) { table.ContinuationGate = null; table.ConfirmLabelOverride = null; table.ExternalNarrationInstanceId = null; }
            if (!finished) RepairOpeningSession.Cancel();
            if (presentation) presentation.Release();
        }
    }
}
