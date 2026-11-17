using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace Snowrail.Map.Regions {
 internal sealed class SandboxNightLights:IDisposable {
  readonly SandboxAtmosphere owner;readonly Material glow,wood;readonly Transform root;
  readonly List<(Vector3 pos,GameObject group)> points=new List<(Vector3,GameObject)>();readonly List<Light> pool=new List<Light>();
  readonly List<(string id,GameObject group)> windows=new List<(string,GameObject)>();
  readonly Dictionary<int,GameObject> regionLights=new Dictionary<int,GameObject>();float next;
  public SandboxNightLights(SandboxAtmosphere owner){this.owner=owner;root=new GameObject("有人居住与养护路段夜灯").transform;root.SetParent(owner.transform);
   glow=new Material(owner.profile.lampShader);wood=new Material(owner.Journey.world.profile.landscape.timber);
   for(int i=0;i<owner.profile.nearbyPointLights;i++){var l=new GameObject("近处灯光 "+i).AddComponent<Light>();l.transform.SetParent(root);l.type=LightType.Point;l.range=4;l.shadows=LightShadows.None;pool.Add(l);}
  }
  static bool Inhabited(AtlasSite s)=>s.inhabitedHousehold||s.scale=="City"||s.scale=="Town"||s.scale=="Village";
  void Build(int index){
   var world=owner.Journey.world;var plan=world.Plan;var cfg=owner.profile;
   var group=new GameObject("夜灯 "+index);group.transform.SetParent(root);regionLights[index]=group;
   var bulbs=new AtlasMesh();var poles=new AtlasMesh();GameObject source=group;
   void Lamp(Vector3 p,bool street){points.Add((p,source));bulbs.Box(p,new Vector3(.16f,.22f,.16f),Quaternion.identity);if(street)poles.Box(p-Vector3.up*1.1f,new Vector3(.08f,2.2f,.08f),Quaternion.identity);}
   void Finish(){bulbs.Build("暖窗与灯芯",source.transform,glow);poles.Build("养护灯杆",source.transform,wood);}
   foreach(var s in plan.sites)if(s.regionIndex==index&&Inhabited(s)){
    source=new GameObject("聚落灯火 ["+s.id+"]");source.transform.SetParent(group.transform,false);source.SetActive(false);windows.Add((plan.worldId+"/"+s.id,source));
    foreach(var m in world.profile.Modules(s)){
     var prefab=world.profile.supplyArt.Resolve(plan,s,m.prefab);
     var matrix=Matrix4x4.TRS(s.position+m.offset,Quaternion.Euler(0,m.yaw,0),Vector3.one*m.scale);
     var shape=cfg.windowShapes.FirstOrDefault(w=>w.prefab==prefab);if(shape==null)continue;
     for(int t=0;t<shape.triangles.Length;t+=3)bulbs.Triangle(matrix.MultiplyPoint3x4(shape.triangles[t]),matrix.MultiplyPoint3x4(shape.triangles[t+1]),matrix.MultiplyPoint3x4(shape.triangles[t+2]));
     foreach(var light in shape.lights)points.Add((matrix.MultiplyPoint3x4(light),source));
    }
    Lamp(s.railPosition+Vector3.right*1.4f+Vector3.up*2.2f,true);
    Finish();bulbs=new AtlasMesh();poles=new AtlasMesh();
   }
   source=group;
   foreach(var edge in plan.railNetwork.edges){if(Array.IndexOf(cfg.maintainedEdgeIds,edge.id)<0)continue;
    float length=RegionAtlasPlan.Length(edge.points);
    for(float at=cfg.lampSpacing*.5f;at<length;at+=cfg.lampSpacing){var rail=AtlasRailGeometry.At(edge.points,at);if(!plan.Coordinates(rail,out int ri,out _,out _)||ri!=index||plan.InRailGap(rail))continue;
     if(!plan.sites.Any(s=>Inhabited(s)&&Vector3.Distance(s.railPosition,rail)<=cfg.maintainedApproachLength))continue;
     var direction=AtlasRailGeometry.At(edge.points,Mathf.Min(at+1,length))-rail;var p=rail+Vector3.Cross(Vector3.up,direction.normalized)*1.7f;
     if(!plan.Coordinates(p,out ri,out int col,out int row)||ri!=index)continue;var cell=world.LoadFacts(index).cells[row*plan.cellColumns+col];if(cell.water||cell.tree)continue;p.y=cell.groundHeight+2.2f;Lamp(p,true);
    }
   }
   Finish();
  }
  public void Tick(float night,SandboxChartData chart){
   var world=owner.Journey.world;
   if(Time.unscaledTime>=next){next=Time.unscaledTime+.5f;
    foreach(var r in world.Plan.regions){bool ready=world.ReadyAt(world.Plan.CellPosition(r.index,1,1,0));if(ready&&!regionLights.ContainsKey(r.index))Build(r.index);if(regionLights.TryGetValue(r.index,out var go))go.SetActive(ready);}
   }
   foreach(var window in windows){bool shown=chart!=null&&chart.KnowsPlace(window.id);if(window.group.activeSelf!=shown)window.group.SetActive(shown);}
   glow.SetColor("_BaseColor",Color.Lerp(new Color(.10f,.09f,.075f),owner.profile.lampColor*1.6f,night));
   if(night<=.1f){foreach(var light in pool)if(light.enabled)light.enabled=false;return;}
   var near=points.Where(p=>p.group.activeInHierarchy&&Vector3.Distance(p.pos,owner.Center)<owner.VisibilityRadius+4&&world.ReadyAt(p.pos)).OrderBy(p=>(p.pos-owner.Center).sqrMagnitude).Take(pool.Count).ToArray();
   for(int i=0;i<pool.Count;i++){pool[i].enabled=i<near.Length;if(i>=near.Length)continue;pool[i].transform.position=near[i].pos;pool[i].color=owner.profile.lampColor;pool[i].intensity=night*.65f;}
  }
  public void Dispose(){UnityEngine.Object.Destroy(glow);UnityEngine.Object.Destroy(wood);if(root)UnityEngine.Object.Destroy(root.gameObject);}
 }
}
