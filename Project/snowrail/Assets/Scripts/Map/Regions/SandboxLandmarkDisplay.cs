using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.Map.Regions {
 // Exact place groups use the same registry as the paper map. Natural terrain stays in the window.
 internal sealed class SandboxLandmarkDisplay:IDisposable {
  sealed class Group {
   public string id;public Renderer[] renderers;public bool[] previous;public bool hidden;
   public bool preserveOutline,mapped;public Bounds bounds;public int lastSettled=-1;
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
  readonly HashSet<string> shelters=new HashSet<string>(StringComparer.Ordinal);
  readonly Plane[] planes=new Plane[6];
  readonly List<Group> outlines=new List<Group>();
  static readonly int outlineOpacity=Shader.PropertyToID("_ShelterOpacity");
  static readonly int outlineBase=Shader.PropertyToID("_ShelterBase");
  public SandboxLandmarkDisplay(RegionAtlasWorld world){
   this.world=world;
   // These variants are single authored structures. A site holder may batch an entire settlement.
   foreach(var t in world.Plan.traces)if(t.ruleId=="rail-shelter")shelters.Add(t.id);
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
    AtlasNetworkRemains.BuildBuriedTips(world.Plan,world.profile,region.index,world.Field,root.transform);
    var groups=new List<Group>();resident.Add(region.index,groups);
    // Current generators use [id]. Older cached special landmarks had several direct unnamed holders.
    foreach(Transform child in root.transform){string name=child.name;int begin=name.LastIndexOf('[');
     string local=begin>=0&&name.EndsWith("]",StringComparison.Ordinal)?name.Substring(begin+1,name.Length-begin-2):LegacyPlace(region.index,child);
     if(local==null)continue;
     string id=world.Plan.worldId+"/"+local;if(!chart.HasPlace(id))continue;
     var renderers=child.GetComponentsInChildren<Renderer>(true);
     var group=new Group{id=id,renderers=renderers,previous=new bool[renderers.Length],preserveOutline=shelters.Contains(local)&&renderers.Length>0};
     if(group.preserveOutline){group.bounds=renderers[0].bounds;foreach(var part in renderers)group.bounds.Encapsulate(part.bounds);}
     groups.Add(group);
    }
   }
   outlines.Clear();
   foreach(var groups in resident.Values)foreach(var group in groups){
    group.Hide(!chart.KnowsPlace(group.id));if(!group.hidden&&group.preserveOutline)outlines.Add(group);
   }
   visual=world.VisualRevision;markers=chart.MarkerRevision;
  }
  public bool DrawOutlines(Camera camera,SandboxChartData chart,Material material,CommandBuffer cmd,int mask,int width,int height,float baseFade){
   bool started=false,hasPlanes=false;
   foreach(var group in outlines){
    if(group.mapped)continue;
    byte opacity=chart.ObservedPlaceOpacity(group.id);if(opacity==0)continue;
    if(!hasPlanes){GeometryUtility.CalculateFrustumPlanes(camera,planes);hasPlanes=true;}
    if(!GeometryUtility.TestPlanesAABB(planes,group.bounds))continue;
    if(group.lastSettled!=chart.SettledCellCount){
     group.lastSettled=chart.SettledCellCount;group.mapped=chart.FullyMapped(group.bounds);
     if(group.mapped)continue;
    }
    foreach(var r in group.renderers){
     if(!(r is MeshRenderer)||!r.enabled||r.forceRenderingOff||!r.gameObject.activeInHierarchy||
       (camera.cullingMask&(1<<r.gameObject.layer))==0||!GeometryUtility.TestPlanesAABB(planes,r.bounds))continue;
     var surface=r.sharedMaterial;
     // The authored shelter meshes each have one solid material; leave glass/cutouts to normal visibility.
     if(!surface||surface.GetTag("RenderType",false)!="Opaque"||surface.renderQueue>2450)continue;
     if(!started){
      cmd.GetTemporaryRT(mask,width,height,0,FilterMode.Point,RenderTextureFormat.R8,RenderTextureReadWrite.Linear);
      cmd.SetRenderTarget(mask);cmd.SetViewport(new Rect(0,0,width,height));cmd.ClearRenderTarget(false,true,Color.clear);started=true;
     }
     cmd.SetGlobalFloat(outlineOpacity,opacity/255f);
     cmd.SetGlobalVector(outlineBase,new Vector4(group.bounds.min.y,baseFade,0,0));cmd.DrawRenderer(r,material,0,1);
    }
   }
   return started;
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
