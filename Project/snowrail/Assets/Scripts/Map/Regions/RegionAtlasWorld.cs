using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasInitialRegion
    {public int index;public TextAsset document;public GameObject visual;}
    [Serializable] public sealed class AtlasPlaceChange
    {public string placeId,state;}
    [Serializable] public sealed class AtlasJourneyMemory
    {
        public string worldId;public int version;public bool[] visited;public int[] choices;
        public bool localizedKnowledge;public List<string> knownCells=new List<string>();
        public List<string> announcedDiscoveries=new List<string>();
        public List<AtlasEventEvidence> pendingDiscoveries=new List<AtlasEventEvidence>();
        public bool returning,hasJourney;public float progress;
        public int retreatLeg=-1;
        public MineVisitPhase mineVisit;
        public List<string> knownRoutes=new List<string>();
        public List<AtlasPlaceChange> placeChanges=new List<AtlasPlaceChange>();
        public List<AtlasNetworkChoice> networkChoices=new List<AtlasNetworkChoice>();
        public List<string> knownNetworkEdges=new List<string>();
        public List<string> witnessedNetworkHazards=new List<string>();
        public List<string> readNetworkReports=new List<string>();
        public int networkRetreatDecision=-1;
    }
    public sealed class RegionAtlasWorld : MonoBehaviour
    {
        static readonly Unity.Profiling.ProfilerMarker saveMarker=new Unity.Profiling.ProfilerMarker("Snowrail.World.Save");
        static readonly Unity.Profiling.ProfilerMarker factsMarker=new Unity.Profiling.ProfilerMarker("Snowrail.World.GenerateFactsStep");
        static readonly Unity.Profiling.ProfilerMarker visualsMarker=new Unity.Profiling.ProfilerMarker("Snowrail.World.BuildVisualStep");
        static readonly Unity.Profiling.ProfilerMarker activateMarker=new Unity.Profiling.ProfilerMarker("Snowrail.World.ActivateRegion");
        public RegionAtlasProfile profile;public TextAsset document;
        public AtlasInitialRegion[] initialRegions;
        public bool persist=true;
        public bool useLocalVisibility;
        readonly HashSet<(int region,int col,int row)> knownCells=new HashSet<(int,int,int)>();
        [HideInInspector] public string saveNamespace="";
        public Material fogMaterial;
        public RegionAtlasPlan Plan{get;private set;}
        public AtlasJourneyMemory Memory{get;private set;}
        public RegionAtlasField Field{get;private set;}
        public string Failure{get;private set;}
        public int CurrentRegion{get;private set;}
        public int ResidentCount=>visuals.Count;
        public int VisualRevision{get;private set;}
        internal bool TryVisual(int index,out GameObject visual)=>visuals.TryGetValue(index,out visual);
        public bool Preparing=>pending.Count>0||building>=0||suspended>=0;
        readonly Dictionary<int,AtlasRegionData> data=new Dictionary<int,AtlasRegionData>();
        readonly Dictionary<int,GameObject> visuals=new Dictionary<int,GameObject>();
        readonly Dictionary<int,GameObject> fog=new Dictionary<int,GameObject>();
        readonly Queue<int> pending=new Queue<int>();
        HashSet<int> wanted=new HashSet<int>();int building=-1,suspended=-1,priority=-1;bool initialized;
        // One optional close-view region, outside the train's residency and priority queue.
        int revisit=-1,failedRevisit=-1;float revisitAfter;
        public bool PreparingRevisit=>revisit>=0&&!visuals.ContainsKey(revisit)&&failedRevisit!=revisit;
        public string SaveDirectory=>Path.Combine(Application.persistentDataPath,"RegionAtlas"+saveNamespace,Plan.worldId);
        public void Initialize()
        {
            if(initialized)return;
            profile.Validate();if(!document)throw new InvalidOperationException("缺少远征骨架。");
            Plan=JsonUtility.FromJson<RegionAtlasPlan>(document.text);
            if(Plan==null||Plan.version!=RegionAtlasProfile.Version||Plan.regionColumns!=profile.regionColumns||Plan.regionRows!=profile.regionRows||Plan.seed!=profile.seed)
                throw new InvalidOperationException("配方与已保存远征不匹配，请主动生成新版本。");
            Field=new RegionAtlasField(Plan,profile);
            Memory=new AtlasJourneyMemory{localizedKnowledge=useLocalVisibility,worldId=Plan.worldId,version=Plan.version,visited=new bool[Plan.regions.Length],choices=new int[Plan.legs.Length]};
            if(persist&&File.Exists(Path.Combine(SaveDirectory,"journey.json"))){var m=JsonUtility.FromJson<AtlasJourneyMemory>(File.ReadAllText(Path.Combine(SaveDirectory,"journey.json")));
                if(m==null||m.worldId!=Plan.worldId||m.version!=Plan.version||m.visited==null||m.choices==null||m.knownRoutes==null||m.choices.Any(c=>c<0||c>2)||m.retreatLeg>=Plan.legs.Length||m.placeChanges==null||float.IsNaN(m.progress)||float.IsInfinity(m.progress)||m.progress<0||m.visited.Length!=Plan.regions.Length||m.choices.Length!=Plan.legs.Length)
                    throw new InvalidDataException("远征存档不匹配，保留原文件。");
                if(!Enum.IsDefined(typeof(MineVisitPhase),m.mineVisit)||(m.mineVisit!=MineVisitPhase.Main&&
                    (m.returning||!m.hasJourney||m.retreatLeg!=-1||!(Plan.mineSidings?.Length==1))))
                    throw new InvalidDataException("矿区行程与当前线路不匹配。");Memory=m;}
            if(!persist&&Application.isPlaying)Memory=SandboxSessionMemory.Read(Plan.worldId)??Memory;
            if(Memory.knownCells==null)Memory.knownCells=new List<string>();
            foreach(var cell in Memory.knownCells){
                if(cell==null)continue;var parts=cell.Split(':');
                // Keep the existing wire format and exact identity semantics; parse only once on load.
                if(parts.Length==3&&int.TryParse(parts[0],out int region)&&int.TryParse(parts[1],out int col)&&int.TryParse(parts[2],out int row)&&cell==region+":"+col+":"+row)
                    knownCells.Add((region,col,row));
            }
            if(Memory.announcedDiscoveries==null)Memory.announcedDiscoveries=new List<string>();
            if(Memory.pendingDiscoveries==null)Memory.pendingDiscoveries=new List<AtlasEventEvidence>();
            if(Plan.UsesRailNetwork){
                if(Memory.witnessedNetworkHazards==null)Memory.witnessedNetworkHazards=new List<string>();
                if(Memory.readNetworkReports==null)Memory.readNetworkReports=new List<string>();
                if(Memory.networkChoices==null||Memory.knownNetworkEdges==null||Memory.networkRetreatDecision< -1||Memory.networkRetreatDecision>=Memory.networkChoices.Count)
                    throw new InvalidDataException("网络行程存档缺少选择或折返位置。");
                if(Memory.mineVisit!=MineVisitPhase.Main||Memory.retreatLeg!=-1)throw new InvalidDataException("旧分段行程不能直接套到网络地图。");
                AtlasNetworkNavigation.Build(Plan.railNetwork,Memory.networkChoices,profile.routeRules.stopBeforeGap);
            }
            foreach(var entry in initialRegions){var d=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);Check(d,entry.index);data[entry.index]=d;visuals[entry.index]=entry.visual;
                // These geography facts are immutable. Persist the same initial facts used by the baked visuals.
                if(persist){string path=Path.Combine(SaveDirectory,Plan.regions[entry.index].id+".json");
                    if(File.Exists(path)){var saved=JsonUtility.FromJson<AtlasRegionData>(File.ReadAllText(path));Check(saved,entry.index);
                        if(JsonUtility.ToJson(saved)!=JsonUtility.ToJson(d))throw new InvalidDataException("初始地区地理与存档不一致，保留存档并停止加载。");}
                    else WriteAtomic(path,JsonUtility.ToJson(d));}}
            Memory.visited[0]=true;initialized=true;CreateFog();
        }
        void Awake(){Initialize();}
        void Start(){StartCoroutine(Prepare());}
        void Check(AtlasRegionData d,int index)
        {if(d==null||d.worldId!=Plan.worldId||d.version!=Plan.version||d.index!=index||d.regionId!=Plan.regions[index].id||d.cells==null||d.cells.Length!=Plan.cellColumns*Plan.cellRows||d.cells.Any(c=>c==null||float.IsNaN(c.height)||float.IsInfinity(c.height)))throw new InvalidDataException("地区存档身份不匹配："+index);}
        public AtlasRegionData LoadFacts(int index)
        {
            if(data.TryGetValue(index,out var d))return d;
            string path=Path.Combine(SaveDirectory,Plan.regions[index].id+".json");
            if(persist&&File.Exists(path)){d=JsonUtility.FromJson<AtlasRegionData>(File.ReadAllText(path));Check(d,index);}
            else{d=Field.Generate(index);if(persist)WriteAtomic(path,JsonUtility.ToJson(d));}
            data[index]=d;return d;
        }
        internal bool TryResidentFacts(int index,out AtlasRegionData facts)=>data.TryGetValue(index,out facts);
        // Live readers may inspect resident facts without triggering an entire region generation.
        public bool TryResidentCell(int index,int col,int row,out RegionCell cell){
            cell=null;if(!data.TryGetValue(index,out var d)||col<0||row<0||col>=Plan.cellColumns||row>=Plan.cellRows)return false;
            cell=d.cells[row*Plan.cellColumns+col];return true;
        }
        public bool TryCell(Vector3 p,out int index,out RegionCell cell)
        {cell=null;if(!Plan.Coordinates(p,out index,out int col,out int row))return false;cell=LoadFacts(index).cells[row*Plan.cellColumns+col];return true;}
        public void Observe(Vector3 position)
        {
            if(!Plan.Coordinates(position,out int index,out _,out _))return;
            bool changed=CurrentRegion!=index||wanted.Count==0;CurrentRegion=index;
            if(!Memory.visited[index]){Memory.visited[index]=true;if(fog.TryGetValue(index,out var cloud))cloud.SetActive(false);Save();}
            if(!changed)return;
            var r=Plan.regions[index];wanted=new HashSet<int>();
            foreach(var other in Plan.regions)if(Mathf.Abs(other.x-r.x)<=profile.prepareRadius&&Mathf.Abs(other.z-r.z)<=profile.prepareRadius)wanted.Add(other.index);
            foreach(int n in wanted)if(!visuals.ContainsKey(n)&&building!=n&&suspended!=n&&!pending.Contains(n))pending.Enqueue(n);
            foreach(int old in visuals.Keys.ToArray())if(!wanted.Contains(old)&&old!=revisit)DropVisual(old);
        }
        void DropVisual(int index){
            if(!visuals.TryGetValue(index,out var root))return;
            root.SetActive(false);Destroy(root);visuals.Remove(index);data.Remove(index);VisualRevision++;
        }
        internal void RevisitKnownCell(Vector3? focus,SandboxChartData chart){
            int next=-1;
            if(focus.HasValue&&chart!=null&&chart.Contains(focus.Value)&&Plan.Coordinates(focus.Value,out int ri,out _,out _))next=ri;
            if(revisit==next)return;
            int old=revisit;revisit=next;failedRevisit=-1;revisitAfter=Time.unscaledTime+.3f;
            if(old>=0&&!wanted.Contains(old))DropVisual(old);
        }
        static void DiscardPartial(GameObject root){
            // Unity doesn't send OnDestroy to components that have never been active.
            foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>(true)){
                if(!owner.transient)continue;var filter=owner.GetComponent<MeshFilter>();
                if(filter&&filter.sharedMesh){Destroy(filter.sharedMesh);owner.transient=false;}
            }
            Destroy(root);
        }
        public bool ReadyAt(Vector3 p)=>Plan.Coordinates(p,out int i,out _,out _)&&visuals.ContainsKey(i);
        public void Prioritize(Vector3 position){
            priority=Plan.Coordinates(position,out int i,out _,out _)?i:-1;
            if(priority>=0&&!visuals.ContainsKey(priority)){
                wanted.Add(priority);
                if(building!=priority&&suspended!=priority&&!pending.Contains(priority))pending.Enqueue(priority);
            }
        }
        IEnumerator BuildRegion(int index,Transform root){
            if(!data.ContainsKey(index)){
                string path=Path.Combine(SaveDirectory,Plan.regions[index].id+".json");
                if(persist&&File.Exists(path))LoadFacts(index);
                else{
                    AtlasRegionData facts=null;var generate=Field.GenerateIncremental(index,d=>facts=d);
                    while(true){bool more;using(factsMarker.Auto())more=generate.MoveNext();if(!more)break;yield return generate.Current;}
                    if(!data.ContainsKey(index))data[index]=facts;
                    if(persist&&wanted.Contains(index))WriteAtomic(path,JsonUtility.ToJson(data[index]));
                }
                yield return null;
            }
            var visual=RegionAtlasVisuals.Build(Plan,profile,data[index],Field,root);
            while(true){bool more;using(visualsMarker.Auto())more=visual.MoveNext();if(!more)break;yield return visual.Current;}
        }
        IEnumerator Prepare()
        {
            GameObject parkedRoot=null;IEnumerator parkedTask=null;
            while(true){
                bool browsing=pending.Count==0&&suspended<0;
                if(browsing&&(!PreparingRevisit||Time.unscaledTime<revisitAfter)){yield return null;continue;}
                // At most one neighbour is suspended. Resume its existing meshes and iterator rather than rebuilding it.
                bool resume=suspended>=0&&(priority==suspended||!pending.Contains(priority));
                int index=browsing?revisit:resume?suspended:pending.Dequeue();
                if(priority>=0&&index!=priority&&pending.Contains(priority)){
                    pending.Enqueue(index);var rest=pending.Where(n=>n!=priority).ToArray();pending.Clear();foreach(int n in rest)pending.Enqueue(n);index=priority;
                }
                if((!wanted.Contains(index)&&index!=revisit)||visuals.ContainsKey(index)){
                    if(resume){DiscardPartial(parkedRoot);parkedRoot=null;parkedTask=null;suspended=-1;if(!visuals.ContainsKey(index))data.Remove(index);}continue;
                }building=index;
                GameObject go=null;IEnumerator task=null;
                try{if(resume){go=parkedRoot;task=parkedTask;parkedRoot=null;parkedTask=null;suspended=-1;}
                    else{go=new GameObject(Plan.regions[index].name+" ["+Plan.regions[index].id+"]");go.transform.SetParent(transform,false);go.SetActive(false);task=BuildRegion(index,go.transform);}}
                catch(Exception e){Debug.LogException(e);building=-1;if(go)DiscardPartial(go);
                    if(browsing&&!wanted.Contains(index)){failedRevisit=index;continue;}Failure=e.Message;yield break;}
                bool more=true,complete=false;int steps=0;var slice=System.Diagnostics.Stopwatch.StartNew();
                while(more){
                    if(!wanted.Contains(index)&&(index!=revisit||pending.Count>0))break;
                    if(suspended<0&&priority>=0&&priority!=index&&pending.Contains(priority)){
                        suspended=index;parkedRoot=go;parkedTask=task;break;
                    }
                    try{more=task.MoveNext();complete=!more;}catch(Exception e){
                        if(browsing&&!wanted.Contains(index))failedRevisit=index;else Failure=e.Message;
                        Debug.LogException(e);more=false;}
                    // An empty/cheap layer is a checkpoint, not an obligation to spend a whole frame waiting.
                    if(more&&(task.Current!=null||++steps>=8||slice.Elapsed.TotalMilliseconds>=3)){yield return task.Current;steps=0;slice.Restart();}}
                if(suspended==index){building=-1;continue;}
                if(Failure!=null){DiscardPartial(go);if(parkedRoot)DiscardPartial(parkedRoot);suspended=-1;building=-1;yield break;}
                if(complete&&(wanted.Contains(index)||index==revisit)){using(activateMarker.Auto()){visuals[index]=go;VisualRevision++;go.SetActive(true);}}else{DiscardPartial(go);data.Remove(index);}
                building=-1;yield return null;
            }
        }
        void CreateFog()
        {
            if(useLocalVisibility||!profile.discoveryFog||profile.discoveryOverlay||!fogMaterial)return;
            foreach(var r in Plan.regions){var m=new AtlasMesh();float w=Plan.Width,d=Plan.Depth;var origin=r.origin+Vector3.up*45;
                m.Quad(origin+new Vector3(-1,0,-1),origin+new Vector3(-1,0,d+1),origin+new Vector3(w+1,0,d+1),origin+new Vector3(w+1,0,-1));
                var go=m.Build("未探明地区 "+r.id,transform,fogMaterial);go.layer=31;go.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;fog[r.index]=go;go.SetActive(!Memory.visited[r.index]);}
        }
        public void SetPlaceState(string id,string state)
        {
            if(!Plan.sites.Any(s=>s.id==id))throw new ArgumentException("未知地点身份。");
            var entry=Memory.placeChanges.Find(p=>p.placeId==id);if(entry==null){entry=new AtlasPlaceChange{placeId=id};Memory.placeChanges.Add(entry);}entry.state=state;Save();
        }
        public bool KnowsRoute(int leg,int choice)=>Memory.knownRoutes.Contains(Plan.legs[leg].id+":"+choice);
        public void RecordRouteObservation(int leg,int choice)
        {if(leg<0||leg>=Plan.legs.Length||choice<0||choice>2)throw new ArgumentOutOfRangeException();string id=Plan.legs[leg].id+":"+choice;
            if(!Memory.knownRoutes.Contains(id)){Memory.knownRoutes.Add(id);Save();}}
        public bool IsKnown(int region,int col,int row)=>knownCells.Contains((region,col,row))||!Memory.localizedKnowledge&&Memory.visited[region];
        public static bool InRevealCone(Vector3 point,Vector3 origin,float radius,Vector3 forward,float angle){
            var delta=point-origin;float distance=delta.magnitude;
            return distance<=radius&&(distance<.001f||Vector3.Dot(delta/distance,forward.normalized)>=Mathf.Cos(angle*.5f*Mathf.Deg2Rad));
        }
        public void Reveal(Vector3 center,float radius,Vector3? beamDirection=null,float beamAngle=180){
            if(!useLocalVisibility||!Plan.Coordinates(center,out int index,out int col,out int row))return;
            int reach=Mathf.CeilToInt(radius/(Plan.hexRadius*1.5f))+2;
            foreach(var r in Plan.regions){if(!data.ContainsKey(r.index)||Vector2.Distance(new Vector2(r.origin.x+Plan.Width*.5f,r.origin.z+Plan.Depth*.5f),new Vector2(center.x,center.z))>Mathf.Max(Plan.Width,Plan.Depth)+radius)continue;
                int localCol=col+(Plan.regions[index].x-r.x)*Plan.cellColumns,localRow=row+(Plan.regions[index].z-r.z)*Plan.cellRows;
                for(int z=Mathf.Max(0,localRow-reach);z<=Mathf.Min(Plan.cellRows-1,localRow+reach);z++)for(int x=Mathf.Max(0,localCol-reach);x<=Mathf.Min(Plan.cellColumns-1,localCol+reach);x++){
                    // Knowledge only grows. Avoid redoing positions, terrain reads and beam tests
                    // for cells already recorded, including overlap between head and carriage views.
                    if(knownCells.Contains((r.index,x,z)))continue;
                    var p=Plan.CellPosition(r.index,x,z,0);if(new Vector2(p.x-center.x,p.z-center.z).sqrMagnitude>radius*radius)continue;
                    if(beamDirection.HasValue){p.y=data[r.index].cells[z*Plan.cellColumns+x].height+.1f;if(!InRevealCone(p,center,radius,beamDirection.Value,beamAngle))continue;}
                    if(knownCells.Add((r.index,x,z)))Memory.knownCells.Add(r.index+":"+x+":"+z);
                }
            }
        }
        public void Save(){using(saveMarker.Auto()){
            SandboxSessionMemory.Save(this);
            if(persist&&Memory!=null)WriteAtomic(Path.Combine(SaveDirectory,"journey.json"),JsonUtility.ToJson(Memory,true));
        }}
        public static void WriteAtomic(string path,string text)
        {Directory.CreateDirectory(Path.GetDirectoryName(path));string temporary=path+".tmp";File.WriteAllText(temporary,text);if(File.Exists(path))File.Replace(temporary,path,path+".bak");else File.Move(temporary,path);}
        void OnApplicationQuit(){Save();}
    }
}
