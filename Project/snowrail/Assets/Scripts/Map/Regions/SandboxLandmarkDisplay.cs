using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // Exact place groups use the same registry as the paper map. Natural terrain stays in the window.
 internal sealed class SandboxLandmarkDisplay:IDisposable {
  sealed class Group {
   public string id;public Renderer[] renderers;public bool[] previous;public bool hidden;
   public void Hide(bool value){if(value==hidden)return;
    for(int i=0;i<renderers.Length;i++)if(renderers[i]){
     if(value)previous[i]=renderers[i].forceRenderingOff;
     renderers[i].forceRenderingOff=value||previous[i];
    }hidden=value;
   }
  }
  readonly RegionAtlasWorld world;
  readonly Dictionary<int,GameObject> roots=new Dictionary<int,GameObject>();
  readonly Dictionary<int,List<Group>> resident=new Dictionary<int,List<Group>>();int visual=-1,markers=-1;
  public SandboxLandmarkDisplay(RegionAtlasWorld world){
   this.world=world;
  }
  public void Update(SandboxChartData chart){
   if(visual==world.VisualRevision&&markers==chart.MarkerRevision)return;
   if(visual!=world.VisualRevision)foreach(var region in world.Plan.regions){
    if(!world.TryVisual(region.index,out var root)||!root){
     if(resident.TryGetValue(region.index,out var removed)){foreach(var group in removed)group.Hide(false);resident.Remove(region.index);roots.Remove(region.index);}continue;
    }
    if(roots.TryGetValue(region.index,out var previousRoot)&&previousRoot==root)continue;
    if(resident.TryGetValue(region.index,out var replaced))foreach(var group in replaced)group.Hide(false);
    resident.Remove(region.index);roots[region.index]=root;
    var groups=new List<Group>();resident.Add(region.index,groups);
    // Current generators use [id]. Older cached special landmarks had several direct unnamed holders.
    foreach(Transform child in root.transform){string name=child.name;int begin=name.LastIndexOf('[');
     string local=begin>=0&&name.EndsWith("]",StringComparison.Ordinal)?name.Substring(begin+1,name.Length-begin-2):LegacyPlace(region.index,child);
     if(local==null)continue;
     string id=world.Plan.worldId+"/"+local;if(!chart.HasPlace(id))continue;
     var renderers=child.GetComponentsInChildren<Renderer>(true);
     groups.Add(new Group{id=id,renderers=renderers,previous=new bool[renderers.Length]});
    }
   }
   foreach(var groups in resident.Values)foreach(var group in groups)group.Hide(!chart.KnowsPlace(group.id));
   visual=world.VisualRevision;markers=chart.MarkerRevision;
  }
  string LegacyPlace(int region,Transform holder){
   string name=holder.name;
   if(name=="旧发射井 · 错盖与倒架"||name=="旧军事井口与断墙"||name=="开裂井盖与破铁丝网"||name=="军用残迹积雪"){
    // Legacy unnamed meshes are only unambiguous with one crater in the region; never guess a nearest ID.
    string id=null;foreach(var place in world.Plan.impacts)if(place.regionIndex==region){if(id!=null)return null;id=place.id;}return id;
   }
   if(name.StartsWith("大温泉 · 泉气 ",StringComparison.Ordinal)){
    var particles=holder.GetComponent<ParticleSystem>();if(!particles)return null;
    foreach(var place in world.Plan.springs)if(place.regionIndex==region){
     var outlets=AtlasSpringView.Outlets(world.Plan,world.profile.spring,place);
     for(int i=0;i<outlets.Length;i++)if(particles.randomSeed==(uint)(place.sourceCell+1+i)&&
      (holder.position-outlets[i]).sqrMagnitude<.0001f)return place.id;
    }
   }
   return null;
  }
  public void Dispose(){foreach(var groups in resident.Values)foreach(var group in groups)group.Hide(false);resident.Clear();roots.Clear();}
 }
}
