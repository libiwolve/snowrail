using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal sealed class PcgEngineeringStreamWriter
    {
        [Serializable] public sealed class Payload {public string file,sha256;public long bytes;}
        readonly string folder,chunkFolder,relativeFolder;
        readonly Transform root;readonly PcgRailSurfaceProfile profile;
        readonly List<MapStreamChunk> chunks=new List<MapStreamChunk>();readonly List<MapDetailPatch> patches=new List<MapDetailPatch>();
        public readonly List<Payload> payloads=new List<Payload>();
        public PcgEngineeringStreamWriter(Transform root,PcgRailSurfaceProfile profile,string folder,string relativeFolder)
        {
            this.root=root;this.profile=profile;this.folder=folder;this.relativeFolder=relativeFolder;
            chunkFolder="Assets/StreamingAssets/WildernessChunks/"+relativeFolder;
            if(Directory.Exists(folder)||Directory.Exists(chunkFolder))throw new InvalidOperationException("已有工程缓存；需明确备份后再重生成。");
            Directory.CreateDirectory(folder);Directory.CreateDirectory(chunkFolder);AssetDatabase.Refresh();
        }
        public void Add(Mesh near,Mesh overview,string name)
        {
            string file=chunkFolder+"/"+name+".bytes";long bytes=MapMeshWriter.Write(near,file);
            if(bytes>profile.budget.maxMeshMiB*1048576L)throw new InvalidOperationException("工程近景块超过配置预算。");
            payloads.Add(new Payload{file=relativeFolder+"/"+name+".bytes",bytes=bytes,sha256=Hash(file)});
            var mesh=Object.Instantiate(overview);mesh.name=name+"Overview";AssetDatabase.CreateAsset(mesh,folder+"/"+mesh.name+".asset");
            var go=new GameObject(name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=profile.material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var chunk=go.AddComponent<MapStreamChunk>();chunk.material=profile.material;chunk.overview=renderer;chunk.meshBytes=bytes;chunk.localBounds=near.bounds;chunk.relativeFile=relativeFolder+"/"+name+".bytes";
            var patch=go.AddComponent<MapDetailPatch>();patch.stream=chunk;patch.farRenderer=renderer;chunks.Add(chunk);patches.Add(patch);
        }
        public void Complete()
        {
            var detail=root.gameObject.AddComponent<MapDetailController>();detail.profile=profile.detail;detail.refreshedByStreaming=true;detail.patches=patches.ToArray();
            var stream=root.gameObject.AddComponent<MapStreamController>();stream.profile=profile.budget;stream.detail=detail;stream.chunks=chunks.ToArray();
        }
        public static string Hash(string path)
        {using(var sha=SHA256.Create())using(var file=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");}
    }
}
