using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Editor-owned transient meshes; uses the runtime payload, decoder, uploader and configured budgets.</summary>
    internal sealed class PcgEditorMeshCache : IDisposable
    {
        readonly MapStreamingProfile budget;
        readonly Dictionary<MapStreamChunk,Mesh> meshes=new Dictionary<MapStreamChunk,Mesh>();
        readonly HashSet<MapStreamChunk> selected=new HashSet<MapStreamChunk>(),failed=new HashSet<MapStreamChunk>();
        readonly IMapMeshSource source=new LocalMapMeshSource();
        Task<MapMeshFile> pending;
        MapStreamChunk target;
        MapMeshUpload upload;
        public int Count=>meshes.Count;
        public long Bytes=>meshes.Keys.Sum(c=>c.meshBytes);
        public bool Loading=>pending!=null || upload!=null;
        public int Errors {get;private set;}
        public PcgEditorMeshCache(MapStreamingProfile budget){this.budget=budget;}
        public bool TryGet(MapStreamChunk chunk,out Mesh mesh)=>meshes.TryGetValue(chunk,out mesh);
        public void Tick(IEnumerable<MapStreamChunk> priority)
        {
            var wanted=priority.Where(c=>c && !failed.Contains(c) && c.meshBytes>0).Distinct().ToArray();
            selected.Clear();long bytes=0,maximum=Math.Max(1,budget.maxMeshMiB)*1048576L;
            foreach(var chunk in wanted)
                if(selected.Count<Math.Max(1,budget.maxResidentChunks) && bytes+chunk.meshBytes<=maximum)
                {selected.Add(chunk);bytes+=chunk.meshBytes;}
            foreach(var chunk in meshes.Keys.Where(c=>!selected.Contains(c)).ToArray())
            {Object.DestroyImmediate(meshes[chunk]);meshes.Remove(chunk);}
            if(pending!=null && pending.IsCompleted)
            {
                try
                {
                    var payload=pending.GetAwaiter().GetResult();
                    if(target && selected.Contains(target))
                    {
                        if(payload.Bytes!=target.meshBytes)throw new InvalidDataException("Editor mesh budget metadata mismatch: "+target.relativeFile);
                        upload=new MapMeshUpload(payload,"Editor preview "+target.name);
                    }
                }
                catch(Exception error){Fail(error);}
                pending=null;if(upload==null)target=null;
            }
            if(upload!=null)
            {
                try
                {
                    if(!target || !selected.Contains(target)){upload.Dispose();upload=null;target=null;}
                    else if(upload.Step())
                    {
                        var mesh=upload.Take();mesh.hideFlags=HideFlags.HideAndDontSave;
                        meshes.Add(target,mesh);upload.Dispose();upload=null;target=null;
                    }
                }
                catch(Exception error){upload?.Dispose();upload=null;Fail(error);target=null;}
            }
            if(Loading)return;
            target=wanted.FirstOrDefault(c=>selected.Contains(c)&&!meshes.ContainsKey(c));
            if(!target)return;
            try
            {
                string root=Path.GetFullPath(Path.Combine(Application.streamingAssetsPath,"WildernessChunks"));
                string path=Path.GetFullPath(Path.Combine(root,target.relativeFile));
                if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Editor chunk path outside data folder");
                pending=source.Load(path,target.meshBytes);
            }
            catch(Exception error){Fail(error);target=null;}
        }
        void Fail(Exception error){if(target)failed.Add(target);Errors++;Debug.LogError("P1 editor preview: "+error.Message);}
        public void Dispose()
        {
            if(pending!=null)pending.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
            pending=null;upload?.Dispose();upload=null;target=null;
            foreach(var mesh in meshes.Values)if(mesh)Object.DestroyImmediate(mesh);
            meshes.Clear();selected.Clear();
        }
    }
}
