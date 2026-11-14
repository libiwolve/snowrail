using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Snowrail.Map.Presentation
{
    [DefaultExecutionOrder(100)]
    public sealed class PcgTrainJourneyCamera : MonoBehaviour
    {
        public PcgTrainJourney journey;
        [Tooltip("独立线路场景：由实际运行的头车提供位置。")] public Transform alternateHead;
        public PcgTrainJourneyProfile alternateView;
        public Camera observer;
        [Range(0,1)] public float zoom;
        public bool allowInput=true;
        [Tooltip("右键拖动查看沙盘；Home 回到列车。仅改变镜头，不移动地图或列车。")]
        public bool allowPan=true;
        [Tooltip("O 切换完整沙盘总览，再按 O 返回原视角；Home 回到行进中的列车。")]
        public bool allowOverview=true;
        [Range(1,1.3f)] public float overviewPadding=1.06f;
        public bool ViewingOverview {get;private set;}
        public bool FollowingTrain {get;private set;}=true;
        Bounds overviewBounds;
        float regularFarClip;
        Vector3 parkedFocus;
        bool dragging;
        Vector2 lastPointer;
        Snowrail.Map.PCG.PcgMapSystem map;
        Transform Head => journey&&journey.Convoy&&journey.Convoy.cars!=null&&journey.Convoy.cars.Length>0?
            journey.Convoy.cars[0]:alternateHead;
        void Start()
        {
            if(journey&&journey.world)map=journey.world.mapSystem;
            else{
                var worlds=FindObjectsOfType<Snowrail.Map.PCG.PcgWorldBootstrap>();
                if(worlds.Length==1)map=worlds[0].mapSystem;
            }
        }
        public void FollowTrain(){LeaveOverview();FollowingTrain=true;dragging=false;}
        public bool ToggleOverview()
        {
            if(ViewingOverview){LeaveOverview();return true;}
            if(!allowOverview||!observer||!map)return false;
            bool found=false;
            // Visual layers can be siblings of the logical map service. Use the
            // existing observer bindings rather than assuming that service owns meshes.
            foreach(var detail in FindObjectsOfType<MapDetailController>()){
                if(System.Array.IndexOf(detail.observers,observer)<0)continue;
                foreach(var chunk in detail.GetComponentsInChildren<MapStreamChunk>()){
                if(string.IsNullOrEmpty(chunk.relativeFile)||!chunk.relativeFile.Contains("/Terrain/"))continue;
                if(found)overviewBounds.Encapsulate(chunk.WorldBounds);
                else{overviewBounds=chunk.WorldBounds;found=true;}
                }
            }
            if(!found){Debug.LogWarning("当前地图没有可用于总览取景的地形分块。",this);return false;}
            foreach(var support in FindObjectsOfType<PcgSandtableBase>())
                if(support.Visible&&support.WorldBounds.Intersects(overviewBounds))overviewBounds.Encapsulate(support.WorldBounds);
            regularFarClip=observer.farClipPlane;ViewingOverview=true;dragging=false;return true;
        }
        void LeaveOverview(){
            if(ViewingOverview&&observer)observer.farClipPlane=regularFarClip;
            ViewingOverview=false;
        }
        void FrameOverview(Vector3 direction)
        {
            var rotation=Quaternion.LookRotation(-direction.normalized,Vector3.up);
            var extent=overviewBounds.extents;
            var right=rotation*Vector3.right;var up=rotation*Vector3.up;var forward=rotation*Vector3.forward;
            float width=ProjectedExtent(right,extent),height=ProjectedExtent(up,extent),depth=ProjectedExtent(forward,extent);
            float size=Mathf.Max(height,width/Mathf.Max(.01f,observer.aspect))*Mathf.Max(1,overviewPadding);
            float distance=Mathf.Max(size*2.6f,depth+observer.nearClipPlane+1);
            observer.orthographic=true;observer.orthographicSize=Mathf.Max(1,size);
            observer.farClipPlane=Mathf.Max(regularFarClip,distance+depth+1);
            observer.transform.SetPositionAndRotation(overviewBounds.center+direction.normalized*distance,rotation);
        }
        static float ProjectedExtent(Vector3 axis,Vector3 extent)=>
            Mathf.Abs(axis.x)*extent.x+Mathf.Abs(axis.y)*extent.y+Mathf.Abs(axis.z)*extent.z;
        public void PanBy(Vector3 displacement)
        {
            if(ViewingOverview)return;
            if(displacement.sqrMagnitude<.00000001f)return;
            if(FollowingTrain){
                var head=Head;
                if(!head)return;
                parkedFocus=head.position;FollowingTrain=false;
            }
            parkedFocus+=new Vector3(displacement.x,0,displacement.z);
            if(map&&map.Data!=null){
                var data=map.Data;
                var local=map.Root.InverseTransformPoint(parkedFocus);
                var first=data.Cells[0];
                // Keep the focus on the actual odd-row grid; do not hardcode P1 dimensions.
                local.x=Mathf.Clamp(local.x,first.X,first.X+(data.Cols-1)*data.CellW);
                local.z=Mathf.Clamp(local.z,first.Z,first.Z+(data.Rows-1)*data.CellW*.8660254f);
                // Use the same prepared surface as the visible world, including raised terrain.
                if(map.TryGetLocalSurfaceHeight(local.x,local.z,out float height))local.y=height;
                parkedFocus=map.Root.TransformPoint(local);
            }
        }
        void OnDisable(){dragging=false;LeaveOverview();}
        void OnApplicationFocus(bool focused){if(!focused)dragging=false;}
        void PointerInput(Transform head,Vector2 pointer,float scroll,bool pressed,bool held)
        {
            if(ViewingOverview)return;
            bool inside=observer.pixelRect.Contains(pointer)&&
                !(UnityEngine.EventSystems.EventSystem.current&&UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject());
            if(inside)zoom=Mathf.Clamp01(zoom-scroll);
            if(allowPan&&inside&&pressed){dragging=true;lastPointer=pointer;}
            if(dragging&&allowPan&&held){
                var plane=new Plane(Vector3.up,FollowingTrain?head.position:parkedFocus);
                var before=observer.ScreenPointToRay(lastPointer);
                var after=observer.ScreenPointToRay(pointer);
                if(plane.Raycast(before,out float oldDistance)&&plane.Raycast(after,out float newDistance))
                    PanBy(before.GetPoint(oldDistance)-after.GetPoint(newDistance));
                lastPointer=pointer;
            }else dragging=false;
        }
        void LateUpdate()
        {
            if(!observer)return;
            Transform head=Head;
            var profile=journey?journey.profile:alternateView;
            if(!head||!profile)return;
#if ENABLE_INPUT_SYSTEM
            var mouse=Mouse.current;
            if(allowInput&&mouse!=null){
                PointerInput(head,mouse.position.ReadValue(),mouse.scroll.ReadValue().y*.001f,
                    mouse.rightButton.wasPressedThisFrame,mouse.rightButton.isPressed);
            }else dragging=false;
            if(allowInput&&Keyboard.current!=null&&Keyboard.current.homeKey.wasPressedThisFrame)FollowTrain();
            if(allowInput&&Keyboard.current!=null&&Keyboard.current.oKey.wasPressedThisFrame)ToggleOverview();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if(allowInput){
                PointerInput(head,Input.mousePosition,Input.mouseScrollDelta.y*.12f,
                    Input.GetMouseButtonDown(1),Input.GetMouseButton(1));
                if(Input.GetKeyDown(KeyCode.Home))FollowTrain();
                if(Input.GetKeyDown(KeyCode.O))ToggleOverview();
            }else dragging=false;
#endif
            if(ViewingOverview){FrameOverview(profile.viewDirection);return;}
            float size=Mathf.Lerp(profile.nearSize,profile.farSize,zoom);
            Vector3 focus=FollowingTrain?head.position:parkedFocus;
            observer.orthographic=true;observer.orthographicSize=size;
            observer.transform.position=focus+profile.viewDirection.normalized*size*2.6f;
            observer.transform.LookAt(focus);
        }
    }
}
