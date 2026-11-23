using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class WinterLandmarkRecon {
  [Serializable] public sealed class Site {
   public string kind; public int evidenceCell,componentCells; public Vector3 evidencePosition,centre;
   public float extentX,extentZ;public int eligibleDryPatches;
   public Candidate[] candidates;
  }
  [Serializable] public sealed class Candidate {public int cell;public Vector3 point;public float relief,resourceDistance,railDistance;public int treesWithinPad;}
  [Serializable] public sealed class Report {public string revision,scope;public Site[] sites;}
  static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
  public static void CaptureRegions(){
   try{
    EditorSceneManager.OpenScene("Assets/LocalWinterFringe/G1cSnowJourney.unity");
    var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterFringe/Presentation.asset");
    var report=JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(Output,"recon.json")));
    foreach(var site in report.sites){
     var cam=Camera.main;float size=Mathf.Max(site.extentZ*.5f+55,(site.extentX*.5f+55)/(16f/9));
     cam.orthographic=true;cam.orthographicSize=size;cam.farClipPlane=6000;
     cam.transform.SetPositionAndRotation(site.centre+p.world.mapSource.RootOffset+Vector3.up*400,Quaternion.LookRotation(Vector3.down,Vector3.forward));
     WinterTeamViews.Save(cam,site.kind+"-region-wide",1920,1080);
    }
    File.WriteAllText(Path.Combine(Output,"wide-capture.txt"),"Region images include all six candidate sites; same saved scene. Orthographic margin=55.");
    EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(Output,"wide-failure.txt"),e.ToString());EditorApplication.Exit(1);}
  }
  public static void Run(){
   try{
    const string scene="Assets/LocalWinterFringe/G1cSnowJourney.unity";
    string hash=PcgGenerationFingerprint.HashFile(scene);
    var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterFringe/Presentation.asset");
    using(var lease=new PcgGenerationAssetLease(p)){
     EditorSceneManager.OpenScene(scene);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
     var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,p.sharedSurface);
     int coal=map.ResourceIndexOf("coal");if(coal<0)throw new Exception("Missing coal evidence");
     var forest=Object.FindObjectsOfType<MapStreamChunk>().Where(x=>x.forestInstances).ToArray();
     var trees=forest.SelectMany(x=>MapForestFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",x.relativeFile),48L<<20,x.forestInstances.revision).trees).ToArray();
     var cam=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
     Site Make(string kind,int seed,Func<MapCell,bool> eligible){
      if(!eligible(map.Cells[seed]))throw new Exception("Evidence seed no longer qualifies");
      var ids=new HashSet<int>{seed};var q=new Queue<int>();q.Enqueue(seed);
      while(q.Count>0)foreach(int id in map.Cells[q.Dequeue()].Neighbours)if(!ids.Contains(id)&&eligible(map.Cells[id])){ids.Add(id);q.Enqueue(id);}
      var cells=ids.Select(id=>map.Cells[id]).ToArray();float x0=cells.Min(x=>x.X),x1=cells.Max(x=>x.X),z0=cells.Min(x=>x.Z),z1=cells.Max(x=>x.Z);
      var centre=new Vector3((x0+x1)*.5f,cells.Average(x=>x.Height),(z0+z1)*.5f);
      var evidence=map.Cells[seed];var candidates=new List<Candidate>();
      // Small 8m-radius ground patch, never treated as a whole settlement footprint.
      foreach(var cell in map.Cells){
       if(cell.X<x0-45||cell.X>x1+45||cell.Z<z0-45||cell.Z>z1+45||cell.HasWater||cell.IsLake)continue;
       if(map.Placement.Blocks(cell.X,cell.Z,false,8))continue;
       // Leave thermal core unoccupied; hot water and vents are not a residential floor.
       if(p.world.settings.biome.RuleOf(cell.Biome)?.steamPerCell>0)continue;
       float dist=cells.Min(a=>Mathf.Sqrt((a.X-cell.X)*(a.X-cell.X)+(a.Z-cell.Z)*(a.Z-cell.Z)));
       if(dist<4||dist>42)continue;
       var nearby=new List<MapCell>();int row=cell.Index/map.Cols,col=cell.Index%map.Cols;
       for(int r=Math.Max(0,row-7);r<=Math.Min(map.Rows-1,row+7);r++)
       for(int k=Math.Max(0,col-7);k<=Math.Min(map.Cols-1,col+7);k++){
        var a=map.Cells[r*map.Cols+k];if((a.X-cell.X)*(a.X-cell.X)+(a.Z-cell.Z)*(a.Z-cell.Z)<=64)nearby.Add(a);
       }
       var patch=nearby.ToArray();
       if(patch.Length<45||patch.Any(a=>a.HasWater||a.IsLake||map.Layout.IsSettlementCell(a.Index)))continue;
       float low=patch.Min(a=>a.Height),high=patch.Max(a=>a.Height);
       if(high-low>1.0f)continue;
       if(!surface.TrySample(cell.X,cell.Z,out float y))continue;
       int nearTrees=trees.Count(t=>(t.position.x-cell.X)*(t.position.x-cell.X)+(t.position.z-cell.Z)*(t.position.z-cell.Z)<100);
       candidates.Add(new Candidate{cell=cell.Index,point=new Vector3(cell.X,y,cell.Z),relief=high-low,resourceDistance=dist,
           treesWithinPad=nearTrees});
      }
      var selected=new List<Candidate>();
      foreach(var a in candidates.OrderBy(a=>a.relief).ThenBy(a=>a.resourceDistance).ThenBy(a=>a.cell)){
       if(selected.Any(b=>Vector3.Distance(a.point,b.point)<20))continue;selected.Add(a);if(selected.Count==3)break;
      }
      foreach(var a in selected){
       float best=float.PositiveInfinity;var pt=new Vector2(a.point.x,a.point.z);
       foreach(var curve in rail.Curves)for(int i=3;i<curve.p.Length;i+=3){
        var u=new Vector2(curve.p[i-3]-rail.RootOffset.x,curve.p[i-1]-rail.RootOffset.z);
        var v=new Vector2(curve.p[i]-rail.RootOffset.x,curve.p[i+2]-rail.RootOffset.z);var d=v-u;
        best=Mathf.Min(best,Vector2.Distance(pt,u+d*(d.sqrMagnitude<1e-12f?0:Mathf.Clamp01(Vector2.Dot(pt-u,d)/d.sqrMagnitude))));
       }a.railDistance=best;
      }
      var offset=p.world.mapSource.RootOffset;float size=Mathf.Max((z1-z0)*.5f+32,((x1-x0)*.5f+32)/(16f/9));
      cam.orthographic=true;cam.orthographicSize=size;cam.farClipPlane=6000;cam.transform.SetPositionAndRotation(centre+offset+Vector3.up*400,Quaternion.LookRotation(Vector3.down,Vector3.forward));
      WinterTeamViews.Save(cam,kind+"-region",1920,1080);
      File.WriteAllLines(Path.Combine(Output,kind+"-cells.csv"),new[]{"cell,x,z,height,viewportX,viewportY"}.Concat(cells.Select(a=>{
       var v=cam.WorldToViewportPoint(new Vector3(a.X,a.Height,a.Z)+offset);return FormattableString.Invariant($"{a.Index},{a.X},{a.Z},{a.Height},{v.x},{v.y}");})));
      for(int i=0;i<selected.Count;i++){
       var a=selected[i];var target=a.point+offset;
       WinterTeamViews.Close(cam,chunks,kind+"-pad"+i,target+new Vector3(0,16,-22),target+Vector3.up,58);
      }
      return new Site{kind=kind,evidenceCell=seed,componentCells=cells.Length,evidencePosition=new Vector3(evidence.X,evidence.Height,evidence.Z),centre=centre,extentX=x1-x0,extentZ=z1-z0,eligibleDryPatches=candidates.Count,candidates=selected.ToArray()};
     }
     var result=new Report{revision=p.world.mapSource.Revision,scope="Read-only reconnaissance. Dry 8m-radius pads are candidates, not entrances, settlements, confirmed approach routes, capacities or reserved footprints.",
      sites=new[]{Make("thermal",406705,c=>p.world.settings.biome.RuleOf(c.Biome)?.steamPerCell>0),Make("coal",433104,c=>!c.HasWater&&PcgResource.Has(c,coal))}};
     File.WriteAllText(Path.Combine(Output,"recon.json"),JsonUtility.ToJson(result,true));
     if(PcgGenerationFingerprint.HashFile(scene)!=hash)throw new Exception("Baseline scene changed");
     File.WriteAllText(Path.Combine(Output,"passed.txt"),"Two existing natural components surveyed; original scene hash unchanged: "+hash+". Images are actual saved world, no speculative structures.");
    }
    EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
  }
 }
}
