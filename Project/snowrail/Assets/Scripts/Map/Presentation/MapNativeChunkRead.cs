using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    // One owner per bundle; cancellation detaches the consumer, not an engine operation mid-read.
    internal sealed class MapNativeChunkRead : IDisposable
    {
        static readonly HashSet<string> claimed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly string path;
        readonly MapNativeChunkCatalog.Entry entry;
        readonly IDisposable reservation;
        AssetBundle bundle;
        bool disposed,inFlight;
        public bool Ready {get;private set;}
        public Mesh Mesh {get;private set;}
        public string Error {get;private set;}
        public bool ReadingAsset {get;private set;}
        public static event Action<string,string> Observed;
        void Note(string phase)=>Observed?.Invoke(entry.relativeFile,phase);

        MapNativeChunkRead(string path,MapNativeChunkCatalog.Entry entry,IDisposable reservation){this.path=path;this.entry=entry;this.reservation=reservation;}
        public static MapNativeChunkRead TryStart(MapNativeChunkCatalog.Entry entry,IDisposable reservation=null)
        {
            try{
            if(string.IsNullOrEmpty(entry.bundleFile)||Path.GetFileName(entry.bundleFile)!=entry.bundleFile||entry.bundleFile=="."||entry.bundleFile==".."||entry.crc==0)
                throw new InvalidDataException("Invalid local bundle entry");
            string path=Path.Combine(Application.streamingAssetsPath,"NativeMapMeshes",entry.bundleFile);
            if(!claimed.Add(path)){reservation?.Dispose();return null;}
            var r=new MapNativeChunkRead(path,entry,reservation);
            try{
                var op=AssetBundle.LoadFromFileAsync(path,entry.crc);
                if(op==null)throw new IOException("No bundle request");
                r.inFlight=true;op.completed+=_=>r.Opened(op);r.Note("requested");return r;
            }catch{claimed.Remove(path);throw;}
            }catch{reservation?.Dispose();throw;}
        }
        void Opened(AssetBundleCreateRequest op)
        {
            inFlight=false;
            try{
                bundle=op.assetBundle;
                if(disposed){Close();return;}
                if(!bundle)throw new IOException("Could not open verified bundle: "+entry.bundleFile);
                var read=bundle.LoadAssetAsync<Mesh>(entry.meshName);
                if(read==null)throw new IOException("Missing mesh request");
                inFlight=true;ReadingAsset=true;read.completed+=_=>Loaded(read);Note("asset-start");
            }catch(Exception e){Error=e.Message;Ready=true;if(disposed)Close();}
        }
        void Loaded(AssetBundleRequest op)
        {
            inFlight=false;
            if(disposed){Close();return;}
            try{
                Mesh=op.asset as Mesh;
                if(!Mesh||Mesh.isReadable||Mesh.vertexCount!=entry.vertices||Mesh.subMeshCount!=1||Mesh.GetIndexCount(0)!=entry.indices||Mesh.bounds!=entry.nearBounds)
                    throw new InvalidDataException("Unexpected native mesh layout: "+entry.meshName);
            }catch(Exception e){Error=e.Message;}
            Ready=true;
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;Note(Ready?"release":"cancel");
            if(!inFlight)Close();
        }
        void Close()
        {
            Mesh=null;
            if(bundle){
                var unload=bundle.UnloadAsync(true);bundle=null;
                unload.completed+=_=>{reservation?.Dispose();claimed.Remove(path);Note("closed");};
            }else{reservation?.Dispose();claimed.Remove(path);Note("closed");}
        }
    }
}
