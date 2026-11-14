using UnityEngine;
namespace Snowrail.Map.Presentation
{
    public sealed class MapStreamChunk : MonoBehaviour
    {
        public string relativeFile;
        public long meshBytes;
        public Bounds localBounds;
        public Material material;
        public Renderer overview;
        [Tooltip("可选的共享树模型组。存在时分块读取树记录，旧地形/铁路仍读取网格。")]
        public MapForestInstanceSet forestInstances;
        public bool WantsNear { get; private set; }
        public bool Resident => mesh != null || forest != null;
        public bool Failed { get; internal set; }
        public float LastNeeded { get; internal set; }
        Bounds cachedWorldBounds, cachedLocalBounds;
        Matrix4x4 cachedMatrix;
        bool hasBounds, hasRequest;
        Transform chunkTransform;
        // The Transform belongs to this component's GameObject for its lifetime.
        // Cache only that reference; bounds still consume the live matrix below.
        Transform ChunkTransform => chunkTransform ?? (chunkTransform = transform);
        public Bounds WorldBounds
        {
            get
            {
                var matrix=ChunkTransform.localToWorldMatrix;
                if(hasBounds&&matrix.Equals(cachedMatrix)&&localBounds.Equals(cachedLocalBounds))
                    return cachedWorldBounds;
                var e=localBounds.extents;
                var extents=new Vector3(
                    Mathf.Abs(matrix.m00)*e.x+Mathf.Abs(matrix.m01)*e.y+Mathf.Abs(matrix.m02)*e.z,
                    Mathf.Abs(matrix.m10)*e.x+Mathf.Abs(matrix.m11)*e.y+Mathf.Abs(matrix.m12)*e.z,
                    Mathf.Abs(matrix.m20)*e.x+Mathf.Abs(matrix.m21)*e.y+Mathf.Abs(matrix.m22)*e.z);
                cachedWorldBounds=new Bounds(matrix.MultiplyPoint3x4(localBounds.center),extents*2);
                cachedLocalBounds=localBounds;cachedMatrix=matrix;hasBounds=true;return cachedWorldBounds;
            }
        }
        Mesh mesh;
        System.IDisposable meshOwner;
        GameObject instance;
        Renderer loadedRenderer;
        MapForestBatches forest;
        bool forestVisible;
        struct CameraBlend { public float weight, time; }
        readonly System.Collections.Generic.Dictionary<Camera,CameraBlend> forestBlend = new System.Collections.Generic.Dictionary<Camera,CameraBlend>();
        MaterialPropertyBlock overviewProperties;
        public float LastForestNearWeight { get; private set; }
        public bool NearVisible => (loadedRenderer && loadedRenderer.enabled) || forestVisible;
        internal Renderer NativeRenderer => meshOwner!=null?loadedRenderer:null;
        bool hasRenderRequest,renderNear,renderVisible,renderResident;
        bool visible;
        public void Request(bool show,bool near)
        {
            bool wanted=show&&near;
            if(hasRequest&&visible==show&&WantsNear==wanted)return;
            hasRequest=true;visible=show;WantsNear=wanted;Apply();
        }
        public void Install(Mesh loaded)=>Install(loaded,null);
        internal void Install(Mesh loaded,System.IDisposable owner)
        {
            Release();mesh=loaded;meshOwner=owner;
            instance=new GameObject("Loaded detail");instance.transform.SetParent(ChunkTransform,false);
            instance.AddComponent<MeshFilter>().sharedMesh=mesh;loadedRenderer=instance.AddComponent<MeshRenderer>();loadedRenderer.sharedMaterial=material;Apply();
        }
        internal void Install(MapForestFile data)
        {
            var loaded = new MapForestBatches(data, forestInstances);
            Release(); forest = loaded; Apply();
        }
        void Apply(){RenderForCamera(WantsNear);}
        // Loading is the union of observers/foci; each camera chooses its own representation.
        public void RenderForCamera(bool near, Camera camera=null)
        {
            LastForestNearWeight=forest!=null&&visible&&near?1:0;
            if(overviewProperties!=null&&overview){overviewProperties.SetFloat("_ForestLodNearWeight",0);overview.SetPropertyBlock(overviewProperties);}
            bool resident=Resident;
            forestVisible=forest!=null&&visible&&near;
            if(forestVisible&&camera)forest.Draw(camera,ChunkTransform);
            if(hasRenderRequest && renderNear==near && renderVisible==visible && renderResident==resident)return;
            hasRenderRequest=true;renderNear=near;renderVisible=visible;renderResident=resident;
            if(loadedRenderer)loadedRenderer.enabled=visible&&near;
            if(overview)overview.enabled=visible&&(!near||!resident);
        }
        public void RenderForestForCamera(float wantedWeight,Camera camera,float seconds)
        {
            if(!camera||!forestInstances){RenderForCamera(wantedWeight>0,camera);return;}
            bool resident=forest!=null;
            float now=Time.unscaledTime;
            if(!forestBlend.TryGetValue(camera,out var state))state=new CameraBlend{time=now,weight=0};
            float target=visible&&resident?Mathf.Clamp01(wantedWeight):0;
            // No resident geometry must always retain the complete far fallback.
            state.weight=resident?Mathf.MoveTowards(state.weight,target,Mathf.Max(0,now-state.time)/Mathf.Max(.05f,seconds)):0;
            state.time=now;forestBlend[camera]=state;LastForestNearWeight=state.weight;
            forestVisible=visible&&resident&&state.weight>0;
            if(forestVisible)forest.Draw(camera,ChunkTransform,state.weight);
            if(overview){
                if(overviewProperties==null){overviewProperties=new MaterialPropertyBlock();overview.GetPropertyBlock(overviewProperties);}
                overviewProperties.SetFloat("_ForestLodNearWeight",state.weight);overview.SetPropertyBlock(overviewProperties);
                overview.enabled=visible&&state.weight<1;
            }
            hasRenderRequest=false;
        }
        public void Release()
        {
            if(instance){instance.SetActive(false);Destroy(instance);}
            if(meshOwner!=null){meshOwner.Dispose();meshOwner=null;}else if(mesh)Destroy(mesh);
            instance=null;loadedRenderer=null;mesh=null;forest=null;forestVisible=false;forestBlend.Clear();Apply();
        }
        internal void ForgetCamera(Camera camera)=>forestBlend.Remove(camera);
        void OnDestroy(){Release();}
    }
}
