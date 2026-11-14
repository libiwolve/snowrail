using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    // Persists one layer, independent of how its geometry was generated.
    internal sealed class PcgWhiteWorldStream
    {
        readonly string folder,relative;readonly Material nearMaterial,farMaterial;
        readonly List<MapStreamChunk> chunks=new List<MapStreamChunk>();
        readonly List<MapDetailPatch> patches=new List<MapDetailPatch>();
        readonly MapStreamController stream;
        public PcgWhiteWorldStream(string name,Transform parent,string folder,string relative,MapDetailProfile detail,MapStreamingProfile budget,Material near,Material far){
            if(Directory.Exists(folder)||Directory.Exists("Assets/StreamingAssets/WildernessChunks/"+relative))throw new IOException("Preserve existing layer "+folder);
            this.folder=folder;this.relative=relative;nearMaterial=near;farMaterial=far;
            Directory.CreateDirectory(folder);Directory.CreateDirectory("Assets/StreamingAssets/WildernessChunks/"+relative);AssetDatabase.Refresh();
            var go=new GameObject(name);go.transform.SetParent(parent,false);stream=go.AddComponent<MapStreamController>();
            stream.profile=budget;stream.detail=go.AddComponent<MapDetailController>();stream.detail.profile=detail;stream.detail.refreshedByStreaming=true;
        }
        public void Add(Mesh near,Mesh overview,string name){
            var far=Object.Instantiate(overview);far.name=name+"Overview";AssetDatabase.CreateAsset(far,folder+"/"+far.name+".asset");
            var go=new GameObject(name);go.transform.SetParent(stream.transform,false);go.AddComponent<MeshFilter>().sharedMesh=far;
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=farMaterial;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var c=go.AddComponent<MapStreamChunk>();c.relativeFile=relative+"/"+name+".bytes";
            c.meshBytes=MapMeshWriter.Write(near,"Assets/StreamingAssets/WildernessChunks/"+c.relativeFile);
            c.material=nearMaterial;c.overview=r;c.localBounds=near.bounds;var bounds=c.localBounds;bounds.Encapsulate(far.bounds);bounds.Expand(.002f);c.localBounds=bounds;
            var patch=go.AddComponent<MapDetailPatch>();patch.stream=c;patch.farRenderer=r;chunks.Add(c);patches.Add(patch);
        }
        public void Complete(){stream.chunks=chunks.ToArray();stream.detail.patches=patches.ToArray();AssetDatabase.SaveAssets();}
    }
}
