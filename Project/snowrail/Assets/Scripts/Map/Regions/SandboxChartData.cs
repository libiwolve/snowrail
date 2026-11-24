using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;
namespace Snowrail.Map.Regions {
 // Textures contain disclosed cells only. Camera position is deliberately not an input.
 public sealed class SandboxChartData:IDisposable {
  readonly RegionAtlasWorld world;readonly RegionAtlasPlan plan;
  readonly Color32[] cells;readonly byte[] rails;bool railDirty;
  struct RailSpan {public Vector3 a,b;}
  readonly Dictionary<Vector2Int,List<RailSpan>> railSegments=new Dictionary<Vector2Int,List<RailSpan>>();
  const float RailBucket=12;
  struct Landmark { public int index;public byte kind;public Vector3 position; }
  readonly Dictionary<string,Landmark> landmarks=new Dictionary<string,Landmark>(StringComparer.Ordinal);
  readonly Dictionary<string,int> observed=new Dictionary<string,int>(StringComparer.Ordinal);
  readonly Dictionary<int,string> fishingCells=new Dictionary<int,string>();
  readonly Dictionary<int,(string id,Vector3 position)> warningCells=new Dictionary<int,(string,Vector3)>();
  readonly HashSet<int> turnoutCells=new HashSet<int>();
  readonly HashSet<string> confirmed=new HashSet<string>(StringComparer.Ordinal);
  readonly HashSet<int> marked=new HashSet<int>(),recorded=new HashSet<int>();bool markersDirty;
  // Co-located crater and broken line are independent observations, not competing cell colours.
  const byte Gap=4,Crater=6,Boundary=15;
  readonly List<Landmark> structures=new List<Landmark>();
  readonly Dictionary<int,int> signs=new Dictionary<int,int>();
  readonly List<(string local,string full,string report)> hazardKeys=new List<(string,string,string)>();
  readonly HashSet<string> knownHazards=new HashSet<string>(StringComparer.Ordinal);
  readonly HashSet<string> reported=new HashSet<string>();
  readonly Queue<int> pending=new Queue<int>();int consumed,legacyRegion,legacyCell;
  readonly Queue<(int index,Vector3 center)> pendingRails=new Queue<(int,Vector3)>();
  readonly List<(int index,double time)> developing=new List<(int,double)>();bool restoring=true;
  public Texture2D Cells{get;}public Texture2D Rails{get;}
  public int RecordedCount=>recorded.Count;
  internal int MarkerRevision{get;private set;}
  public int Width{get;}public int Height{get;}
  public Vector4 Rect{get;}
  public SandboxChartData(RegionAtlasWorld world,int railTextureWidth=2048){
   this.world=world;plan=world.Plan;Width=plan.cellColumns*plan.regionColumns;Height=plan.cellRows*plan.regionRows;
   Rect=new Vector4(-plan.hexRadius,-plan.hexRadius,plan.Width*plan.regionColumns,plan.Depth*plan.regionRows);
   cells=new Color32[Width*Height];Cells=new Texture2D(Width,Height,TextureFormat.RGBA32,false,true){name="只读已知地形",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
   int w=Mathf.Clamp(railTextureWidth,512,4096),h=Mathf.CeilToInt(w*(Rect.w-Rect.y)/(Rect.z-Rect.x));
   // Independent coverage channels: witnessed rail and reported rail may overlap without turning a report solid.
   rails=new byte[w*h*2];Rails=new Texture2D(w,h,TextureFormat.RG16,false,true){name="已见与据报铁路墨迹",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
   Cells.SetPixels32(cells);Cells.Apply(false);Rails.LoadRawTextureData(rails);Rails.Apply(false);
   foreach(var line in plan.RailLines())for(int i=1;i<line.Length;i++){
    var span=new RailSpan{a=line[i-1],b=line[i]};
    int x0=Bucket(Mathf.Min(span.a.x,span.b.x)),x1=Bucket(Mathf.Max(span.a.x,span.b.x)),z0=Bucket(Mathf.Min(span.a.z,span.b.z)),z1=Bucket(Mathf.Max(span.a.z,span.b.z));
    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){var key=new Vector2Int(x,z);
     if(!railSegments.TryGetValue(key,out var list)){list=new List<RailSpan>();railSegments[key]=list;}list.Add(span);}
   }
   foreach(var s in plan.sites)Register(s.id,s.position,SettlementSign(s.scale));
   foreach(var s in plan.traces)Register(s.id,s.position,TraceSign(s.ruleId));
   foreach(var s in plan.springs)Register(s.id,s.position,3);
   foreach(var s in plan.sanctuaries)Register(s.id,s.position,7);
   foreach(var s in plan.impacts)Register(s.id,s.position,Crater);
   foreach(var s in plan.reports)Register(s.id,s.position,5);
   foreach(var s in plan.routeDamage)Register(s.id,s.position,4);
   if(plan.opening!=null&&!string.IsNullOrEmpty(plan.opening.settlementId)){
    string id=plan.opening.settlementId+"/radiation-boundary";
    foreach(var anchor in plan.opening.anchors??Array.Empty<SandboxOpeningAnchor>()){
     if(anchor.role!="warning")continue;int index=Index(anchor.position);if(index<0)continue;
     if(!landmarks.ContainsKey(plan.worldId+"/"+id))Register(id,anchor.position,Boundary);
     warningCells[index]=(id,anchor.position);
    }
   }
   foreach(var t in plan.turnouts??Array.Empty<AtlasTurnout>())turnoutCells.Add(t.centerCell);
   foreach(var f in plan.iceFishing??Array.Empty<AtlasIceFish>()){
    Register(f.id,f.position,14);
    // Match the first empty occupied cell in the existing exploration export.
    if(!fishingCells.ContainsKey(f.centerCell))fishingCells.Add(f.centerCell,f.id);
   }
   if(plan.UsesRailNetwork)foreach(var hazard in plan.railNetwork.hazards){
    hazardKeys.Add((hazard.id,plan.worldId+"/"+hazard.id,AtlasNetworkReports.ReportId(hazard.id)));
    var edge=Array.Find(plan.railNetwork.edges,e=>e.id==hazard.edgeId);
    if(edge!=null)Register(hazard.id,AtlasRailGeometry.At(edge.points,(hazard.fromArc+hazard.toArc)*.5f),4);
   }
  }
  // A point symbol communicates the known settlement scale, never its unrevealed street plan.
  static byte SettlementSign(string scale)=>scale=="City"?(byte)10:scale=="Town"?(byte)9:scale=="Village"?(byte)8:(byte)7;
  static byte TraceSign(string rule)=>rule=="rail-shelter"?(byte)11:
   rule=="snow-buried-house"?(byte)12:rule=="water-intake"?(byte)13:(byte)5;
  void Register(string id,Vector3 p,byte kind){int i=Index(p);if(i>=0)landmarks[plan.worldId+"/"+id]=new Landmark{index=i,kind=kind,position=p};}
  internal bool HasPlace(string fullPlaceId)=>fullPlaceId!=null&&landmarks.ContainsKey(fullPlaceId);
  public bool KnowsPlace(string fullPlaceId)=>fullPlaceId!=null&&(observed.ContainsKey(fullPlaceId)||confirmed.Contains(fullPlaceId)||knownHazards.Contains(fullPlaceId));
  // The first visible footprint cell identifies a small structure, even when its centre
  // remains outside the explored terrain. External reports do not reveal model silhouettes.
  internal byte ObservedPlaceOpacity(string id)=>observed.TryGetValue(id,out int index)?cells[index].a:(byte)0;
  internal int SettledCellCount=>recorded.Count-developing.Count;
  internal bool FullyMapped(Bounds bounds){
   // Include the neighbours used by the shader's edge fade and the odd-row half-cell offset.
   float dx=plan.hexRadius*Mathf.Sqrt(3),dz=plan.hexRadius*1.5f;
   int left=Mathf.FloorToInt(bounds.min.x/dx)-2,right=Mathf.CeilToInt(bounds.max.x/dx)+2;
   int bottom=Mathf.FloorToInt(bounds.min.z/dz)-2,top=Mathf.CeilToInt(bounds.max.z/dz)+2;
   if(left<0||bottom<0||right>=Width||top>=Height)return false;
   for(int z=bottom;z<=top;z++)for(int x=left;x<=right;x++)if(cells[z*Width+x].a!=255)return false;
   return true;
  }
  // Replace the caller-owned confirmation snapshot. No fog, save, or event state is modified.
  // Unknown IDs (including another world's IDs) are ignored; null clears only external confirmations.
  public void SetConfirmedPlaces(ISet<string> fullPlaceIds){
   var next=new HashSet<string>(StringComparer.Ordinal);
   if(fullPlaceIds!=null)foreach(var id in fullPlaceIds)if(id!=null&&landmarks.ContainsKey(id))next.Add(id);
   if(confirmed.SetEquals(next))return;confirmed.Clear();confirmed.UnionWith(next);markersDirty=true;
  }
  void Observe(string localId,int index){if(!string.IsNullOrEmpty(localId)){
   string id=plan.worldId+"/"+localId;if(landmarks.ContainsKey(id)&&!observed.ContainsKey(id)){observed.Add(id,index);markersDirty=true;}
  }}
  void UpdateMarkers(){
   foreach(int i in marked)cells[i].b=0;marked.Clear();signs.Clear();structures.Clear();
   foreach(var pair in landmarks){if(!KnowsPlace(pair.Key))continue;int i=pair.Value.index;
    if(pair.Value.kind==Gap||pair.Value.kind==Crater){signs.TryGetValue(i,out int flags);signs[i]=flags|(pair.Value.kind==Gap?2:1);continue;}
    if(pair.Value.kind>=7){structures.Add(pair.Value);continue;}
    cells[i].b=Math.Max(cells[i].b,pair.Value.kind);marked.Add(i);
   }markersDirty=false;MarkerRevision++;
  }
  internal void WritePaperSigns(Mesh mesh){
   mesh.Clear();int count=signs.Count+structures.Count;if(count==0)return;
   var anchors=new Vector3[count*4];var glyph=new List<Vector3>(anchors.Length);var triangles=new int[count*6];int n=0;
   foreach(var pair in signs){
    int x=pair.Key%Width,z=pair.Key/Width;var p=new Vector3((x+.5f*(z&1))*Mathf.Sqrt(3),0,z*1.5f)*plan.hexRadius;
    Add(p,pair.Value);
   }
   foreach(var place in structures)Add(place.position,place.kind);
   void Add(Vector3 p,int kind){
    for(int j=0;j<4;j++){anchors[4*n+j]=p;glyph.Add(new Vector3((j&1)*2-1,(j>>1)*2-1,kind));}
    int a=4*n,t=6*n++;triangles[t]=a;triangles[t+1]=a+1;triangles[t+2]=a+2;triangles[t+3]=a+2;triangles[t+4]=a+1;triangles[t+5]=a+3;
   }
   mesh.vertices=anchors;mesh.SetUVs(0,glyph);mesh.triangles=triangles;
  }
  int Index(Vector3 p){if(!plan.Coordinates(p,out int ri,out int x,out int z))return -1;return Index(ri,x,z);}
  int Index(int ri,int x,int z){var r=plan.regions[ri];return (r.z*plan.cellRows+z)*Width+r.x*plan.cellColumns+x;}
  public bool Contains(Vector3 p){int i=Index(p);return i>=0&&recorded.Contains(i);}
  static readonly ProfilerMarker tickMarker=new ProfilerMarker("Snowrail.Chart.Tick");
  static readonly ProfilerMarker cellsUpload=new ProfilerMarker("Snowrail.Chart.UploadCells");
  static readonly ProfilerMarker railsUpload=new ProfilerMarker("Snowrail.Chart.UploadRails");
  public void Tick()=>Tick(true);
  internal void Tick(bool needsPaperRails){
   using var scope=tickMarker.Auto();
   var m=world.Memory;
   foreach(var h in hazardKeys){
    bool known=AtlasNetworkReports.KnowsHazard(m,h.local,h.report);
    if(known?knownHazards.Add(h.full):knownHazards.Remove(h.full))markersDirty=true;
   }
   while(consumed<m.knownCells.Count){var k=m.knownCells[consumed++].Split(':');
    if(k.Length==3&&int.TryParse(k[0],out int ri)&&int.TryParse(k[1],out int x)&&int.TryParse(k[2],out int z)&&ri>=0&&ri<plan.regions.Length&&x>=0&&x<plan.cellColumns&&z>=0&&z<plan.cellRows)pending.Enqueue(Index(ri,x,z));}
   // Legacy fully explored regions are processed incrementally, not generated in one frame.
   if(!m.localizedKnowledge)for(int n=0;n<128&&legacyRegion<m.visited.Length;n++){
    if(!m.visited[legacyRegion]){legacyRegion++;legacyCell=0;continue;}
    pending.Enqueue(Index(legacyRegion,legacyCell%plan.cellColumns,legacyCell/plan.cellColumns));
    if(++legacyCell==plan.cellColumns*plan.cellRows){legacyRegion++;legacyCell=0;}
   }
   bool changed=false;double now=Time.realtimeSinceStartupAsDouble;
   for(int k=developing.Count-1;k>=0;k--){var item=developing[k];
    byte alpha=(byte)Mathf.Clamp(Mathf.RoundToInt(255*Mathf.SmoothStep(0,1,(float)(now-item.time)/.85f)),1,255);
    if(cells[item.index].a!=alpha){cells[item.index].a=alpha;changed=true;}if(alpha==255)developing.RemoveAt(k);
   }
   // A route report contributes an ink line, never the terrain or landmarks beside it.
   if(plan.UsesRailNetwork)foreach(var id in m.knownNetworkEdges){
    if(!reported.Add(id))continue;
    var edge=Array.Find(plan.railNetwork.edges,e=>e.id==id);if(edge==null)continue;
    for(int j=1;j<edge.points.Length;j++){
     float distance=Vector3.Distance(edge.points[j-1],edge.points[j]);int steps=Mathf.CeilToInt(distance/.12f);
     for(int k=0;k<steps;k++){var pos=Vector3.Lerp(edge.points[j-1],edge.points[j],(float)k/steps);Stamp(new Vector2(pos.x,pos.z),1);}
    }changed=true;
   }
   var timer=System.Diagnostics.Stopwatch.StartNew();
   // Let cheap resident cells use the existing time slice. A 32-cell ceiling
   // made an already-known starting settlement wait dozens of rendered frames.
   for(int n=0;n<256&&pending.Count>0;n++){
    int i=pending.Dequeue();if(recorded.Contains(i))continue;
    int gx=i%Width,gz=i/Width,ri=gz/plan.cellRows*plan.regionColumns+gx/plan.cellColumns,x=gx%plan.cellColumns,z=gz%plan.cellRows;
    if(!world.IsKnown(ri,x,z))continue;
    var cell=world.TryResidentCell(ri,x,z,out var cached)?cached:world.Field.Sample(ri,x,z);
    cells[i]=new Color32((byte)Mathf.Clamp(Mathf.RoundToInt((cell.height+16)*2),0,255),(byte)(cell.water?255:cell.tree?100:0),cells[i].b,(byte)(restoring?255:1));
    if(!restoring)developing.Add((i,now));
    // Same occupied-cell precedence as RegionAtlasExploration; station associations do not discover buildings.
    var occupied=!string.IsNullOrEmpty(cell.siteId)?cell.siteId:!string.IsNullOrEmpty(cell.traceId)?cell.traceId:
     !string.IsNullOrEmpty(cell.springId)?cell.springId:!string.IsNullOrEmpty(cell.sanctuaryId)?cell.sanctuaryId:
     !string.IsNullOrEmpty(cell.impactId)?cell.impactId:!string.IsNullOrEmpty(cell.reportId)?cell.reportId:cell.routeDamageId;
    Observe(occupied,i);
    if(warningCells.TryGetValue(i,out var warning)&&!observed.ContainsKey(plan.worldId+"/"+warning.id)){
     // One boundary fact, anchored at its first witnessed sign rather than an unseen fence centre.
     landmarks[plan.worldId+"/"+warning.id]=new Landmark{index=i,kind=Boundary,position=warning.position};
     Observe(warning.id,i);
    }
    var gap=plan.UsesRailNetwork?AtlasRailNetworkDamage.At(plan.railNetwork,plan.CellPosition(ri,x,z,cell.height)):null;
    if(gap!=null)Observe(gap.id,i);
    if(string.IsNullOrEmpty(occupied)&&gap==null&&!turnoutCells.Contains(i)&&fishingCells.TryGetValue(i,out var fishing))Observe(fishing,i);
    recorded.Add(i);changed=true;
    pendingRails.Enqueue((i,plan.CellPosition(ri,x,z,0)));
    if(timer.Elapsed.TotalMilliseconds>1.5)break;
   }
   // Terrain and building visibility take priority over paper-only rail strokes.
   // Both queues share the existing time slice; only recorded cells enter this queue.
   while(pendingRails.Count>0&&timer.Elapsed.TotalMilliseconds<1.5){
    var rail=pendingRails.Dequeue();RecordRail(rail.index,rail.center);
   }
   bool uploadCells=changed||markersDirty;
   if(markersDirty)UpdateMarkers();
   if(uploadCells){using var upload=cellsUpload.Auto();Cells.SetPixels32(cells);Cells.Apply(false);}
   // Continue writing both ink channels while driving. Only publish the accumulated image
   // when the camera is changing to paper or already displaying it.
   if(railDirty&&needsPaperRails){using var upload=railsUpload.Auto();Rails.LoadRawTextureData(rails);Rails.Apply(false);railDirty=false;}
   if(pending.Count==0)restoring=false;
  }
  static int Bucket(float coordinate)=>Mathf.FloorToInt(coordinate/RailBucket);
  void RecordRail(int index,Vector3 center){
   float radius=plan.hexRadius;
   for(int z=Bucket(center.z-radius);z<=Bucket(center.z+radius);z++)for(int x=Bucket(center.x-radius);x<=Bucket(center.x+radius);x++){
    if(!railSegments.TryGetValue(new Vector2Int(x,z),out var segments))continue;
    foreach(var span in segments){
     if(Mathf.Max(span.a.x,span.b.x)<center.x-radius||Mathf.Min(span.a.x,span.b.x)>center.x+radius||Mathf.Max(span.a.z,span.b.z)<center.z-radius||Mathf.Min(span.a.z,span.b.z)>center.z+radius)continue;
     int count=Mathf.CeilToInt(Vector3.Distance(span.a,span.b)/.12f);
     for(int j=0;j<count;j++){var p=Vector3.Lerp(span.a,span.b,(float)j/count);
      if(Index(p)!=index||plan.InRailGap(p))continue;Stamp(new Vector2(p.x,p.z),0);
     }
    }
   }
  }
  void Stamp(Vector2 pos,int channel){
   float px=(pos.x-Rect.x)/(Rect.z-Rect.x)*Rails.width-.5f,py=(pos.y-Rect.y)/(Rect.w-Rect.y)*Rails.height-.5f;
   int x0=Mathf.FloorToInt(px),y0=Mathf.FloorToInt(py);
   // Preserve subpixel positions instead of snapping a one-pixel-wide line to the atlas grid.
   for(int y=y0-1;y<=y0+2;y++)for(int x=x0-1;x<=x0+2;x++){
    if(x<0||y<0||x>=Rails.width||y>=Rails.height)continue;
    float d=Mathf.Sqrt((x-px)*(x-px)+(y-py)*(y-py));byte cover=(byte)Mathf.RoundToInt(255*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,1.3f,d))));
    int i=(y*Rails.width+x)*2+channel;if(cover>rails[i]){rails[i]=cover;railDirty=true;}
   }
  }
  public void Dispose(){Release(Cells);Release(Rails);}
  static void Release(UnityEngine.Object o){if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
 }
}
