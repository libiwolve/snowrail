using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools {
 public static class PcgThermalShoreBuilder {
  [Serializable] public sealed class Vent { public int cell;public Vector3 position;public float geo;public int waterDistance;}
  public static Vent[] Plan(PcgWorldPresentation p,MapData map,MapProtectedSurface surface){
   var style=p.thermalShore;if(!style)throw new InvalidOperationException("缺泉岸配置");style.Validate();
   if(style.terrainRevision!=p.world.mapSource.Revision||!ReferenceEquals(surface.Map,map))throw new InvalidOperationException("泉岸与地图版本不同");
   bool Eligible(MapCell c)=>!c.HasWater&&!c.IsLake&&c.Geo>=style.minimumGeo&&c.WaterDist<=style.maximumWaterDistance&&
       p.world.settings.biome.RuleOf(c.Biome)?.steamPerCell>0;
   var trees=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,p.world.settings.biome,p.vegetation,0,0,map.Cols,map.Rows),p.vegetation)
    .Where(t=>Vector2.Distance(new Vector2(t.position.x,t.position.z),style.regionCentre)<style.regionRadius+20).ToArray();
   var chosen=new List<Vent>();int candidates=0,occupied=0,canopy=0,edge=0,relief=0;
   foreach(var c in map.Cells.Where(Eligible).Where(c=>Vector2.Distance(new Vector2(c.X,c.Z),style.regionCentre)<=style.regionRadius)
    .OrderByDescending(c=>c.Geo).ThenBy(c=>c.Index)){
    candidates++;
    if(chosen.Any(a=>Vector2.Distance(new Vector2(c.X,c.Z),new Vector2(a.position.x,a.position.z))<style.minimumSpacing))continue;
    if(map.Placement.Blocks(c.X,c.Z,false,style.depositRadius)){occupied++;continue;}
    if(trees.Any(t=>{
     var b=p.vegetation.Model(t).bounds;float radius=new Vector2(Mathf.Abs(b.center.x)+b.extents.x,Mathf.Abs(b.center.z)+b.extents.z).magnitude*t.height/p.vegetation.referenceHeight;
     return Vector2.Distance(new Vector2(c.X,c.Z),new Vector2(t.position.x,t.position.z))<style.depositRadius+radius;
    })){canopy++;continue;}
    bool valid=true;float min=float.PositiveInfinity,max=float.NegativeInfinity;
    for(int i=0;i<12;i++){
     float angle=i*Mathf.PI/6;float x=c.X+Mathf.Cos(angle)*style.depositRadius,z=c.Z+Mathf.Sin(angle)*style.depositRadius;
     var cell=PcgWorldTerrainGeometry.SampleCell(map,x,z);
     if(!Eligible(cell)||map.Placement.Blocks(x,z,false,0)||!surface.TrySample(x,z,out float h)){valid=false;break;}
     min=Mathf.Min(min,h);max=Mathf.Max(max,h);
    }
    if(!valid){edge++;continue;}
    if(max-min>.25f||!surface.TrySample(c.X,c.Z,out float y)){relief++;continue;}
    chosen.Add(new Vent{cell=c.Index,position=new Vector3(c.X,y,c.Z),geo=c.Geo,waterDistance=c.WaterDist});
    if(chosen.Count==style.maximumVents)break;
   }
   Debug.Log($"Thermal shore: candidates={candidates}; occupied={occupied}; canopy={canopy}; shore edge={edge}; relief={relief}; selected={chosen.Count}");
   if(chosen.Count==0)throw new InvalidOperationException($"没有符合地热、水距、共享地表与净空的泉岸落点：candidates={candidates}; occupied={occupied}; canopy={canopy}; edge={edge}; relief={relief}");
   return chosen.ToArray();
  }
  public static GameObject BuildInto(Transform parent,PcgWorldPresentation p,MapData map,MapProtectedSurface surface,string folder){
   if(!p.thermalShore||!p.thermalShore.enabled)return null;
   if(Directory.Exists(folder))throw new IOException("保留已有泉岸产物");
   var s=p.thermalShore;var vents=Plan(p,map,surface);
   Directory.CreateDirectory(folder);AssetDatabase.Refresh();
   var root=new GameObject("地热泉岸 · 原水域与统一地表");root.transform.SetParent(parent,false);
   var layer=root.AddComponent<PcgThermalShoreLayer>();layer.profile=s;layer.terrainRevision=s.terrainRevision;layer.ventCells=vents.Select(x=>x.cell).ToArray();
   var b=new JourneyArtGeometry.Builder();
   foreach(var v in vents){
    var random=new System.Random(v.cell);
    float yaw=(float)random.NextDouble()*Mathf.PI*2;
    float scale=.65f+.35f*(float)random.NextDouble();
    float width=.4f+.2f*(float)random.NextDouble();
    Vector3 Point(float radius,float angle,float lift){
     float u=Mathf.Cos(angle)*radius*scale,w=Mathf.Sin(angle)*radius*scale*width;
     float x=v.position.x+u*Mathf.Cos(yaw)-w*Mathf.Sin(yaw),z=v.position.z+u*Mathf.Sin(yaw)+w*Mathf.Cos(yaw);
     if(!surface.TrySample(x,z,out float h))throw new InvalidOperationException("沉积面越界");
     return new Vector3(x,h+lift,z);
    }
    for(int i=0;i<12;i++){
     float a=i*Mathf.PI/6,n=(i+1)*Mathf.PI/6;
     float ra=s.depositRadius*(.82f+.13f*Mathf.Sin(v.cell*.1f+i*1.7f));
     float rn=s.depositRadius*(.82f+.13f*Mathf.Sin(v.cell*.1f+(i+1)*1.7f));
     var inner=Point(ra*.32f,a,.04f);var next=Point(rn*.32f,n,.04f);var outer=Point(ra,a,.025f);var end=Point(rn,n,.025f);
     b.Triangle(v.position+Vector3.up*.035f,next,inner,s.mineral);
     b.Triangle(inner,next,end,s.mineral);b.Triangle(inner,end,outer,s.crust);
    }
    // A short broken fissure, rather than a circular hole that could be read as a new pool.
    Vector3 CrackPoint(float u,float w){return Point(Mathf.Sqrt(u*u+w*w)*s.depositRadius/.7f,Mathf.Atan2(w,u),.055f);}
    var crack=new[]{new Vector2(-.42f,.03f),new Vector2(-.08f,-.05f),new Vector2(.12f,.03f),new Vector2(.4f,-.02f)};
    for(int i=1;i<crack.Length;i++){
     var u=crack[i-1];var w=crack[i];var side=new Vector2(-(w-u).y,(w-u).x).normalized*.025f;
     var a=CrackPoint(u.x+side.x,u.y+side.y);var c=CrackPoint(u.x-side.x,u.y-side.y);
     var d=CrackPoint(w.x+side.x,w.y+side.y);var e=CrackPoint(w.x-side.x,w.y-side.y);
     b.Triangle(a,d,e,s.fissure);b.Triangle(a,e,c,s.fissure);
    }
    Spawn(root.transform,v,s);
   }
   var mesh=b.Mesh("ThermalMineralCrust");AssetDatabase.CreateAsset(mesh,folder+"/MineralCrust.asset");
   root.AddComponent<MeshFilter>().sharedMesh=mesh;root.AddComponent<MeshRenderer>().sharedMaterial=s.groundMaterial;
   File.WriteAllText(folder+"/vent-cells.json",JsonUtility.ToJson(new Vents{items=vents},true));
   if(s.approach){var path=new PcgShoreApproachPlanner(map,surface,p,parent,vents).Plan();PcgShoreFootprints.Build(root.transform,path,surface,s,folder);if(s.shelves)PcgSpringShelfBuilder.Build(root.transform,s,surface,vents,path,folder);}
   if(s.warmWater&&s.warmWater.enabled)PcgThermalWaterBuilder.Build(root.transform,s,surface,vents,folder);
   return root;
  }
  [Serializable]sealed class Vents{public Vent[] items;}
  internal static void Spawn(Transform parent,Vent v,PcgThermalShoreProfile s){
   var go=new GameObject("泉岸气 "+v.cell);go.transform.SetParent(parent,false);go.transform.localPosition=v.position+Vector3.up*s.steam.steamLift;
   go.transform.localRotation=Quaternion.Euler(-90,0,0);
   var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);ps.useAutoRandomSeed=false;ps.randomSeed=(uint)v.cell+1;
   var m=ps.main;m.duration=6;m.loop=true;m.prewarm=true;m.playOnAwake=true;m.simulationSpace=ParticleSystemSimulationSpace.World;
   m.startLifetime=new ParticleSystem.MinMaxCurve(s.steam.steamLife*.8f,s.steam.steamLife);
   m.startSpeed=new ParticleSystem.MinMaxCurve(s.steam.steamRise*.8f,s.steam.steamRise);
   m.startSize=new ParticleSystem.MinMaxCurve(s.steam.steamSize*.65f,s.steam.steamSize);m.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);m.maxParticles=96;
   if(s.steamVerticalScale<.999f){
    m.startSize3D=true;
    m.startSizeX=new ParticleSystem.MinMaxCurve(s.steam.steamSize*.65f,s.steam.steamSize);
    m.startSizeY=new ParticleSystem.MinMaxCurve(s.steam.steamSize*.65f*s.steamVerticalScale,s.steam.steamSize*s.steamVerticalScale);
    m.startSizeZ=m.startSizeX;m.startRotation=new ParticleSystem.MinMaxCurve(-.12f,.12f);
   }
   m.maxParticles=Mathf.Max(96,Mathf.CeilToInt(s.steam.steamLife*s.steam.steamRate)+8);
   if(s.steamDrift.sqrMagnitude>0){var drift=ps.velocityOverLifetime;drift.enabled=true;drift.space=ParticleSystemSimulationSpace.World;drift.x=s.steamDrift.x;drift.y=0;drift.z=s.steamDrift.y;}
   var emission=ps.emission;emission.rateOverTime=s.steam.steamRate;
   var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=s.steam.steamRadius;shape.angle=12;
   var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.35f),new Keyframe(.7f,.85f),new Keyframe(1,1)));
   var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(new Color(.85f,.90f,.91f),0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(s.opacity,.2f),new GradientAlphaKey(s.opacity*.7f,.6f),new GradientAlphaKey(0,1)});
   var col=ps.colorOverLifetime;col.enabled=true;col.color=g;
   var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=s.steam.steamMaterial;renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
  }
 }
}
