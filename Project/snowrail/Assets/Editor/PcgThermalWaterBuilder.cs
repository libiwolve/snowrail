using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class PcgThermalWaterBuilder {
  public const string Name="温泉活水与热汽";
  [Serializable]sealed class Receipt{public int[] waterCells,plumeCells;public string note;}
  public static void Build(Transform parent,PcgThermalShoreProfile shore,MapProtectedSurface surface,PcgThermalShoreBuilder.Vent[] vents,string folder){
   var style=shore.warmWater;style.Validate();var map=surface.Map;
   float Distance(float x,float z)=>Mathf.Sqrt(vents.Min(v=>(v.position.x-x)*(v.position.x-x)+(v.position.z-z)*(v.position.z-z)));
   var cells=map.Cells.Where(c=>c.HasWater&&Distance(c.X,c.Z)<style.reach).OrderBy(c=>c.Index).ToArray();
   if(cells.Length==0)throw new InvalidOperationException("泉口附近没有现有水面，不能凭空生成温泉湖。");
   var root=new GameObject(Name);root.transform.SetParent(parent,false);var mesh=new JourneyArtGeometry.Builder();
   foreach(var cell in cells)for(int k=0;k<6;k++){
    var f=surface.Face(cell.Index,k);var color=Color.white;
    color.a=Mathf.SmoothStep(0,1,Mathf.Clamp01((style.reach-Distance(cell.X,cell.Z))/4));
    mesh.Triangle(f.a+Vector3.up*.018f,f.b+Vector3.up*.018f,f.c+Vector3.up*.018f,color);
   }
   var water=mesh.Mesh("ThermalWaterSurface");
   water.colors=water.vertices.Select(v=>new Color(1,1,1,Mathf.SmoothStep(0,1,Mathf.Clamp01((style.reach-Distance(v.x,v.z))/6)))).ToArray();
   AssetDatabase.CreateAsset(water,folder+"/WarmWater.asset");
   root.AddComponent<MeshFilter>().sharedMesh=water;root.AddComponent<MeshRenderer>().sharedMaterial=style.waterMaterial;
   var chosen=new List<int>();var vapor=Object.Instantiate(shore);
   try{
    vapor.steam=style.steam;vapor.opacity=style.opacity;vapor.steamDrift=style.drift;vapor.steamVerticalScale=.9f;
    foreach(var cell in cells.Where(c=>Distance(c.X,c.Z)<style.reach*.72f).OrderBy(c=>Distance(c.X,c.Z)).ThenBy(c=>c.Index)){
     if(chosen.Any(i=>Vector2.Distance(new Vector2(map.Cells[i].X,map.Cells[i].Z),new Vector2(cell.X,cell.Z))<style.plumeSpacing))continue;
     chosen.Add(cell.Index);PcgThermalShoreBuilder.Spawn(root.transform,new PcgThermalShoreBuilder.Vent{cell=cell.Index,position=surface.Centre(cell.Index)},vapor);
     root.transform.GetChild(root.transform.childCount-1).name="水面热汽 "+cell.Index;
     ApplyPlume(root.transform.GetChild(root.transform.childCount-1).GetComponent<ParticleSystem>(),cell.Index,style);
     if(chosen.Count==style.maximumPlumes)break;
    }
   }finally{Object.DestroyImmediate(vapor);}
   File.WriteAllText(folder+"/warm-water.json",JsonUtility.ToJson(new Receipt{waterCells=cells.Select(c=>c.Index).ToArray(),plumeCells=chosen.ToArray(),note="Visual warm-water surface on existing water cells near established geothermal vents; no new hydrology or traversability."},true));
  }
  internal static void ApplyPlume(ParticleSystem ps,int cell,PcgThermalWaterProfile style){
   var random=new System.Random(cell);float v=style.plumeVariation;
   float Factor()=>1+((float)random.NextDouble()*2-1)*v;
   float size=style.steam.steamSize*Factor(),speed=style.steam.steamRise*Factor(),rate=style.steam.steamRate*Factor();
   var main=ps.main;main.startSize3D=true;main.startSizeX=new ParticleSystem.MinMaxCurve(size*.52f,size);
   main.startSizeY=new ParticleSystem.MinMaxCurve(size*.45f,size*.87f);main.startSizeZ=main.startSizeX;
   main.startSpeed=new ParticleSystem.MinMaxCurve(speed*.65f,speed);
   main.startRotation=new ParticleSystem.MinMaxCurve(-.35f,.35f);
   var emission=ps.emission;emission.rateOverTime=rate;
   var shape=ps.shape;shape.radius=style.steam.steamRadius*Factor();
   var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
   velocity.x=style.drift.x*Factor();velocity.y=0;velocity.z=style.drift.y*Factor();
  }
 }
}
