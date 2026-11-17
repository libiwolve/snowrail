using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace Snowrail.Map.Presentation
{
    /// <summary>Presentation only: all observers share the same patches and never change world data.</summary>
    public sealed class MapDetailController : MonoBehaviour
    {
        public static readonly Unity.Profiling.ProfilerMarker CameraMarker=new Unity.Profiling.ProfilerMarker("Snowrail.Map.CameraDetail");
        public MapDetailProfile profile;
        [Tooltip("Enable when the streaming controller refreshes this component each frame.")]
        public bool refreshedByStreaming;
        public Camera[] observers = new Camera[0];
        public Transform[] detailFoci = new Transform[0];
        public MapDetailPatch[] patches = new MapDetailPatch[0];
        public uint DemandRevision {get;private set;}
        public int NearCount { get; private set; }
        public int FarCount { get; private set; }
        public int LastCameraPatchEvaluations { get; private set; }
        public int LastRefreshProjectionCacheHits { get; private set; }
        public int LastCameraProjectionCacheHits { get; private set; }
#if UNITY_EDITOR
        public static bool DisableProjectionCacheForAudit;
#endif
        readonly Dictionary<Camera,bool[]> cameraNear=new Dictionary<Camera,bool[]>();
        readonly Dictionary<Camera,ViewCache> projectionCaches=new Dictionary<Camera,ViewCache>();
        readonly List<ViewCache> views=new List<ViewCache>();
        readonly List<Vector3> focusPositions=new List<Vector3>();
        // Only the perspective view needs the side-plane guard. Near-plane crossings
        // make a centre-based projected sphere arbitrarily wide even far offscreen.
        readonly Dictionary<Camera,Plane[]> perspectivePlanes=new Dictionary<Camera,Plane[]>();
        View Snapshot(Camera c)
        {
            Plane[] planes=null;
            if(!c.orthographic){
                if(!perspectivePlanes.TryGetValue(c,out planes))perspectivePlanes.Add(c,planes=new Plane[6]);
                GeometryUtility.CalculateFrustumPlanes(c,planes);
            }
            return new View(c,profile,planes);
        }
        ViewCache BeginView(Camera camera)
        {
            if(!projectionCaches.TryGetValue(camera,out var cache))projectionCaches.Add(camera,cache=new ViewCache());
            cache.Begin(Snapshot(camera),patches.Length);
            return cache;
        }

        readonly struct ProjectionResult
        {
            public readonly bool visible,near;
            public readonly float weight;
            public ProjectionResult(View view,Bounds bounds,bool wasNear)
            {view.Evaluate(bounds,wasNear,out visible,out near,out weight);}
        }

        // Reuse a result only while ALL inputs are exactly equal, including the
        // patch identity and live bounds. This is not a once-per-frame cache.
        sealed class ViewCache
        {
            struct Entry
            {
                public uint generation;
                public MapDetailPatch patch;
                public Bounds bounds;
                public bool wasNear;
                public ProjectionResult result;
            }
            View view;
            Entry[] entries=System.Array.Empty<Entry>();
            uint generation;
            public int Hits {get;private set;}
            public void Begin(View next,int count)
            {
                Hits=0;
                if(generation==0 || !view.SameAs(next))
                {
                    if(++generation==0){System.Array.Clear(entries,0,entries.Length);generation=1;}
                }
                if(entries.Length!=count)entries=new Entry[count];
                view=next;
            }
            public ProjectionResult Evaluate(int index,MapDetailPatch patch,Bounds bounds,bool wasNear)
            {
#if UNITY_EDITOR
                if(DisableProjectionCacheForAudit || MapCameraProjection.UseNativeForAudit)
                    return new ProjectionResult(view,bounds,wasNear);
#endif
                ref var entry=ref entries[index];
                if(entry.generation==generation && ReferenceEquals(entry.patch,patch) && entry.bounds.Equals(bounds) &&
                    (view.BlendsForest || entry.wasNear==wasNear))
                {Hits++;return entry.result;}
                var result=new ProjectionResult(view,bounds,wasNear);
                entry=new Entry{generation=generation,patch=patch,bounds=bounds,wasNear=wasNear,result=result};
                return result;
            }
        }

        // Keep the native projection (also works with custom matrices). The rest
        // of the camera state stays constant during this synchronous traversal.
        readonly struct View
        {
            readonly MapCameraProjection projection;
            readonly Matrix4x4 cullingMatrix;
            readonly bool ortho;
            readonly bool blendForest;
            readonly Plane[] planes;
            readonly float clipNear,clipFar,aspect,size,tangent,pixelScale,enter,leave;
            public bool BlendsForest=>blendForest;
            public View(Camera c,MapDetailProfile p,Plane[] planes)
            {
                this.planes=planes;
                projection=new MapCameraProjection(c); ortho=c.orthographic; size=c.orthographicSize;
                cullingMatrix=c.cullingMatrix;
                tangent=ortho?0:Mathf.Tan(c.fieldOfView*Mathf.Deg2Rad*.5f);
                clipNear=c.nearClipPlane;clipFar=c.farClipPlane;aspect=Mathf.Max(.001f,c.aspect);
                pixelScale=p.referenceTreeHeight*c.pixelHeight;
                enter=p.enterNearPixels;leave=Mathf.Min(p.leaveNearPixels,enter);
                blendForest=p.blendForestRepresentations;
            }
            public bool SameAs(View other) => projection.SameAs(other.projection) && cullingMatrix.Equals(other.cullingMatrix) &&
                ortho==other.ortho && blendForest==other.blendForest && clipNear==other.clipNear && clipFar==other.clipFar &&
                aspect==other.aspect && size==other.size && tangent==other.tangent && pixelScale==other.pixelScale &&
                enter==other.enter && leave==other.leave;
            public void Evaluate(Bounds bounds,bool wasNear,out bool visible,out bool near)
            {Evaluate(bounds,wasNear,out visible,out near,out _);}
            public void Evaluate(Bounds bounds,bool wasNear,out bool visible,out bool near,out float weight)
            {
                visible=near=false;weight=0;
                if(planes!=null&&!GeometryUtility.TestPlanesAABB(planes,bounds))return;
                var point=projection.Viewport(bounds.center);float radius=bounds.extents.magnitude;
                if(point.z+radius<clipNear||point.z-radius>clipFar)return;
                float half=ortho?size:tangent*Mathf.Max(clipNear,point.z-radius);
                float diameter=Mathf.Max(.001f,2*half),ry=radius/diameter,rx=ry/aspect;
                if(point.x < -rx || point.x>1+rx || point.y < -ry || point.y>1+ry)return;
                float pixels=pixelScale/diameter;
                visible=true;near=pixels>=(blendForest?leave:wasNear?leave:enter);
                weight=blendForest?Mathf.SmoothStep(0,1,Mathf.InverseLerp(leave,Mathf.Max(leave+.01f,enter),pixels)):(near?1:0);
            }
        }

        void OnEnable(){RenderPipelineManager.beginCameraRendering+=RenderCamera;}
        internal void RemoveRuntimeObserver(Camera camera)
        {
            observers=System.Array.FindAll(observers,c=>!ReferenceEquals(c,camera));
            cameraNear.Remove(camera);perspectivePlanes.Remove(camera);projectionCaches.Remove(camera);
            foreach(var patch in patches)if(patch&&patch.stream)patch.stream.ForgetCamera(camera);
        }
        void LateUpdate() { if(!refreshedByStreaming)Refresh(); }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=RenderCamera;cameraNear.Clear();perspectivePlanes.Clear();projectionCaches.Clear();views.Clear();
            foreach (var patch in patches) if (patch) patch.Show(true, true);
        }

        void RenderCamera(ScriptableRenderContext context,Camera camera)
        {
            if(!profile || System.Array.IndexOf(observers,camera)<0)return;
            using(CameraMarker.Auto())RenderCameraView(camera);
        }
        void RenderCameraView(Camera camera)
        {
            LastCameraPatchEvaluations=LastCameraProjectionCacheHits=0;
            if(!cameraNear.TryGetValue(camera,out var states) || states.Length!=patches.Length)
                cameraNear[camera]=states=new bool[patches.Length];
            bool active=camera&&camera.isActiveAndEnabled;
            var view=active?BeginView(camera):null;
            for(int i=0;i<patches.Length;i++)
            {
                var patch=patches[i];if(!patch || !patch.IsVisible || (!patch.nearRenderer&&!patch.stream) || !patch.farRenderer)continue;
                LastCameraPatchEvaluations++;
                bool near=false;float weight=0;
                if(active){var result=view.Evaluate(i,patch,patch.WorldBounds,states[i]);near=result.near;weight=result.weight;}
                states[i]=near;
                if(profile.blendForestRepresentations&&patch.stream&&patch.stream.forestInstances)
                    patch.stream.RenderForestForCamera(weight,camera,profile.forestBlendSeconds);
                else patch.RenderForCamera(near,camera);
            }
            LastCameraProjectionCacheHits=view?.Hits??0;
        }

        public void Refresh() => Refresh(null);

        // The caller consumes these bounds immediately during the same synchronous
        // streaming tick. Render callbacks still read live bounds and camera state.
        internal void Refresh(Dictionary<MapStreamChunk,Bounds> refreshedBounds)
        {
            refreshedBounds?.Clear();
            if (!profile) return;
            NearCount = FarCount = LastRefreshProjectionCacheHits = 0;
            views.Clear();focusPositions.Clear();
            foreach(var camera in observers)if(camera&&camera.isActiveAndEnabled)views.Add(BeginView(camera));
            foreach(var focus in detailFoci)if(focus)focusPositions.Add(focus.position);
            float radius2=profile.focusRadius*profile.focusRadius;
            for(int i=0;i<patches.Length;i++)
            {
                var patch=patches[i];
                if (!patch || (!patch.nearRenderer && !patch.stream) || !patch.farRenderer) continue;
                Bounds bounds = patch.WorldBounds;
                if(refreshedBounds!=null && patch.stream)refreshedBounds[patch.stream]=bounds;
                bool visible = false, near = false;
                foreach (var position in focusPositions)
                    if (DistanceSquared(bounds, position)<=radius2){visible=near=true;break;}
                foreach (var view in views)
                {
                    if(near)break;
                    var result=view.Evaluate(i,patch,bounds,patch.IsNear);
                    visible|=result.visible;near|=result.near;
                }
                if(patch.IsVisible!=visible||patch.IsNear!=(visible&&near))unchecked{DemandRevision++;}
                patch.Show(visible, near);
                if (visible) { if (near) NearCount++; else FarCount++; }
            }
            foreach(var view in views)LastRefreshProjectionCacheHits+=view.Hits;
        }

        public void EvaluateCamera(Camera camera,Bounds bounds,bool wasNear,out bool visible,out bool near,bool requireEnabled=true)
        {
            visible=near=false;
            if(!camera || (requireEnabled && !camera.enabled) || !camera.gameObject.activeInHierarchy)return;
            Snapshot(camera).Evaluate(bounds,wasNear,out visible,out near);
        }

        static float DistanceSquared(Bounds b, Vector3 p)
        {
            float x = Mathf.Max(0, Mathf.Max(b.min.x - p.x, p.x - b.max.x));
            float y = Mathf.Max(0, Mathf.Max(b.min.y - p.y, p.y - b.max.y));
            float z = Mathf.Max(0, Mathf.Max(b.min.z - p.z, p.z - b.max.z));
            return x*x + y*y + z*z;
        }
    }
}
