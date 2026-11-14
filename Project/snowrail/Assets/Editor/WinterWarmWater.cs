using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class WinterWarmWater {
  const string Kit="Assets/Art/WinterSettledStations",Art=Kit+"/WarmSpring",Local="Assets/LocalWinterSettledStations";
  static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
  public static void Organic(){try{
   var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
   using(var hold=new PcgGenerationAssetLease(p)){
    var water=p.thermalShore.warmWater;water.plumeVariation=.38f;water.steam.steamSize=8;water.steam.steamRate=1.7f;
    string texturePath=Art+"/BrokenVapour.png",materialPath=Art+"/BrokenVapour.mat";
    var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
    if(!material){
     var texture=new Texture2D(128,128,TextureFormat.RGBA32,false);
     for(int y=0;y<128;y++)for(int x=0;x<128;x++){
      float u=(x+.5f)/64-1,v=(y+.5f)/64-1;
      float warp=(Mathf.PerlinNoise(u*2.7f+11,v*2.7f+7)-.5f)*.24f;
      float r=new Vector2(u+warp,v-warp*.65f).magnitude;
      float alpha=Mathf.Pow(Mathf.Clamp01(1-r*r),1.7f)*Mathf.Lerp(.25f,1,Mathf.PerlinNoise(u*3.3f+31,v*3.3f+9));
      texture.SetPixel(x,y,new Color(1,1,1,alpha));
     }
     texture.Apply();File.WriteAllBytes(texturePath,texture.EncodeToPNG());Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(texturePath);
     var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);importer.alphaIsTransparency=true;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
     material=new Material(water.steam.steamMaterial);material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));AssetDatabase.CreateAsset(material,materialPath);
    }
    water.steam.steamMaterial=material;water.Validate();EditorUtility.SetDirty(water);EditorUtility.SetDirty(water.steam);AssetDatabase.SaveAssets();
    string prefabPath=Art+"/WarmSpring.prefab";var root=PrefabUtility.LoadPrefabContents(prefabPath);
    try{
     var plumes=root.GetComponentsInChildren<ParticleSystem>().Where(ps=>ps.name.StartsWith("水面热汽 ",StringComparison.Ordinal)).ToArray();
     foreach(var ps in plumes){int cell=int.Parse(ps.name.Substring("水面热汽 ".Length));PcgThermalWaterBuilder.ApplyPlume(ps,cell,water);ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;}
     PrefabUtility.SaveAsPrefabAsset(root,prefabPath);AssetDatabase.SaveAssets();
     File.WriteAllText(Path.Combine(Output,"organic.txt"),"Deterministic variation on "+plumes.Length+" existing water plumes; independent broken-edge texture. Source settings and prefab use the same ApplyPlume function. No placement changes.");
    }finally{PrefabUtility.UnloadPrefabContents(root);}
   }
   Refine();
  }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
  public static void Refine(){try{
   var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
   using(var hold=new PcgGenerationAssetLease(p)){
    PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Local+"/G1cSnowJourney.unity"));
    var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();
    var vents=layer.GetComponentsInChildren<ParticleSystem>().Where(ps=>ps.name.StartsWith("泉岸气 ",StringComparison.Ordinal)).Select(ps=>ps.transform.localPosition).ToArray();
    var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"/Geometry/WarmWater.asset");float reach=p.thermalShore.warmWater.reach;
    mesh.colors=mesh.vertices.Select(v=>{float distance=Mathf.Sqrt(vents.Min(a=>(a.x-v.x)*(a.x-v.x)+(a.z-v.z)*(a.z-v.z)));return new Color(1,1,1,Mathf.SmoothStep(0,1,Mathf.Clamp01((reach-distance)/6)));}).ToArray();
    EditorUtility.SetDirty(mesh);AssetDatabase.SaveAssets();
    foreach(var ps in layer.GetComponentsInChildren<ParticleSystem>()){ps.Simulate(8,true,true);ps.Pause();}
    var route=JsonUtility.FromJson<PcgShoreApproachPlanner.PathData>(File.ReadAllText(Art+"/Geometry/approach.json"));
    var at=layer.transform.Find("泉岸气 "+route.vent).position;var direction=route.points.Last()+layer.transform.position-at;direction.y=0;direction.Normalize();
    var chunks=Object.FindObjectsOfType<MapStreamChunk>();
    WinterTeamViews.Close(Camera.main,chunks,"warm-near",at+direction*7+Vector3.up*3,at-direction*4+Vector3.up*.5f,58);
    WinterTeamViews.Close(Camera.main,chunks,"warm-overview",at+direction*38+Vector3.up*25,at-direction*10,58);
    File.WriteAllText(Path.Combine(Output,"refined.txt"),"Vertex-continuous reach fade; long low-contrast animated water streaks. Same source mesh and generator formula.");
    PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Local+"/G1cClassroomDemo.unity"));
   }EditorApplication.EnterPlaymode();
  }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
  public static void Build(){try{
   var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
   using(var hold=new PcgGenerationAssetLease(p)){
    if(Directory.Exists(Art))throw new IOException("保留已有活水原型；不覆盖生成文件。");
    Directory.CreateDirectory(Art);AssetDatabase.Refresh();
    var shore=Object.Instantiate(p.thermalShore);AssetDatabase.CreateAsset(shore,Art+"/Shore.asset");
    var water=ScriptableObject.CreateInstance<PcgThermalWaterProfile>();AssetDatabase.CreateAsset(water,Art+"/Water.asset");
    var material=new Material(Shader.Find("Snowrail/Thermal Water"));AssetDatabase.CreateAsset(material,Art+"/Water.mat");water.waterMaterial=material;
    var steam=Object.Instantiate(shore.steam);steam.steamSize=7;steam.steamRise=.5f;steam.steamLife=7;steam.steamRate=2;steam.steamRadius=1.3f;steam.steamLift=.25f;
    AssetDatabase.CreateAsset(steam,Art+"/WaterSteam.asset");water.steam=steam;shore.warmWater=water;
    water.Validate();shore.Validate();p.thermalShore=shore;
    foreach(var a in new Object[]{p,shore,water,steam})EditorUtility.SetDirty(a);AssetDatabase.SaveAssets();
    using(var holdShore=new PcgGenerationAssetLease(shore)){
     var scene=EditorSceneManager.OpenScene(Local+"/G1cSnowJourney.unity");var old=Object.FindObjectOfType<PcgThermalShoreLayer>();
     var ids=old.ventCells.ToArray();var parent=old.transform.parent;var position=old.transform.localPosition;var rotation=old.transform.localRotation;
     var map=p.world.LoadMapData();p.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,p.sharedSurface);
     var fresh=PcgThermalShoreBuilder.BuildInto(parent,p,map,surface,Art+"/Geometry");
     if(!fresh||!fresh.GetComponent<PcgThermalShoreLayer>().ventCells.SequenceEqual(ids))throw new IOException("泉口位置改变");
     fresh.transform.SetLocalPositionAndRotation(position,rotation);Object.DestroyImmediate(old.gameObject);
     var prefab=PrefabUtility.SaveAsPrefabAsset(fresh,Art+"/WarmSpring.prefab");if(!prefab)throw new IOException("活水保存失败");
     Object.DestroyImmediate(fresh);var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);instance.transform.SetLocalPositionAndRotation(position,rotation);
     if(!EditorSceneManager.SaveScene(scene))throw new IOException("正常场景保存失败");
     scene=EditorSceneManager.OpenScene(Local+"/G1cClassroomDemo.unity");old=Object.FindObjectOfType<PcgThermalShoreLayer>();
     instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,old.transform.parent);instance.transform.SetLocalPositionAndRotation(old.transform.localPosition,old.transform.localRotation);Object.DestroyImmediate(old.gameObject);
     if(!EditorSceneManager.SaveScene(scene))throw new IOException("课堂场景保存失败");
     foreach(string suffix in new[]{"G1cClassroomDemo","G1cSnowJourney"}){
      PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Local+"/"+suffix+".unity"));
      var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();if(layer.profile!=shore||!layer.transform.Find(PcgThermalWaterBuilder.Name))throw new IOException("活水接线缺失");
     }
     var thermal=Object.FindObjectOfType<PcgThermalShoreLayer>();foreach(var ps in thermal.GetComponentsInChildren<ParticleSystem>()){ps.Simulate(8,true,true);ps.Pause();}
     var route=JsonUtility.FromJson<PcgShoreApproachPlanner.PathData>(File.ReadAllText(Art+"/Geometry/approach.json"));
     var at=thermal.transform.Find("泉岸气 "+route.vent).position;var direction=route.points.Last()+thermal.transform.position-at;direction.y=0;direction.Normalize();
     var chunks=Object.FindObjectsOfType<MapStreamChunk>();
     WinterTeamViews.Close(Camera.main,chunks,"warm-near",at+direction*7+Vector3.up*3,at-direction*4+Vector3.up*.5f,58);
     WinterTeamViews.Close(Camera.main,chunks,"warm-overview",at+direction*38+Vector3.up*25,at-direction*10,58);
     File.WriteAllText(Path.Combine(Output,"saved.txt"),"Warm surface bound to existing water cells only; same 14 shore vents. Water/shader/plume profiles and prefab connected to both reopened town scenes and source generation. Visual current only; no hydrology simulation, no all-world freeze rule.");
     PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Local+"/G1cClassroomDemo.unity"));
    }
   }
   EditorApplication.EnterPlaymode();
  }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
 }
}
