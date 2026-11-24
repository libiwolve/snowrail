using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // Read existing occupied cells for building discovery, without constructing an exploration visit.
 // Full event queries (including rocks and route hazards) retain their existing path.
 public sealed class AtlasLiveDiscoveryQuery {
  sealed class Place {public string id,kind,key;public Vector3 position;}
  readonly RegionAtlasWorld world;
  readonly Dictionary<string,Place> places=new Dictionary<string,Place>(StringComparer.Ordinal);
  readonly Dictionary<string,bool> occupied=new Dictionary<string,bool>(StringComparer.Ordinal);
  static readonly HashSet<string> supported=new HashSet<string>{"trace","household","spring","impact","report"};
  public AtlasLiveDiscoveryQuery(RegionAtlasWorld world){
   if(!world)throw new ArgumentNullException(nameof(world));
   this.world=world;world.Initialize();var plan=world.Plan;
   foreach(var s in plan.sites)if(s.inhabitedHousehold)Add(s.id,"household","",s.position);
   foreach(var s in plan.traces)Add(s.id,"trace",s.ruleId,s.position);
   foreach(var s in plan.springs??Array.Empty<AtlasSpring>())Add(s.id,"spring","",s.position);
   foreach(var s in plan.impacts??Array.Empty<AtlasImpact>())Add(s.id,"impact","",s.position);
   foreach(var s in plan.reports??Array.Empty<AtlasReport>())Add(s.id,"report","",s.position);
  }
  void Add(string id,string kind,string key,Vector3 position)=>places.Add(id,new Place{id=id,kind=kind,key=key,position=position});
  public bool TryRead(Vector3 point,int radius,AtlasEventRules rules,ISet<string> kinds,ISet<string> confirmed,
   ISet<string> loaded,out AtlasEventEvidence[] evidence,out string error){
   evidence=null;error=null;
   if(rules==null){error="RulesUnavailable";return false;}
   if(kinds==null)throw new ArgumentNullException(nameof(kinds));
   if(kinds.Any(k=>!supported.Contains(k))){
    if(!AtlasEventCandidates.TryRead(world,point,radius,rules,confirmed,loaded,out var full,out error,true))return false;
    evidence=full.decisions.SelectMany(d=>d.evidence).Where(e=>kinds.Contains(e.sourceKind)).ToArray();return true;
   }
   rules.Validate();var plan=world.Plan;
   if(!RegionAtlasExploration.TryLocate(plan,point,radius,out int region,out int col,out int row,out error))return false;
   int width=plan.cellColumns*plan.regionColumns,height=plan.cellRows*plan.regionRows;
   int gr=plan.regions[region].z*plan.cellRows+row,gc=plan.regions[region].x*plan.cellColumns+col;
   int q=gc-(gr-(gr&1))/2;occupied.Clear();
   bool unrestricted=!world.Memory.localizedKnowledge&&!world.profile.discoveryFog;
   for(int dr=-radius;dr<=radius;dr++)for(int dq=Mathf.Max(-radius,-dr-radius);dq<=Mathf.Min(radius,-dr+radius);dq++){
    int z=gr+dr,x=q+dq+(z-(z&1))/2;if(x<0||z<0||x>=width||z>=height)continue;
    int ri=z/plan.cellRows*plan.regionColumns+x/plan.cellColumns,c=x%plan.cellColumns,r=z%plan.cellRows;
    if(!world.TryResidentCell(ri,c,r,out var cell)){error=RegionAtlasExploration.FactsPending;return false;}
    var id=RegionAtlasExploration.OccupiedPlace(cell);
    if(id==null||!places.TryGetValue(id,out var place)||!kinds.Contains(place.kind))continue;
    occupied.TryGetValue(id,out bool seen);occupied[id]=seen||unrestricted||world.IsKnown(ri,c,r);
   }
   var result=new List<AtlasEventEvidence>();
   foreach(var rule in rules.rules){
    if(!kinds.Contains(rule.sourceKind))continue;
    foreach(var pair in occupied.OrderBy(p=>p.Key,StringComparer.Ordinal)){
     var place=places[pair.Key];if(place.kind!=rule.sourceKind||!string.IsNullOrEmpty(rule.sourceKey)&&rule.sourceKey!=place.key)continue;
     string id=plan.worldId+"/"+place.id;
     result.Add(new AtlasEventEvidence{storyId=rule.storyId,placeId=id,sourceKind=place.kind,sourceKey=place.key,position=place.position,
      knowledge=confirmed!=null&&confirmed.Contains(id)?"ConfirmedPlace":pair.Value?"RevealedArea":"Unrevealed",
      loadedStory=loaded!=null&&loaded.Contains(rule.storyId),requiresRevisedStory=rule.requiresRevisedStory});
    }
   }
   evidence=result.ToArray();return true;
  }
 }
}
