using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Events;
namespace Snowrail.Map.Regions {
 // Map owns discovery timing/identity. The existing Events system owns story, cards and responses.
 public sealed class SandboxDiscoveries:MonoBehaviour {
  public SandboxDiscoveryProfile profile;
  public RegionAtlasJourney journey;public RegionAtlasView view;
  AtlasEventRules rules;readonly HashSet<string> queued=new HashSet<string>(StringComparer.Ordinal);
  AtlasLiveDiscoveryQuery discovery;HashSet<string> sourceKinds;
  readonly HashSet<string> announced=new HashSet<string>(StringComparer.Ordinal);
  readonly HashSet<string> confirmed=new HashSet<string>(StringComparer.Ordinal);
  SandboxDemoJourney demo;
  float nextScan,nextCard;int known=-1;Vector3 scanned;bool initialized;
  static readonly Unity.Profiling.ProfilerMarker tickMarker=new Unity.Profiling.ProfilerMarker("Snowrail.Discoveries.Tick");
  GameObject ui,handUI;Snowrail.UI.EventTableWindowView table;
  Snowrail.Exploration.ExplorationDebugPanel debugPanel;bool restoreDebug;
  public static void Install(SandboxSceneEntry entry,RegionAtlasJourney journey,RegionAtlasView view){
   var profile=Resources.Load<SandboxDiscoveryProfile>(SandboxDiscoveryProfile.ResourcePath);
   if(!profile||!profile.enabledDiscoveries)return;
   var bridge=entry.gameObject.AddComponent<SandboxDiscoveries>();bridge.profile=profile;bridge.journey=journey;bridge.view=view;
  }
  void Start(){
   if(!profile.eventUI||!profile.handUI)throw new InvalidOperationException("地点发现缺少组员事件牌或手牌预制体。");
   if(profile.queryRadiusCells<1||profile.queryRadiusCells>16||profile.scanSeconds<.2f)throw new InvalidOperationException("地点发现查询配置不合法。");
   rules=Snowrail.Events.EventSystem.Instance?.Rules;
   if(rules==null)throw new InvalidOperationException("EventContentLoader 没有提供沙盘事件规则。");
   journey.world.Initialize();var memory=journey.world.Memory;
   demo=journey.GetComponent<SandboxDemoJourney>();
   discovery=new AtlasLiveDiscoveryQuery(journey.world);sourceKinds=new HashSet<string>(profile.sourceKinds,StringComparer.Ordinal);
   announced.UnionWith(memory.announcedDiscoveries);
   foreach(var pending in memory.pendingDiscoveries)queued.Add(Key(pending));
   // One authored UI, same event registry. Do not introduce a second card/presentation system.
   // UiRoot 已经是场景内正式 UI：即使 EventUI 当前隐藏，也不能再实例化一份旧的 Sandbox 事件 UI。
   var existingPile = FindObjectOfType<Snowrail.UI.EventPileView>(true);
   bool hasUiRoot = FindObjectOfType<Snowrail.UI.CardDragLayer>(true) != null;
   if(existingPile != null){
    table=existingPile.GetComponentInChildren<Snowrail.UI.EventTableWindowView>(true);
   }else if(!hasUiRoot){
    ui=Instantiate(profile.eventUI,transform,false);
    ui.GetComponent<UnityEngine.UI.CanvasScaler>().screenMatchMode=UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
    table=ui.GetComponentInChildren<Snowrail.UI.EventTableWindowView>(true);
   }
   if(!FindObjectOfType<Snowrail.UI.HandCardHud>(true)){
    handUI=Instantiate(profile.handUI,transform,false);handUI.SetActive(false);
   }
   // The sandbox has the real card UI; the legacy exploration escape panel would cover it.
   debugPanel=FindObjectOfType<Snowrail.Exploration.ExplorationDebugPanel>();
   if(debugPanel){restoreDebug=debugPanel.enabled;debugPanel.enabled=false;}
   initialized=true;
  }
  static string Key(AtlasEventEvidence place)=>place.placeId+"|"+place.storyId;
  void Update(){if(!initialized)return;
   if(!table)table=FindObjectOfType<Snowrail.UI.EventTableWindowView>(true);
   bool open=table&&table.gameObject.activeInHierarchy;view.EventTableOpen=open;
   journey.SetEventStop(open);
   if(handUI&&handUI.activeSelf!=open)handUI.SetActive(open);
   Tick();
  }
  public void Tick(){
   using var sample=tickMarker.Auto();
   var events=Snowrail.Events.EventSystem.Instance;
   if(events?.Library==null||!journey.Convoy)return;
   var world=journey.world;var memory=world.Memory;
   if(Time.unscaledTime>=nextScan){
    nextScan=Time.unscaledTime+profile.scanSeconds;
    var position=journey.cars[0].position;bool kindsChanged=!sourceKinds.SetEquals(profile.sourceKinds);
    if(kindsChanged){sourceKinds.Clear();sourceKinds.UnionWith(profile.sourceKinds);}
    bool knowledgeChanged=kindsChanged||known!=memory.knownCells.Count||!confirmed.SetEquals(view.ConfirmedPlaces);
    if(knowledgeChanged||(position-scanned).sqrMagnitude>world.Plan.hexRadius*world.Plan.hexRadius){
     var currentConfirmed=new HashSet<string>(view.ConfirmedPlaces,StringComparer.Ordinal);
     var loaded=new HashSet<string>(events.Library.Stories.Where(s=>s.Source==EventStorySource.Sandbox).Select(s=>s.StoryId));
     if(discovery.TryRead(position,profile.queryRadiusCells,rules,sourceKinds,currentConfirmed,loaded,out var evidence,out var error)){
      known=memory.knownCells.Count;scanned=position;
      confirmed.Clear();confirmed.UnionWith(currentConfirmed);
      bool changed=false;
      foreach(var place in evidence.OrderBy(p=>(p.position-position).sqrMagnitude).ThenBy(p=>p.placeId,StringComparer.Ordinal)){
       if(!InDemoFocus(place))continue;
       if(!place.HasUsableStory||!profile.sourceKinds.Contains(place.sourceKind)||place.knowledge=="Unrevealed")continue;
       string key=Key(place);if(announced.Contains(key)||!queued.Add(key))continue;
       memory.pendingDiscoveries.Add(place);changed=true;
      }
      if(changed)world.Save();
     }else if(error!=RegionAtlasExploration.FactsPending)Debug.LogWarning("[沙盘发现] 地点查询暂未就绪："+error);
    }
   }
   if(Time.unscaledTime<nextCard||memory.pendingDiscoveries.Count==0)return;
   var active=events.ActiveEvents;
   if(events.MaxConcurrentEvents>0&&active.Count(e=>e.Status!=EventStatus.Resolved)>=events.MaxConcurrentEvents)return;
   var candidate=memory.pendingDiscoveries[0];
   if(!InDemoFocus(candidate)){memory.pendingDiscoveries.RemoveAt(0);queued.Remove(Key(candidate));world.Save();return;}
   var id=events.PublishKnownPlace(world.Plan.worldId,candidate,profile.timeToLive);
   nextCard=Time.unscaledTime+profile.cardSpacingSeconds;
   if(string.IsNullOrEmpty(id)){
    // Retain unavailable content, but let later discoveries use the next publication slot.
    if(memory.pendingDiscoveries.Count>1){memory.pendingDiscoveries.RemoveAt(0);memory.pendingDiscoveries.Add(candidate);}
    return;
   }
   string sent=Key(candidate);announced.Add(sent);memory.announcedDiscoveries.Add(sent);
   memory.pendingDiscoveries.RemoveAt(0);queued.Remove(sent);world.Save();
  }
  bool InDemoFocus(AtlasEventEvidence place)=>!demo||!demo.config.focusDemoDiscoveries||(!demo.config.opening&&place.sourceKind=="impact");
  void OnDisable(){if(journey)journey.SetEventStop(false);}
  void OnDestroy(){if(journey)journey.SetEventStop(false);if(view)view.EventTableOpen=false;if(debugPanel&&restoreDebug)debugPanel.enabled=true;if(ui)Destroy(ui);if(handUI)Destroy(handUI);}
 }
}
