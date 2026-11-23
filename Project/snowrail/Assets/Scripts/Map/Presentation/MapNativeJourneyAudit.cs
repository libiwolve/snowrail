using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    internal sealed class MapNativeJourneyAudit : IDisposable
    {
        readonly Dictionary<string,MapStreamChunk> chunks=new Dictionary<string,MapStreamChunk>();
        readonly Dictionary<string,MapStreamController> layers=new Dictionary<string,MapStreamController>();
        readonly HashSet<string> shown=new HashSet<string>();
        readonly HashSet<string> pictured=new HashSet<string>();
        readonly List<string> log=new List<string>();
        readonly string folder;readonly PcgTrainJourney journey;
        MapNativeChunkRead delayedCancel;
        string assetCancelKey;
        int outstanding,cancels;
        public bool AllClosed=>outstanding==0;
        public MapNativeJourneyAudit(MapStreamController[] streams,string folder,PcgTrainJourney journey)
        {
            this.folder=folder;this.journey=journey;
            foreach(var s in streams)if(s.profile.nativeMeshes)
                foreach(var c in s.chunks)if(s.profile.nativeMeshes.Find(c.relativeFile)!=null){chunks.Add(c.relativeFile,c);layers.Add(c.relativeFile,s);}
            if(chunks.Count!=2)throw new InvalidOperationException("Expected two catalogued real chunks.");
            MapNativeChunkRead.Observed+=Event;
            var keys=chunks.Keys.OrderBy(k=>k,StringComparer.Ordinal).ToArray();assetCancelKey=keys[1];
            // Two direct cancellation controls; the normal stream must subsequently load each chunk on its own.
            MapNativeChunkRead.TryStart(layers[keys[0]].profile.nativeMeshes.Find(keys[0])).Dispose();
            delayedCancel=MapNativeChunkRead.TryStart(layers[keys[1]].profile.nativeMeshes.Find(keys[1]));
            if(delayedCancel==null)throw new InvalidOperationException("Expected fresh bundle owner.");
        }
        void Event(string key,string phase)
        {
            if(phase=="requested")outstanding++;
            if(phase=="closed")outstanding--;
            if(phase=="cancel")cancels++;
            Record(key,phase);
            if(phase=="asset-start"&&key==assetCancelKey&&delayedCancel!=null){
                var r=delayedCancel;delayedCancel=null;r.Dispose();
            }
        }
        void Record(string key,string phase)=>log.Add(FormattableString.Invariant($"{Time.frameCount},{Time.realtimeSinceStartupAsDouble:F4},{journey.Convoy.Progress:F3},{key},{phase}"));
        public void ObserveDraw()
        {
            foreach(var pair in chunks){
                if(!pair.Value.NativeRenderer)continue;
                if(pair.Value.NearVisible&&shown.Add(pair.Key))Record(pair.Key,"main-near-enabled");
                if(pictured.Contains(pair.Key))continue;
                Capture(pair.Key,pair.Value,layers[pair.Key].detail);
                pictured.Add(pair.Key);Record(pair.Key,"aux-native-pixels");
            }
        }
        void Capture(string key,MapStreamChunk chunk,MapDetailController detail)
        {
            var renderer=chunk.NativeRenderer;var oldCameras=detail.observers;int oldLayer=renderer.gameObject.layer;
            var go=new GameObject("Native chunk pixel audit");var cam=go.AddComponent<Camera>();cam.enabled=true;
            var rt=new RenderTexture(1280,720,24);rt.Create();cam.targetTexture=rt;
            cam.orthographic=true;cam.orthographicSize=22;cam.cullingMask=1<<30;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;
            var center=renderer.bounds.center;cam.transform.position=center+new Vector3(10,50,-40);cam.transform.LookAt(center);
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);var prev=RenderTexture.active;
            try{
                renderer.gameObject.layer=30;detail.observers=oldCameras.Concat(new[]{cam}).ToArray();detail.Refresh();
                byte[] Read(){cam.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();return image.GetRawTextureData<byte>().ToArray();}
                renderer.forceRenderingOff=true;var blank=Read();renderer.forceRenderingOff=false;var visible=Read();
                int changed=0;for(int i=0;i<visible.Length;i+=3)if(visible[i]!=blank[i]||visible[i+1]!=blank[i+1]||visible[i+2]!=blank[i+2])changed++;
                if(!chunk.NearVisible||changed<30)throw new Exception("No native mesh pixels: "+key+" changed="+changed);
                string name=Path.GetFileNameWithoutExtension(key);
                File.WriteAllBytes(Path.Combine(folder,name+"-isolated.png"),image.EncodeToPNG());
                File.WriteAllText(Path.Combine(folder,name+"-pixels.txt"),"Only target renderer changed; different pixels="+changed+". Diagnostic camera centered on resident mesh, not main train view.");
            }finally{
                detail.observers=oldCameras;renderer.forceRenderingOff=false;renderer.gameObject.layer=oldLayer;
                detail.Refresh();cam.enabled=false;cam.targetTexture=null;RenderTexture.active=prev;rt.Release();
                UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(image);UnityEngine.Object.Destroy(go);
            }
        }
        public void Verify()
        {
            if(outstanding!=0||cancels<2||delayedCancel!=null||pictured.Count!=2||layers.Values.Any(s=>s.NativeInstalls<1)||chunks.Values.Any(c=>c.Resident))
                throw new Exception("Incomplete native bundle cancellation, install, presentation or release.");
        }
        public void Dispose()
        {
            MapNativeChunkRead.Observed-=Event;
            File.WriteAllLines(Path.Combine(folder,"native-events.csv"),new[]{"frame,seconds,headS,chunk,phase"}.Concat(log));
        }
    }
}
