using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;
namespace Snowrail.Map.Regions {
 internal sealed class SandboxNightLights:IDisposable {
  static readonly ProfilerMarker tickMarker=new ProfilerMarker("Snowrail.NightLights.Tick");
  readonly SandboxAtmosphere owner;readonly Material glow,frameMaterial,snowMaterial;readonly Transform root;
  readonly List<(Vector3 pos,GameObject group)> points=new List<(Vector3,GameObject)>();readonly List<Light> pool=new List<Light>();
  readonly List<(string id,GameObject group)> windows=new List<(string,GameObject)>();
  readonly List<(int region,int col,int row,GameObject group)> roadLamps=new List<(int,int,int,GameObject)>();
  readonly Dictionary<int,GameObject> regionLights=new Dictionary<int,GameObject>();float next;
  public SandboxNightLights(SandboxAtmosphere owner){this.owner=owner;root=new GameObject("有人居住与养护路段夜灯").transform;root.SetParent(owner.transform);
   glow=new Material(owner.profile.lampShader);frameMaterial=new Material(owner.Journey.world.profile.landscape.railSteel);snowMaterial=new Material(owner.Journey.world.profile.landscape.snow);
   for(int i=0;i<owner.profile.nearbyPointLights;i++){var l=new GameObject("近处灯光 "+i).AddComponent<Light>();l.transform.SetParent(root);l.type=LightType.Point;l.range=4;l.shadows=LightShadows.None;pool.Add(l);}
  }
  bool Inhabited(AtlasSite s)=>!SandboxOpeningLayout.Contains(owner.Journey.world.Plan.opening,s.id)&&(s.inhabitedHousehold||s.scale=="City"||s.scale=="Town"||s.scale=="Village");
  void Build(int index){
   var world=owner.Journey.world;var plan=world.Plan;var cfg=owner.profile;
   var group=new GameObject("夜灯 "+index);group.transform.SetParent(root);regionLights[index]=group;
   var bulbs=new AtlasMesh();var poles=new AtlasMesh();var caps=new AtlasMesh();GameObject source=group;
   void Lamp(Vector3 p){
    points.Add((p,source));var lens=cfg.lampLensSize;bulbs.Box(p,lens,Quaternion.identity);
    float rim=Mathf.Min(lens.x,lens.z)*.15f,top=lens.y*.5f+rim*.5f;
    var hood=new Vector3(lens.x+cfg.lampHoodOverhang*2,rim,lens.z+cfg.lampHoodOverhang*2);
    poles.Box(p+Vector3.up*top,hood,Quaternion.identity);
    poles.Box(p-Vector3.up*top,new Vector3(lens.x+rim*2,rim,lens.z+rim*2),Quaternion.identity);
    for(int i=0;i<4;i++)poles.Box(p+new Vector3(((i&1)==0?-1:1)*(lens.x+rim)*.5f,0,((i&2)==0?-1:1)*(lens.z+rim)*.5f),new Vector3(rim,lens.y+rim,rim),Quaternion.identity);
    float stem=cfg.lampHeight-top;poles.Box(p-Vector3.up*(top+stem*.5f),new Vector3(.08f,stem,.08f),Quaternion.identity);
    caps.Box(p+Vector3.up*(top+rim),new Vector3(hood.x*.94f,rim,hood.z*.94f),Quaternion.identity);
   }
   void Finish(){bulbs.Build("暖窗与灯芯",source.transform,glow);poles.Build("养护灯杆与框罩",source.transform,frameMaterial);caps.Build("灯罩覆雪",source.transform,snowMaterial);}
   void ResetMeshes(){bulbs=new AtlasMesh();poles=new AtlasMesh();caps=new AtlasMesh();}
   foreach(var s in plan.sites)if(s.regionIndex==index&&Inhabited(s)){
    source=new GameObject("聚落灯火 ["+s.id+"]");source.transform.SetParent(group.transform,false);source.SetActive(false);windows.Add((plan.worldId+"/"+s.id,source));
    foreach(var m in world.profile.Modules(s)){
     var prefab=world.profile.supplyArt.Resolve(plan,s,m.prefab);
     var matrix=Matrix4x4.TRS(s.position+m.offset,Quaternion.Euler(0,m.yaw,0),Vector3.one*m.scale);
     var shape=cfg.windowShapes.FirstOrDefault(w=>w.prefab==prefab);if(shape==null)continue;
     for(int t=0;t<shape.triangles.Length;t+=3)bulbs.Triangle(matrix.MultiplyPoint3x4(shape.triangles[t]),matrix.MultiplyPoint3x4(shape.triangles[t+1]),matrix.MultiplyPoint3x4(shape.triangles[t+2]));
     foreach(var light in shape.lights)points.Add((matrix.MultiplyPoint3x4(light),source));
    }
    Lamp(s.railPosition+Vector3.right*1.4f+Vector3.up*cfg.lampHeight);
    Finish();ResetMeshes();
   }
   foreach(var edge in plan.railNetwork.edges){if(Array.IndexOf(cfg.maintainedEdgeIds,edge.id)<0)continue;
    float length=RegionAtlasPlan.Length(edge.points);
    for(float at=cfg.lampSpacing*.5f;at<length;at+=cfg.lampSpacing){var rail=AtlasRailGeometry.At(edge.points,at);if(!plan.Coordinates(rail,out int ri,out _,out _)||ri!=index||plan.InRailGap(rail))continue;
     if(!plan.sites.Any(s=>Inhabited(s)&&Vector3.Distance(s.railPosition,rail)<=cfg.maintainedApproachLength))continue;
     var direction=AtlasRailGeometry.At(edge.points,Mathf.Min(at+1,length))-rail;var p=rail+Vector3.Cross(Vector3.up,direction.normalized)*1.7f;
     if(!plan.Coordinates(p,out ri,out int col,out int row)||ri!=index)continue;var cell=world.LoadFacts(index).cells[row*plan.cellColumns+col];if(cell.water||cell.tree)continue;p.y=cell.groundHeight+cfg.lampHeight;
     // A distant lit approach must not disclose an unseen settlement. Gate each pole and bulb
     // by its own observed cell, independently of building confirmations and route reports.
     source=new GameObject("养护路灯 ["+edge.id+":"+col+":"+row+"]");source.transform.SetParent(group.transform,false);source.SetActive(false);
     roadLamps.Add((ri,col,row,source));Lamp(p);Finish();ResetMeshes();
    }
   }
  }
  public void Tick(float night,SandboxChartData chart){
   using var sample=tickMarker.Auto();
   var world=owner.Journey.world;
   if(Time.unscaledTime>=next){next=Time.unscaledTime+.5f;
    foreach(var r in world.Plan.regions){bool ready=world.ReadyAt(world.Plan.CellPosition(r.index,1,1,0));if(ready&&!regionLights.ContainsKey(r.index))Build(r.index);if(regionLights.TryGetValue(r.index,out var go))go.SetActive(ready);}
   }
   foreach(var window in windows){bool shown=chart!=null&&chart.KnowsPlace(window.id);if(window.group.activeSelf!=shown)window.group.SetActive(shown);}
   foreach(var lamp in roadLamps){bool shown=world.IsKnown(lamp.region,lamp.col,lamp.row);if(lamp.group.activeSelf!=shown)lamp.group.SetActive(shown);}
   glow.SetColor("_BaseColor",Color.Lerp(new Color(.10f,.09f,.075f),owner.profile.lampColor*owner.profile.lampGlowIntensity,night));
   if(night<=.1f){foreach(var light in pool)if(light.enabled)light.enabled=false;return;}
   var near=points.Where(p=>p.group.activeInHierarchy&&Vector3.Distance(p.pos,owner.Center)<owner.VisibilityRadius+4&&world.ReadyAt(p.pos)).OrderBy(p=>(p.pos-owner.Center).sqrMagnitude).Take(pool.Count).ToArray();
   for(int i=0;i<pool.Count;i++){pool[i].enabled=i<near.Length;if(i>=near.Length)continue;pool[i].transform.position=near[i].pos;pool[i].color=owner.profile.lampColor;pool[i].intensity=night*.65f;}
  }
  public void Dispose(){Release(glow);Release(frameMaterial);Release(snowMaterial);if(root)Release(root.gameObject);}
  static void Release(UnityEngine.Object value){if(!value)return;if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
 }
}
