using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [DefaultExecutionOrder(150)]
    public sealed class PcgExplorationJourney : MonoBehaviour
    {
        public PcgWorldBootstrap world;
        public PcgTrainJourneyCamera mapView;
        public PcgExplorationFogProfile profile;
        public string Failure {get;private set;}
        public string SavePath {get;private set;}
        public string WorldKey {get;private set;}
        public int LastHeadCell {get;private set;}=-1;
        public int MapRenders {get;private set;}
        PcgMapSystem map;
        byte[] state;
        Material material;
        Mesh triangle;
        Texture2D known,elevation;
        int textureRevision=-1,savedRevision;
        float nextSave;
        bool ready,canSave;
        UniversalAdditionalCameraData cameraData;
        CameraOverrideOption priorDepth;

        void Start()
        {
            try
            {
                if(!profile||!world||!world.IsReady||!mapView||!mapView.observer)throw new InvalidOperationException("探索旅程缺少已验证的世界或沙盘相机。");
                profile.Validate();map=world.mapSystem;
                WorldKey=string.Join("|","exploration-1",map.Cols,map.Rows,world.expectedTerrainRevision,world.expectedCurveHash,
                    world.expectedStationHash,world.expectedLandscapeFingerprint,world.expectedPlaceFingerprint,world.expectedBranchFingerprint,
                    world.Locations?.SurfaceRevision);
                string root=Application.persistentDataPath;
#if UNITY_EDITOR
                string evidence=Environment.GetEnvironmentVariable("SNOWRAIL_FOG_PROOF");
                if(!string.IsNullOrEmpty(evidence)&&Path.IsPathRooted(evidence))root=evidence;
#endif
                var keyHash=PcgPlaceSource.Hash(System.Text.Encoding.UTF8.GetBytes(WorldKey));
                SavePath=Path.Combine(root,"SnowrailExploration",keyHash,profile.saveSlot+".bin");
                state=new byte[checked(map.Cols*map.Rows)];
                if(profile.persistent){
                    try{var old=PcgExplorationFile.Read(SavePath,WorldKey,state.Length);if(old!=null)map.MergeExploration(old);canSave=true;}
                    catch(Exception e){Debug.LogWarning("无法读入探索记录，本次仅在内存中开图，原文件保留："+e.Message);}
                }
                savedRevision=map.ExplorationRevision;nextSave=Time.unscaledTime+profile.checkpointSeconds;
                known=new Texture2D(map.Cols,map.Rows,TextureFormat.R8,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                material=new Material(profile.overlayShader);
                material.SetTexture("_Known",known);material.SetColor("_Unknown",profile.unknownColor);
                var first=map.Data.Cells[0];float step=map.Data.CellW;
                material.SetVector("_Grid",new Vector4(first.X,first.Z,step,step*.8660254f));
                material.SetVector("_Size",new Vector4(map.Cols,map.Rows,0,0));
                elevation=PcgFogSurface.Build(map,material);
                triangle=new Mesh{name="探索遮罩"};triangle.vertices=new[]{new Vector3(-1,-1),new Vector3(3,-1),new Vector3(-1,3)};
                triangle.triangles=new[]{0,1,2};triangle.bounds=new Bounds(Vector3.zero,Vector3.one*10000);
                cameraData=mapView.observer.GetUniversalAdditionalCameraData();priorDepth=cameraData.requiresDepthOption;
                cameraData.requiresDepthTexture=true;ready=true;
                CameraCaptureBridge.AddCaptureAction(mapView.observer,Draw);
            }
            catch(Exception e){Failure=e.Message;Debug.LogError("[探索旅程] "+e);enabled=false;}
        }
        void OnEnable(){if(ready)CameraCaptureBridge.AddCaptureAction(mapView.observer,Draw);}
        void LateUpdate()
        {
            if(!ready)return;
            var convoy=mapView.journey?mapView.journey.Convoy:null;
            var head=convoy&&convoy.cars.Length>0?convoy.cars[0]:mapView.alternateHead;
            if(head){
                var p=map.Root.InverseTransformPoint(head.position);
                if(map.TryGetSurfaceCell(p.x,p.z,out int id)&&id!=LastHeadCell)
                {LastHeadCell=id;map.RevealAround(map.HexOf(id),profile.revealRadius);}
            }
            if(Time.unscaledTime>=nextSave){Checkpoint();nextSave=Time.unscaledTime+profile.checkpointSeconds;}
        }
        void Draw(RenderTargetIdentifier color,CommandBuffer commands)
        {
            if(!ready)return;
            if(textureRevision!=map.ExplorationRevision){
                map.CopyExploration(state);known.LoadRawTextureData(state);known.Apply(false,false);textureRevision=map.ExplorationRevision;}
            material.SetMatrix("_WorldToMap",map.Root.worldToLocalMatrix);
            MapRenders++;
            commands.SetRenderTarget(color,RenderBufferLoadAction.Load,RenderBufferStoreAction.Store);
            commands.DrawMesh(triangle,Matrix4x4.identity,material,0,0);
        }
        public void Checkpoint()
        {
            if(!ready||!canSave||savedRevision==map.ExplorationRevision)return;
            try{map.CopyExploration(state);PcgExplorationFile.Save(SavePath,WorldKey,state);savedRevision=map.ExplorationRevision;}
            catch(Exception e){canSave=false;Debug.LogError("探索记录保存失败，保留已有存档："+e.Message);}
        }
        void OnApplicationQuit()=>Checkpoint();
        void OnDisable(){if(ready&&mapView)CameraCaptureBridge.RemoveCaptureAction(mapView.observer,Draw);Checkpoint();}
        void OnDestroy()
        {
            if(cameraData)cameraData.requiresDepthOption=priorDepth;
            if(triangle)Destroy(triangle);if(material)Destroy(material);if(known)Destroy(known);if(elevation)Destroy(elevation);
        }
    }
}
