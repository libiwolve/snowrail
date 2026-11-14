using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.Map.Presentation
{
    /// <summary>Opt-in runtime boundary cases against real chunk installs/releases.</summary>
    public static class MapResidencyAudit
    {
        public static void Run(string folder)
        {
            var root=new GameObject("Isolated residency audit");root.SetActive(false);
            var profile=ScriptableObject.CreateInstance<MapStreamingProfile>();
            var detailProfile=ScriptableObject.CreateInstance<MapDetailProfile>();
            try
            {
                var stream=root.AddComponent<MapStreamController>();stream.profile=profile;
                var detail=root.AddComponent<MapDetailController>();stream.detail=detail;detail.profile=detailProfile;
                stream.chunks=new MapStreamChunk[8];detail.patches=Array.Empty<MapDetailPatch>();
                for(int i=0;i<8;i++)
                {
                    var child=new GameObject("Chunk "+i);child.transform.SetParent(root.transform);
                    var chunk=child.AddComponent<MapStreamChunk>();chunk.meshBytes=160000;chunk.relativeFile="audit-"+i;
                    stream.chunks[i]=chunk;
                }
                void InstallAll()
                {
                    foreach(var c in stream.chunks){c.Install(new Mesh());c.LastNeeded=Time.unscaledTime;}
                }
                void Expect(params int[] ids)
                {
                    var actual=stream.chunks.Select((c,i)=>new{c,i}).Where(x=>x.c.Resident).Select(x=>x.i).ToArray();
                    if(!actual.SequenceEqual(ids)||stream.ResidentCount!=ids.Length||stream.ResidentBytes!=ids.Length*160000L)
                        throw new Exception("Residency boundary mismatch: "+string.Join(",",actual));
                }
                profile.releaseDelay=1000;profile.maxResidentChunks=2;profile.maxMeshMiB=16;
                InstallAll();stream.Tick();Expect(6,7);
                // External installation between passes must be observed immediately.
                stream.chunks[0].Install(new Mesh());stream.chunks[0].LastNeeded=Time.unscaledTime;
                stream.Tick();Expect(6,7);
                InstallAll();profile.maxResidentChunks=8;profile.maxMeshMiB=1;stream.Tick();Expect(2,3,4,5,6,7);
                profile.releaseDelay=0;stream.Tick();Expect();
                // Exercise admission eviction: retain selected chunks and evict oldest
                // unselected first, satisfying both count and byte limits.
                InstallAll();profile.maxResidentChunks=4;
                for(int i=0;i<8;i++)stream.chunks[i].LastNeeded=i;
                var selected=new HashSet<MapStreamChunk>{stream.chunks[0],stream.chunks[1]};
                var next=root.AddComponent<MapStreamChunk>();next.meshBytes=400000;
                typeof(MapStreamController).GetMethod("EvictFor",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(stream,new object[]{next,selected,1048576L});Expect(0,1,7);
                next.meshBytes=800000;
                typeof(MapStreamController).GetMethod("EvictFor",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(stream,new object[]{next,selected,1048576L});Expect(0,1);
                if(stream.Errors!=0||stream.Loads!=0)throw new Exception("Isolated residency audit unexpectedly requested IO.");
                File.WriteAllText(Path.Combine(folder,"residency-boundaries.txt"),"PASS: real runtime chunks retain expected array-order residents after count/byte budget reductions; external install recounted; zero grace releases all; admission evicts oldest unselected first and never evicts selected. No native backend claim. Small mesh fixtures with declared budget bytes exercise accounting, not GPU capacity.");
            }
            finally
            {
                foreach(var c in root.GetComponentsInChildren<MapStreamChunk>(true))c.Release();
                Object.Destroy(root);Object.Destroy(profile);Object.Destroy(detailProfile);
            }
        }
    }
}
