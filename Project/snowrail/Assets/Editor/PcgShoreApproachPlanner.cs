using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools {
 public sealed class PcgShoreApproachPlanner {
  [Serializable] public sealed class PathData { public string revision;public int[] cells;public Vector3[] points;public int vent,visited;public float length,halfWidth,maxObservedGrade,ventDistance; }
  readonly MapData map;readonly MapProtectedSurface surface;readonly PcgShoreApproachProfile style;readonly PcgThermalShoreProfile shore;
  readonly Dictionary<Vector2Int,List<Vector3>> buckets=new Dictionary<Vector2Int,List<Vector3>>();
  readonly Vector2 origin;readonly PcgThermalShoreBuilder.Vent[] vents;
  static Vector2 XZ(Vector3 v)=>new Vector2(v.x,v.z);
  static Vector2Int Bucket(Vector2 v)=>new Vector2Int(Mathf.FloorToInt(v.x/4),Mathf.FloorToInt(v.y/4));
  Vector2 Centre(int id)=>new Vector2(map.Cells[id].X,map.Cells[id].Z);
  public PcgShoreApproachPlanner(MapData map,MapProtectedSurface surface,PcgWorldPresentation p,Transform world,PcgThermalShoreBuilder.Vent[] vents){
   this.map=map;this.surface=surface;this.vents=vents;shore=p.thermalShore;style=shore.approach;style.Validate(p.world.mapSource.Revision,map.Cells.Length);origin=Centre(style.startCell);
   var forest=world.gameObject.scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<MapStreamController>(true)).Single(s=>s.chunks.Any(c=>c.forestInstances));
   var chunks=forest.chunks;
   if(chunks.Length==0||!ReferenceEquals(surface.Map,map)||vents.Length==0)throw new InvalidOperationException("缺少已生成树林、同源地表或泉眼。");
   foreach(var c in chunks){
    var data=MapForestFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",c.relativeFile),48L<<20,c.forestInstances.revision);
    foreach(var t in data.trees){
     var b=p.vegetation.Model(t).bounds;float radius=new Vector2(Mathf.Abs(b.center.x)+b.extents.x,Mathf.Abs(b.center.z)+b.extents.z).magnitude*t.height/p.vegetation.referenceHeight;
     var pos=XZ(t.position);if(Vector2.Distance(pos,origin)>style.searchRadius+radius+2)continue;
     var lo=Bucket(pos-Vector2.one*radius);var hi=Bucket(pos+Vector2.one*radius);
     for(int x=lo.x;x<=hi.x;x++)for(int y=lo.y;y<=hi.y;y++){var key=new Vector2Int(x,y);if(!buckets.TryGetValue(key,out var l))buckets[key]=l=new List<Vector3>();l.Add(new Vector3(pos.x,pos.y,radius));}
    }
   }
  }
  bool Sample(Vector2 p,out float y){
   y=0;var c=PcgWorldTerrainGeometry.SampleCell(map,p.x,p.y);
   if(c.HasWater||c.IsLake||map.Layout.IsSettlementCell(c.Index)||map.Placement.Blocks(p.x,p.y,false,0))return false;
   if(buckets.TryGetValue(Bucket(p),out var l)&&l.Any(t=>(p-new Vector2(t.x,t.y)).sqrMagnitude<=t.z*t.z))return false;
   if(vents.Any(v=>(p-XZ(v.position)).sqrMagnitude<=shore.depositRadius*shore.depositRadius))return false;
   return surface.TrySample(p.x,p.y,out y);
  }
  bool Segment(Vector2 a,Vector2 b,out float grade){
   grade=0;var d=b-a;float length=d.magnitude;var side=new Vector2(-d.y,d.x).normalized*style.halfWidth;
   int n=Mathf.CeilToInt(length/.18f);var prev=new float[3];
   for(int i=0;i<=n;i++){var pt=Vector2.Lerp(a,b,i/(float)n);float last=0;
    for(int k=0;k<3;k++){if(!Sample(pt+(k-1)*side,out float h))return false;
     if(i>0)grade=Mathf.Max(grade,Mathf.Abs(h-prev[k])/(length/n));
     if(k>0)grade=Mathf.Max(grade,Mathf.Abs(h-last)/style.halfWidth);
     if(grade>style.maximumGrade)return false;prev[k]=last=h;
    }
   }
   return true;
  }
  public PathData Plan(){
   var queue=new Queue<int>();var parent=new Dictionary<int,int>();int end=-1;
   float ToVent(Vector2 pt)=>vents.Min(v=>Vector2.Distance(pt,XZ(v.position)));
   bool Landing(Vector2 pt){if(!Sample(pt,out float h))return false;for(int j=1;j<=3;j++)for(int i=0;i<18;i++){float a=i*Mathf.PI/9;float r=style.landingRadius*j/3;if(!Sample(pt+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,out float y)||Mathf.Abs(h-y)>style.maximumGrade*r)return false;}return true;}
   if(style.chooseConnectedStart){
    foreach(var v in vents.OrderBy(v=>v.cell)){
     int r=v.cell/map.Cols,c=v.cell%map.Cols;int rings=Mathf.CeilToInt(style.arrivalRadius)+2;
     for(int y=Math.Max(0,r-rings);y<=Math.Min(map.Rows-1,r+rings);y++)for(int x=Math.Max(0,c-rings);x<=Math.Min(map.Cols-1,c+rings);x++){
      int id=y*map.Cols+x;var pt=Centre(id);if(!parent.ContainsKey(id)&&Vector2.Distance(pt,origin)<=style.searchRadius&&Vector2.Distance(pt,XZ(v.position))<=style.arrivalRadius&&Sample(pt,out _)){parent[id]=-1;queue.Enqueue(id);}
     }
    }
   }else{queue.Enqueue(style.startCell);parent[style.startCell]=-1;}
   while(queue.Count>0){int id=queue.Dequeue();var pos=Centre(id);
    if(style.chooseConnectedStart){if(ToVent(pos)>=style.minimumApproachDistance&&Landing(pos)){end=id;break;}}
    else if(ToVent(pos)<=style.arrivalRadius){end=id;break;}
    foreach(var n in map.Cells[id].Neighbours.OrderBy(n=>style.chooseConnectedStart?(Centre(n)-origin).sqrMagnitude:ToVent(Centre(n))).ThenBy(n=>n)){
     if(parent.ContainsKey(n)||Vector2.Distance(Centre(n),origin)>style.searchRadius||!Segment(pos,Centre(n),out _))continue;
     parent[n]=id;queue.Enqueue(n);
    }
   }
   if(end<0||end==style.startCell)throw new InvalidOperationException("外围干地无法沿有效宽度抵达任何干岸泉眼；已访问格 "+parent.Count);
   var ids=new List<int>();for(int id=end;id!=-1;id=parent[id])ids.Add(id);if(!style.chooseConnectedStart)ids.Reverse();end=ids[ids.Count-1];
   var points=ids.Select(id=>{var pt=Centre(id);if(!Sample(pt,out float h))throw new InvalidOperationException("路线中心失效");return new Vector3(pt.x,h,pt.y);}).ToArray();
   float length=0,max=0;for(int i=1;i<points.Length;i++){if(!Segment(XZ(points[i-1]),XZ(points[i]),out float grade))throw new InvalidOperationException("步道复核失败");max=Mathf.Max(max,grade);length+=Vector3.Distance(points[i-1],points[i]);}
   var vent=vents.OrderBy(v=>Vector2.Distance(Centre(end),XZ(v.position))).ThenBy(v=>v.cell).First();
   return new PathData{revision=style.terrainRevision,cells=ids.ToArray(),points=points,length=length,maxObservedGrade=max,halfWidth=style.halfWidth,visited=parent.Count,vent=vent.cell,ventDistance=Vector2.Distance(Centre(end),XZ(vent.position))};
  }
 }
}
