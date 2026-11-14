using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
namespace Snowrail.Map.Presentation
{
    public interface IMapMeshSource { Task<MapMeshFile> Load(string path,long maxBytes); }
    public sealed class LocalMapMeshSource : IMapMeshSource
    {
        public Task<MapMeshFile> Load(string path,long maxBytes) => Task.Run(()=>MapMeshFile.Read(path,maxBytes));
    }
    /// <summary>One asynchronous read at a time, bounded residency, deterministic priority and a visible fallback.</summary>
    public sealed class MapStreamController : MonoBehaviour
    {
        public MapStreamingProfile profile;
        public MapDetailController detail;
        public MapStreamChunk[] chunks=new MapStreamChunk[0];
        public int ResidentCount => chunks.Count(c=>c&&c.Resident);
        public long ResidentBytes => chunks.Where(c=>c&&c.Resident).Sum(c=>c.meshBytes);
        public bool Loading => pending!=null||forestPending!=null||upload!=null||nativeRead!=null;
        public int SelectionPasses {get;private set;}
        public int SelectionReuses {get;private set;}
        public int Loads {get;private set;}
        public int Releases {get;private set;}
        public int Errors {get;private set;}
        public double LastUploadStepMilliseconds {get;private set;}
        public string LastUploadStepDescription {get;private set;}
        public string PeakUploadStepDescription {get;private set;}
        public int SlowUploadSteps {get;private set;}
        public double LastTickMilliseconds {get;private set;}
        public double LastDetailMilliseconds {get;private set;}
        public double LastSelectionMilliseconds {get;private set;}
        public double LastReleaseMilliseconds {get;private set;}
        public double LastTransferMilliseconds {get;private set;}
        public double PeakUploadStepMilliseconds {get;private set;}
        public IMapMeshSource Source {get;set;} = new LocalMapMeshSource();
        Task<MapMeshFile> pending;
        Task<MapForestFile> forestPending;
        MapStreamChunk target;
        MapMeshUpload upload;
        MapNativeChunkRead nativeRead;
        readonly MapMeshReservations nativeReservations=new MapMeshReservations();
        public long NativeReservedBytes=>nativeReservations.Bytes;
        public int NativeReservedCount=>nativeReservations.Count;
        // Resident legacy meshes plus native reads/residents/pending unloads; excludes engine overhead.
        public long AccountedBytes=>NativeReservedBytes+chunks.Where(c=>c&&c.Resident&&!c.NativeRenderer).Sum(c=>c.meshBytes);
        public int AccountedCount=>NativeReservedCount+chunks.Count(c=>c&&c.Resident&&!c.NativeRenderer);
        readonly HashSet<MapStreamChunk> useOriginal=new HashSet<MapStreamChunk>();
        public int NativeInstalls {get;private set;}
        struct Candidate { public MapStreamChunk chunk; public int rank; public float distance; }
        readonly List<Candidate> wanted=new List<Candidate>();
        readonly HashSet<MapStreamChunk> selected=new HashSet<MapStreamChunk>();
        readonly Dictionary<MapStreamChunk,Bounds> refreshedBounds=new Dictionary<MapStreamChunk,Bounds>();
        bool hasSelection;
        float selectionTime;
        SelectionInputs selectionInputs;
        readonly struct SelectionInputs
        {
            readonly MapStreamingProfile profile;
            readonly MapDetailController detail;
            readonly MapDetailProfile detailProfile;
            readonly MapStreamChunk[] chunks;
            readonly MapDetailPatch[] patches;
            readonly uint demandRevision;
            readonly int countLimit,byteLimit,errors;
            readonly float prefetch,ratio,focusRadius,referenceHeight,enterPixels;
            public SelectionInputs(MapStreamController owner)
            {
                profile=owner.profile;detail=owner.detail;detailProfile=detail.profile;
                chunks=owner.chunks;patches=detail.patches;demandRevision=detail.DemandRevision;
                countLimit=profile.maxResidentChunks;byteLimit=profile.maxMeshMiB;errors=owner.Errors;
                prefetch=profile.prefetchRadius;ratio=profile.cameraPrefetchRatio;
                focusRadius=detailProfile.focusRadius;referenceHeight=detailProfile.referenceTreeHeight;enterPixels=detailProfile.enterNearPixels;
            }
            public bool SameAs(SelectionInputs other)=>ReferenceEquals(profile,other.profile)&&ReferenceEquals(detail,other.detail)&&
                ReferenceEquals(detailProfile,other.detailProfile)&&ReferenceEquals(chunks,other.chunks)&&ReferenceEquals(patches,other.patches)&&
                demandRevision==other.demandRevision&&countLimit==other.countLimit&&byteLimit==other.byteLimit&&errors==other.errors&&
                prefetch==other.prefetch&&ratio==other.ratio&&focusRadius==other.focusRadius&&referenceHeight==other.referenceHeight&&enterPixels==other.enterPixels;
        }
        struct Observer
        {
            public MapCameraProjection projection;
            public Vector3 position;
            public float near,far,size,tangent,pixelScale;
            public bool ortho;
            public bool Prefetch(Vector3 center,float threshold)
            {
                if(ortho&&pixelScale/Mathf.Max(.001f,2*size)<threshold)return false;
                var p=projection.Viewport(center);
                if(p.z<=near||p.z>=far||p.x<-.1f||p.x>1.1f||p.y<-.1f||p.y>1.1f)return false;
                return pixelScale/Mathf.Max(.001f,2*(ortho?size:tangent*p.z))>=threshold;
            }
        }
        readonly List<Observer> observers=new List<Observer>();
        readonly List<Vector3> focusPositions=new List<Vector3>();
        void CaptureViews()
        {
            focusPositions.Clear();observers.Clear();
            foreach(var focus in detail.detailFoci)if(focus)focusPositions.Add(focus.position);
            foreach(var c in detail.observers)
                if(c&&c.isActiveAndEnabled)observers.Add(new Observer{projection=new MapCameraProjection(c),position=c.transform.position,
                    near=c.nearClipPlane,far=c.farClipPlane,ortho=c.orthographic,size=c.orthographicSize,
                    tangent=Mathf.Tan(c.fieldOfView*Mathf.Deg2Rad*.5f),pixelScale=detail.profile.referenceTreeHeight*c.pixelHeight});
        }
        void OnEnable(){if(detail)detail.refreshedByStreaming=true;}
        void LateUpdate()
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();Tick();
            timer.Stop();LastTickMilliseconds=timer.Elapsed.TotalMilliseconds;
        }
        public void Tick()
        {
            LastUploadStepMilliseconds=0;
            LastUploadStepDescription=null;
            LastDetailMilliseconds=LastSelectionMilliseconds=LastReleaseMilliseconds=LastTransferMilliseconds=0;
            if(!profile||!detail||!detail.profile)return;
            long stage=System.Diagnostics.Stopwatch.GetTimestamp();
            detail.Refresh(refreshedBounds);
            LastDetailMilliseconds=Elapsed(stage);stage=System.Diagnostics.Stopwatch.GetTimestamp();
            long budget=Math.Max(1,profile.maxMeshMiB)*1024L*1024L;
            RefreshSelection(Time.unscaledTime,budget);
            LastSelectionMilliseconds=Elapsed(stage);stage=System.Diagnostics.Stopwatch.GetTimestamp();
            // Budget reductions also take effect immediately, before the release grace period.
            int residentCount=-1;long residentBytes=0;
            foreach(var chunk in chunks)
                if(chunk&&chunk.Resident&&!selected.Contains(chunk))
                {
                    bool expired=Time.unscaledTime-chunk.LastNeeded>=profile.releaseDelay;
                    if(!expired&&residentCount<0)ReadResidency(out residentCount,out residentBytes);
                    if(expired||residentCount>profile.maxResidentChunks||residentBytes>budget)
                    {if(residentCount>=0){residentCount--;residentBytes-=chunk.meshBytes;}Release(chunk);}
                }
            LastReleaseMilliseconds=Elapsed(stage);stage=System.Diagnostics.Stopwatch.GetTimestamp();
            if(forestPending!=null&&forestPending.IsCompleted)
            {
                try
                {
                    var payload=forestPending.GetAwaiter().GetResult();
                    if(target&&selected.Contains(target))
                    {
                        if(payload.Bytes!=target.meshBytes)throw new InvalidDataException("Forest budget metadata mismatch");
                        EvictFor(target,selected,budget);
                        var timer=System.Diagnostics.Stopwatch.StartNew();
                        target.Install(payload);Loads++;timer.Stop();
                        RecordStep(timer.Elapsed.TotalMilliseconds,target.relativeFile+" / shared tree install",0);
                    }
                }
                catch(Exception e){if(target)target.Failed=true;Errors++;Debug.LogError("Forest detail load failed: "+e.Message);}
                forestPending=null;target=null;
            }
            if(nativeRead!=null){
                if(!target||!selected.Contains(target)){nativeRead.Dispose();nativeRead=null;target=null;}
                else if(nativeRead.Ready){
                    try{
                        if(nativeRead.Error!=null)throw new InvalidDataException(nativeRead.Error);
                        EvictFor(target,selected,budget);
                        target.Install(nativeRead.Mesh,nativeRead);nativeRead=null;Loads++;NativeInstalls++;
                    }catch(Exception e){if(target.Resident)target.Release();useOriginal.Add(target);nativeRead?.Dispose();nativeRead=null;Debug.LogWarning("Using original mesh: "+e.Message);}
                    target=null;
                }
            }
            if(pending!=null&&pending.IsCompleted)
            {
                try{
                    var payload=pending.GetAwaiter().GetResult();
                    if(target&&selected.Contains(target))
                    {
                        if(payload.Bytes!=target.meshBytes)throw new InvalidDataException("Mesh budget metadata mismatch");
                        EvictFor(target,selected,budget);
                        upload=new MapMeshUpload(payload,target.name+" loaded");
                    }
                }catch(Exception e){if(target)target.Failed=true;Errors++;Debug.LogError("Map detail load failed: "+e.Message);}
                pending=null;if(upload==null)target=null;
            }
            if(upload!=null)
            {
                try
                {
                    if(!target||!selected.Contains(target)){upload.Dispose();upload=null;target=null;}
                    else
                    {
                        string description=target.relativeFile+" / "+upload.NextStage;
                        int collections=GC.CollectionCount(0);
                        var timer=System.Diagnostics.Stopwatch.StartNew();bool ready;
#if UNITY_2020_2_OR_NEWER
                        UnityEngine.Profiling.Profiler.BeginSample("MapStream.Upload."+upload.NextStage);
#endif
                        try{ready=upload.Step();}
                        finally
                        {
#if UNITY_2020_2_OR_NEWER
                            UnityEngine.Profiling.Profiler.EndSample();
#endif
                        }
                        timer.Stop();
                        RecordStep(timer.Elapsed.TotalMilliseconds,description,GC.CollectionCount(0)-collections);
                        if(ready)
                        {
                            description=target.relativeFile+" / scene install";collections=GC.CollectionCount(0);timer.Restart();
                            target.Install(upload.Take());upload.Dispose();upload=null;target=null;Loads++;timer.Stop();
                            RecordStep(timer.Elapsed.TotalMilliseconds,description,GC.CollectionCount(0)-collections);
                        }
                    }
                }
                catch(Exception e){upload?.Dispose();upload=null;if(target)target.Failed=true;target=null;Errors++;Debug.LogError("Map detail upload failed: "+e.Message);}
            }
            LastTransferMilliseconds=Elapsed(stage);stage=System.Diagnostics.Stopwatch.GetTimestamp();
            foreach(var c in chunks)if(c&&c.Resident&&!selected.Contains(c)&&Time.unscaledTime-c.LastNeeded>=profile.releaseDelay)Release(c);
            LastReleaseMilliseconds+=Elapsed(stage);
            if(Loading)return;
            MapStreamChunk next=null;
            foreach(var candidate in wanted)
                if(candidate.chunk&&selected.Contains(candidate.chunk)&&!candidate.chunk.Resident){next=candidate.chunk;break;}
            if(!next)return;
            // A released bundle remains charged until Unity finishes unloading it.
            int legacyCount=0;long legacyBytes=0;
            if((NativeReservedCount>0 || profile.nativeMeshes)&&
                !ReserveCapacity(next,selected,budget,out legacyCount,out legacyBytes))return;
            var entry=!next.forestInstances&&profile.nativeMeshes?profile.nativeMeshes.Find(next.relativeFile):null;
            if(entry!=null&&!useOriginal.Contains(next)){
                try{
                    if(entry.meshBytes!=next.meshBytes)throw new InvalidDataException("Native mesh budget mismatch");
                    var reservation=nativeReservations.TryReserve(next.meshBytes,profile.maxResidentChunks-legacyCount,budget-legacyBytes);
                    if(reservation==null)return;
                    nativeRead=MapNativeChunkRead.TryStart(entry,reservation);if(nativeRead!=null)target=next;return;
                }catch(Exception e){useOriginal.Add(next);Debug.LogWarning("Using original mesh: "+e.Message);}
            }
            try
            {
                string root=Path.GetFullPath(Path.Combine(Application.streamingAssetsPath,"WildernessChunks"));
                string path=Path.GetFullPath(Path.Combine(root,next.relativeFile));
                if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Map chunk path outside its data folder");
                target=next;
                if(next.forestInstances)
                {
                    string revision=next.forestInstances.revision;long bytes=next.meshBytes;
                    forestPending=Task.Run(()=>MapForestFile.Read(path,bytes,revision));
                }
                else
                {
                    pending=Source.Load(path,next.meshBytes);
                    if(pending==null)throw new InvalidOperationException("Map mesh source returned no task");
                }
            }
            catch(Exception e){next.Failed=true;target=null;pending=null;Errors++;Debug.LogError("Map detail request failed: "+e.Message);}

        }
        // Selection can lag only the priority ordering of an unchanged demand set.
        // Per-camera visibility/LOD, transfers and budget enforcement are never throttled.
        void RefreshSelection(float now,long budget)
        {
            var inputs=new SelectionInputs(this);
            float interval=profile.selectionRefreshSeconds;
            if(!float.IsFinite(interval))interval=0;
            interval=Mathf.Clamp(interval,0,.25f);
            if(hasSelection&&interval>0&&now>=selectionTime&&now-selectionTime<interval&&inputs.SameAs(selectionInputs))
            {
                foreach(var chunk in selected)if(chunk)chunk.LastNeeded=now;
                SelectionReuses++;return;
            }
            wanted.Clear();selected.Clear();
            CaptureViews();
            foreach(var chunk in chunks)
                if(chunk&&!chunk.Failed&&chunk.meshBytes>0)
                {
                    var bounds=refreshedBounds.TryGetValue(chunk,out var refreshed)?refreshed:chunk.WorldBounds;
                    var candidate=Priority(chunk,bounds);
                    if(candidate.rank<4)wanted.Add(candidate);
                }
            wanted.Sort((a,b)=>{int order=a.rank.CompareTo(b.rank);if(order==0)order=a.distance.CompareTo(b.distance);return order!=0?order:StringComparer.Ordinal.Compare(a.chunk.relativeFile,b.chunk.relativeFile);});
            long selectedBytes=0;
            foreach(var candidate in wanted)
            {
                var chunk=candidate.chunk;
                if(selected.Count<Math.Max(1,profile.maxResidentChunks)&&selectedBytes+chunk.meshBytes<=budget)
                {selected.Add(chunk);selectedBytes+=chunk.meshBytes;chunk.LastNeeded=now;}
            }
            selectionTime=now;selectionInputs=inputs;hasSelection=true;SelectionPasses++;
        }
        static double Elapsed(long started) => (System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        // Count live legacy meshes once per admission, never across frames. Native
        // leases include in-flight reads and pending unloads even after eviction.
        bool ReserveCapacity(MapStreamChunk next,HashSet<MapStreamChunk> selected,long budget,out int legacyCount,out long legacyBytes)
        {
            legacyCount=0;legacyBytes=0;
            foreach(var c in chunks)if(c&&c.Resident&&!c.NativeRenderer){legacyCount++;legacyBytes+=c.meshBytes;}
            bool Fits(int count,long bytes)=>count+NativeReservedCount<profile.maxResidentChunks&&bytes+NativeReservedBytes+next.meshBytes<=budget;
            if(Fits(legacyCount,legacyBytes))return true;
            foreach(var old in chunks.Where(c=>c&&c.Resident&&!selected.Contains(c)).OrderBy(c=>c.LastNeeded))
            {
                if(!old.NativeRenderer){legacyCount--;legacyBytes-=old.meshBytes;}
                Release(old);
                if(Fits(legacyCount,legacyBytes))return true;
            }
            return false;
        }
        Candidate Priority(MapStreamChunk chunk,Bounds bounds)
        {
            float focusDistance=float.PositiveInfinity,cameraDistance=float.PositiveInfinity;
            foreach(var position in focusPositions)
                focusDistance=Mathf.Min(focusDistance,bounds.SqrDistance(position));
            if(focusDistance<=detail.profile.focusRadius*detail.profile.focusRadius)
                return new Candidate{chunk=chunk,rank=0,distance=focusDistance};
            bool near=chunk.WantsNear;
            if(!near&&focusDistance<=profile.prefetchRadius*profile.prefetchRadius)
                return new Candidate{chunk=chunk,rank=2,distance=focusDistance};
            bool prefetchCamera=false;
            float threshold=detail.profile.enterNearPixels*profile.cameraPrefetchRatio;
            foreach(var observer in observers)
            {
                cameraDistance=Mathf.Min(cameraDistance,bounds.SqrDistance(observer.position));
                if(!near&&!prefetchCamera)prefetchCamera=observer.Prefetch(bounds.center,threshold);
            }
            if(near)return new Candidate{chunk=chunk,rank=1,distance=cameraDistance};
            return new Candidate{chunk=chunk,rank=prefetchCamera?3:4,distance=cameraDistance};
        }
        void RecordStep(double milliseconds,string description,int collections)
        {
            if(milliseconds>=LastUploadStepMilliseconds)
            {
                LastUploadStepMilliseconds=milliseconds;
                LastUploadStepDescription=description+"; managed collections="+collections;
            }
            if(milliseconds>PeakUploadStepMilliseconds)
            {
                PeakUploadStepMilliseconds=milliseconds;
                PeakUploadStepDescription=description+"; managed collections="+collections;
            }
            if(milliseconds>16.667)SlowUploadSteps++;
        }
        void EvictFor(MapStreamChunk next,System.Collections.Generic.HashSet<MapStreamChunk> selected,long budget)
        {
            ReadResidency(out int count,out long bytes);
            foreach(var c in chunks.Where(c=>c&&c.Resident&&!selected.Contains(c)).OrderBy(c=>c.LastNeeded))
            {if(count<profile.maxResidentChunks&&bytes+next.meshBytes<=budget)break;count--;bytes-=c.meshBytes;Release(c);}
        }
        // A synchronous release pass owns these local totals. Recount next pass
        // so external installs/releases and budget changes are still observed.
        void ReadResidency(out int count,out long bytes)
        {
            count=0;bytes=0;
            foreach(var c in chunks)if(c&&c.Resident){count++;bytes+=c.meshBytes;}
        }
        void Release(MapStreamChunk c){c.Release();Releases++;}
        void OnDisable()
        {
            hasSelection=false;wanted.Clear();selected.Clear();
            if(detail)detail.refreshedByStreaming=false;
            // In-flight IO has no Unity objects or callbacks; observe errors after disabling without installing it.
            if(pending!=null)pending.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
            if(forestPending!=null)forestPending.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
            upload?.Dispose();upload=null;
            nativeRead?.Dispose();nativeRead=null;
            pending=null;forestPending=null;target=null;foreach(var c in chunks)if(c&&c.Resident)Release(c);
        }
    }
}
