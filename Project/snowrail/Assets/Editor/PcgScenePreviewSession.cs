using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Draws detail only for the requesting editor camera; scene objects and observer bindings are untouched.</summary>
    internal sealed class PcgScenePreviewSession : IDisposable
    {
        sealed class Group
        {
            public MapStreamController stream;
            public PcgEditorMeshCache cache;
            public readonly Dictionary<Camera,bool[]> states=new Dictionary<Camera,bool[]>();
        }
        readonly Group[] groups;
        readonly List<KeyValuePair<Renderer,bool>> hidden=new List<KeyValuePair<Renderer,bool>>();
        public int Count=>groups.Sum(g=>g.cache.Count);
        public long Bytes=>groups.Sum(g=>g.cache.Bytes);
        public int Errors=>groups.Sum(g=>g.cache.Errors);
        public bool Loading=>groups.Any(g=>g.cache.Loading);
        public PcgScenePreviewSession(IEnumerable<MapStreamController> streams)
        {
            groups=streams.Where(s=>s && s.profile && s.detail && s.detail.profile)
                .Select(s=>new Group{stream=s,cache=new PcgEditorMeshCache(s.profile)}).ToArray();
        }
        public void Tick(Camera[] cameras)
        {
            foreach(var group in groups)
            {
                foreach(var old in group.states.Keys.Where(c=>!c || !cameras.Contains(c)).ToArray())group.states.Remove(old);
                var wanted=new Dictionary<MapStreamChunk,float>();
                foreach(var camera in cameras.Where(c=>c))
                {
                    var chunks=group.stream.chunks;
                    if(!group.states.TryGetValue(camera,out var states) || states.Length!=chunks.Length)
                        group.states[camera]=states=new bool[chunks.Length];
                    for(int i=0;i<chunks.Length;i++)
                    {
                        var chunk=chunks[i];if(!chunk)continue;
                        group.stream.detail.EvaluateCamera(camera,chunk.WorldBounds,states[i],out bool visible,out bool near,false);
                        states[i]=visible&&near;if(!states[i])continue;
                        float distance=chunk.WorldBounds.SqrDistance(camera.transform.position);
                        if(!wanted.TryGetValue(chunk,out float previous) || distance<previous)wanted[chunk]=distance;
                    }
                }
                group.cache.Tick(wanted.OrderBy(kv=>kv.Value).ThenBy(kv=>kv.Key.relativeFile,StringComparer.Ordinal).Select(kv=>kv.Key));
            }
        }
        public void BeforeRender(Camera camera)
        {
            Restore();
            foreach(var group in groups)
            {
                if(!group.states.TryGetValue(camera,out var states))continue;
                for(int i=0;i<states.Length;i++)
                {
                    var chunk=group.stream.chunks[i];
                    if(!chunk)continue;
                    // SceneView can move after the editor update. Decide and draw with this render's camera.
                    group.stream.detail.EvaluateCamera(camera,chunk.WorldBounds,states[i],out bool visible,out bool near,false);
                    states[i]=visible&&near;
                    if(states[i] && chunk.overview && chunk.material && group.cache.TryGet(chunk,out var mesh))
                    {
                        // duringSceneGui runs AFTER the SceneView camera has rendered. Submit here, before
                        // URP culling, and hide the overview only in the same pass that submits its replacement.
                        Graphics.DrawMesh(mesh,chunk.transform.localToWorldMatrix,chunk.material,chunk.gameObject.layer,camera,0,null,ShadowCastingMode.Off,false);
                        hidden.Add(new KeyValuePair<Renderer,bool>(chunk.overview,chunk.overview.forceRenderingOff));
                        chunk.overview.forceRenderingOff=true;
                    }
                }
            }
        }
        public void Restore()
        {
            foreach(var entry in hidden)if(entry.Key)entry.Key.forceRenderingOff=entry.Value;
            hidden.Clear();
        }
        public void VerifyBudgets()
        {
            foreach(var group in groups)
                if(group.cache.Count>group.stream.profile.maxResidentChunks || group.cache.Bytes>group.stream.profile.maxMeshMiB*1048576L)
                    throw new InvalidOperationException("Editor preview exceeded the configured stream budget.");
        }
        public void Dispose(){Restore();foreach(var group in groups)group.cache.Dispose();}
    }
}
