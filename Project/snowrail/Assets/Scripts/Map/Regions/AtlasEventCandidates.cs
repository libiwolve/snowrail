using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasEventRule
    {
        public string storyId, displayName, entryModuleId, sourceKind, sourceKey, description, limitation;
        public bool requiresRevisedStory;
    }
    [Serializable] public sealed class AtlasEventRules
    {
        public int version=1;
        public AtlasEventRule[] rules;
        public static AtlasEventRules Load(){
            var asset=Resources.Load<TextAsset>("AtlasEvents/SandboxEventRules");
            if(!asset)throw new InvalidOperationException("缺少沙盘事件地点规则。");
            var result=JsonUtility.FromJson<AtlasEventRules>(asset.text);result.Validate();return result;
        }
        public void Validate(){
            var kinds=new[]{"unavailable","trace","hazard","household","spring","impact","report","stones"};
            if(version!=1||rules==null||rules.Length==0||rules.Any(r=>r==null||string.IsNullOrWhiteSpace(r.storyId)||
                string.IsNullOrWhiteSpace(r.entryModuleId)||!kinds.Contains(r.sourceKind))||rules.Select(r=>r.storyId).Distinct().Count()!=rules.Length)
                throw new ArgumentException("沙盘事件规则存在空项、重复ID或不支持的来源。");
            foreach(var rule in rules)if((rule.sourceKind=="trace"||rule.sourceKind=="hazard")&&string.IsNullOrWhiteSpace(rule.sourceKey))
                throw new ArgumentException("沙盘事件规则缺少精确地点类型。");
        }
    }
    [Serializable] public sealed class AtlasEventEvidence
    {
        public string storyId,placeId,sourceKind,sourceKey,knowledge;
        public Vector3 position;
        // Geography eligibility only. A story must ALSO exist and satisfy its own weights.
        public bool loadedStory,requiresRevisedStory;
        public bool HasUsableStory=>loadedStory&&!requiresRevisedStory;
    }
    [Serializable] public sealed class AtlasEventDecision
    {
        public string storyId,status;
        public AtlasEventEvidence[] evidence;
    }
    [Serializable] public sealed class AtlasEventCandidateSnapshot
    {
        public string format="snowrail.sandbox-event-candidates",worldId,areaId;
        public int schemaVersion=1;
        public Vector3 requested;
        public int radiusCells;
        public AtlasEventDecision[] decisions;
        public string[] unsupported={"eventScheduling","eventRoll","cardPresentation","explorationEventSelection","newSurprisePlacement"};
    }
    // Sandbox only. Read-only, no camera dependency, no player text, no random roll or exploration visit.
    public static class AtlasEventCandidates
    {
        public static bool TryRead(RegionAtlasJourney journey,int radius,AtlasEventRules rules,
            ISet<string> confirmedPlaceIds,ISet<string> loadedStoryIds,out AtlasEventCandidateSnapshot snapshot,out string error){
            snapshot=null;
            if(!journey||!journey.world||journey.cars==null||journey.cars.Length==0||!journey.cars[0]){error="TrainPositionUnavailable";return false;}
            return TryRead(journey.world,journey.cars[0].position,radius,rules,confirmedPlaceIds,loadedStoryIds,out snapshot,out error);
        }
        public static bool TryRead(RegionAtlasWorld world,Vector3 point,int radius,AtlasEventRules rules,
            ISet<string> confirmedPlaceIds,ISet<string> loadedStoryIds,out AtlasEventCandidateSnapshot snapshot,out string error){
            snapshot=null;error=null;
            if(!world){error="WorldUnavailable";return false;}
            if(rules==null){error="RulesUnavailable";return false;}rules.Validate();
            if(!RegionAtlasExploration.TryReadArea(world,point,radius,out var area,out error))return false;
            var plan=world.Plan;var sources=new List<Source>();
            foreach(var place in area.Places){
                string local=place.PlaceId.Substring(plan.worldId.Length+1),kind=null,key="";
                switch(place.Kind){
                    case "human-trace":kind="trace";key=plan.traces.Single(t=>t.id==local).ruleId;break;
                    case "rail-damage":
                        if(plan.UsesRailNetwork){kind="hazard";key=plan.railNetwork.hazards.Single(h=>h.id==local).kind.ToString();}break;
                    case "settlement":if(plan.sites.Any(s=>s.id==local&&s.inhabitedHousehold))kind="household";break;
                    case "hot-spring":kind="spring";break;
                    case "impact-military-ruin":kind="impact";break;
                    case "route-report":kind="report";break;
                }
                if(kind!=null&&place.FootprintCellsInArea.Count>0)sources.Add(new Source{kind=kind,key=key,id=place.PlaceId,position=place.MapLocalCenter,
                    reported=kind=="hazard"&&plan.railNetwork.hazards.Any(h=>h.id==local&&world.Memory.knownNetworkEdges.Contains(h.edgeId)),
                    revealed=!world.profile.discoveryFog||place.FootprintCellsInArea.Any(id=>area.Cells.Any(c=>c.CellId==id&&c.Explored))});
            }
            // Reuse the actual visible rock placement rule, not a generic mountain/resource label.
            foreach(var cell in area.Cells){
                if(!plan.Coordinates(cell.MapLocalCenter,out int ri,out int x,out int z))continue;
                var data=world.LoadFacts(ri);var c=data.cells[z*plan.cellColumns+x];
                var accent=AtlasSceneryView.At(plan,world.profile,data,world.Field,c);
                if(accent!=AtlasAccent.RidgeStone&&accent!=AtlasAccent.RiverGravel)continue;
                sources.Add(new Source{kind="stones",key=accent.ToString(),id=plan.worldId+"/scenery-stones-"+cell.CellId,
                    position=cell.MapLocalCenter,revealed=!world.profile.discoveryFog||cell.Explored});
            }
            snapshot=new AtlasEventCandidateSnapshot{worldId=plan.worldId,areaId=area.AreaId,requested=point,radiusCells=radius,
                decisions=rules.rules.Select(rule=>{
                    var hits=sources.Where(s=>rule.sourceKind!="unavailable"&&s.kind==rule.sourceKind&&
                        (string.IsNullOrEmpty(rule.sourceKey)||s.key==rule.sourceKey)).OrderBy(s=>s.id,StringComparer.Ordinal).Select(s=>new AtlasEventEvidence{
                            storyId=rule.storyId,placeId=s.id,sourceKind=s.kind,sourceKey=s.key,position=s.position,
                            knowledge=confirmedPlaceIds!=null&&confirmedPlaceIds.Contains(s.id)?"ConfirmedPlace":s.reported?"KnownRoute":s.revealed?"RevealedArea":"Unrevealed",
                            loadedStory=loadedStoryIds!=null&&loadedStoryIds.Contains(rule.storyId),requiresRevisedStory=rule.requiresRevisedStory}).ToArray();
                    return new AtlasEventDecision{storyId=rule.storyId,evidence=hits,status=rule.sourceKind=="unavailable"?"UnsupportedMapFact":
                        hits.Length==0?"NoLocalEvidence":rule.requiresRevisedStory?"NeedsStoryRevision":
                        loadedStoryIds==null?"ContentNotChecked":!loadedStoryIds.Contains(rule.storyId)?"StoryNotLoaded":"GeographyEligible"};
                }).ToArray()};
            return true;
        }
        sealed class Source{public string kind,key,id;public Vector3 position;public bool revealed,reported;}
    }
}
