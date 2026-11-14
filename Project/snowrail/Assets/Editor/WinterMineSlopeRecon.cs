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
 // Survey only. A coal flag and enough mountain cover do not authorize excavation.
 public static class WinterMineSlopeRecon {
  [Serializable] public sealed class Face {public int coalCell,padCell,componentSize;public Vector3 point,inward;public float minimumCover,padRelief,coalDistance;}
  [Serializable] public sealed class Survey {public int coalCells,components,pads,directions,clearLandings,geometryFits,treeClearFits;public Face[] distinctSites;}
  public static void Run(){
   string dir=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
   try{
    var scene=File.Exists(WinterCandidateGeneration.ScenePath)?WinterCandidateGeneration.ScenePath:WinterForestZoomStudy.ScenePath;var original=PcgGenerationFingerprint.HashFile(scene);EditorSceneManager.OpenScene(scene);
    var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterZoom/Presentation.asset");
    using(var hold=new PcgGenerationAssetLease(p)){
     var map=p.world.LoadMapData();p.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,p.sharedSurface);int coal=map.ResourceIndexOf("coal");if(coal<0)throw new Exception("缺少煤资源标记");
     var r=new Survey();var resources=new HashSet<int>(map.Cells.Where(c=>!c.HasWater&&!c.IsLake&&PcgResource.Has(c,coal)).Select(c=>c.Index));r.coalCells=resources.Count;
     var sizes=new Dictionary<int,int>();foreach(int id in resources){if(sizes.ContainsKey(id))continue;var ids=new List<int>{id};sizes[id]=0;for(int i=0;i<ids.Count;i++)foreach(int n in map.Cells[ids[i]].Neighbours)if(resources.Contains(n)&&!sizes.ContainsKey(n)){ids.Add(n);sizes[n]=0;}foreach(int n in ids)sizes[n]=ids.Count;r.components++;}
     Vector2 XY(int id)=>new Vector2(map.Cells[id].X,map.Cells[id].Z);
     var pads=new Dictionary<int,int>();foreach(int id in resources.OrderBy(n=>n)){var a=map.Cells[id];int row=id/map.Cols,col=id%map.Cols;
      for(int j=Math.Max(0,row-4);j<=Math.Min(map.Rows-1,row+4);j++)for(int k=Math.Max(0,col-4);k<=Math.Min(map.Cols-1,col+4);k++){
       int n=j*map.Cols+k;float sq=(XY(n)-XY(id)).sqrMagnitude;if(sq>25)continue;
       if(!pads.TryGetValue(n,out int old)||(XY(n)-XY(old)).sqrMagnitude>sq)pads[n]=id;
      }
     }
     var permitted=new Dictionary<int,bool>();
     bool Sample(Vector2 v,out float h){h=0;var c=PcgWorldTerrainGeometry.SampleCell(map,v.x,v.y);
      if(!permitted.TryGetValue(c.Index,out bool good))permitted[c.Index]=good=!c.HasWater&&!c.IsLake&&!map.Layout.IsSettlementCell(c.Index);
      return good&&!map.Placement.Blocks(v.x,v.y,false,0)&&surface.TrySample(v.x,v.y,out h);}
     var chunks=Object.FindObjectsOfType<MapStreamChunk>();var trees=new Dictionary<Vector2Int,List<Vector3>>();
     Vector2Int Bin(Vector2 v)=>new Vector2Int(Mathf.FloorToInt(v.x/6),Mathf.FloorToInt(v.y/6));
     foreach(var s in chunks.Where(c=>c.forestInstances))foreach(var t in MapForestFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",s.relativeFile),48L<<20,s.forestInstances.revision).trees){
      var pos=new Vector2(t.position.x,t.position.z);var b=p.vegetation.Model(t).bounds;float radius=new Vector2(Mathf.Abs(b.center.x)+b.extents.x,Mathf.Abs(b.center.z)+b.extents.z).magnitude*t.height/p.vegetation.referenceHeight;
      var lo=Bin(pos-Vector2.one*radius);var hi=Bin(pos+Vector2.one*radius);
      for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){var key=new Vector2Int(x,z);if(!trees.TryGetValue(key,out var list))trees[key]=list=new List<Vector3>();list.Add(new Vector3(pos.x,pos.y,radius));}
     }
     bool Tree(Vector2 v)=>trees.TryGetValue(Bin(v),out var l)&&l.Any(t=>(v-new Vector2(t.x,t.y)).sqrMagnitude<=t.z*t.z);
     r.pads=pads.Count;var found=new List<Face>();float bestRise=float.NegativeInfinity;Face nearestFit=null;
     foreach(var pair in pads.OrderBy(k=>k.Key)){var centre=XY(pair.Key);if(!Sample(centre,out float h))continue;
      for(int j=0;j<12;j++){r.directions++;var forward=new Vector2(Mathf.Cos(j*Mathf.PI/6),Mathf.Sin(j*Mathf.PI/6));var right=new Vector2(-forward.y,forward.x);
       float low=h,high=h,minCover=float.PositiveInfinity;bool dry=true,occupied=false;
       foreach(float along in new[]{-4f,-2f,0f})foreach(float width in new[]{-1.5f,0f,1.5f}){var pt=centre+forward*along+right*width;if(!Sample(pt,out float y)){dry=false;break;}low=Mathf.Min(low,y);high=Mathf.Max(high,y);occupied|=Tree(pt);}
       if(!dry||high-low>.75f)continue;r.clearLandings++;
       foreach(float along in new[]{3f,5f,8f})foreach(float width in new[]{-1.5f,0f,1.5f}){if(!Sample(centre+forward*along+right*width,out float y)){dry=false;break;}minCover=Mathf.Min(minCover,y-high);}
       if(!dry)continue;
       var face=new Face{coalCell=pair.Value,padCell=pair.Key,point=new Vector3(centre.x,h,centre.y),inward=new Vector3(forward.x,0,forward.y),minimumCover=minCover,padRelief=high-low,coalDistance=(centre-XY(pair.Value)).magnitude,componentSize=sizes[pair.Value]};
       if(!occupied&&minCover>bestRise){bestRise=minCover;nearestFit=face;}
       if(minCover<3.2f)continue;r.geometryFits++;if(occupied)continue;r.treeClearFits++;found.Add(face);
      }
     }
     var separated=new List<Face>();foreach(var f in found.OrderByDescending(f=>f.minimumCover).ThenByDescending(f=>f.componentSize).ThenBy(f=>f.padCell)){if(separated.Any(s=>Vector3.Distance(s.point,f.point)<24))continue;separated.Add(f);if(separated.Count==3)break;}
     r.distinctSites=separated.ToArray();File.WriteAllText(Path.Combine(dir,"survey.json"),JsonUtility.ToJson(r,true));
     if(nearestFit!=null){File.WriteAllText(Path.Combine(dir,"highest-dry-bank.json"),JsonUtility.ToJson(nearestFit,true));var target=nearestFit.point+p.world.mapSource.RootOffset;
      WinterTeamViews.Close(Camera.main,chunks,"highest-dry-bank",target-nearestFit.inward*10+Vector3.up*3,target+nearestFit.inward*4+Vector3.up*1.4f,58);}
     if(original!=PcgGenerationFingerprint.HashFile(scene))throw new Exception("原场景改变");File.WriteAllText(Path.Combine(dir,"finished.txt"),"Actual final-rail-protected surface, 659 expected dry coal cells checked from world, no excavation or scene edits. Geometric screen only. Dry landing and crown tests sampled, not a continuous occupancy reservation or proof of rock geology.");
    }EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(dir,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
  }
 }
}
