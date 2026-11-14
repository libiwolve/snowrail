using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Uses the same site footprints to remove intersecting near trees and rebuild far cards.</summary>
    public static class PcgSiteForestExclusion
    {
        public static int Apply(PcgSiteAppearance[] sites,string assetFolder,string relativeFolder)
        {
            var footprints=sites.SelectMany(s=>s.zones.Select(z=>z.bounds)).ToArray();
            Directory.CreateDirectory(assetFolder);AssetDatabase.Refresh();int removed=0;
            foreach(var chunk in Object.FindObjectsOfType<MapStreamChunk>().Where(c=>c.forestInstances).ToArray())
            {
                var local=chunk.localBounds;
                var nearby=footprints.Where(b=>local.min.x<=b.max.x+15&&local.max.x>=b.min.x-15&&local.min.z<=b.max.z+15&&local.max.z>=b.min.z-15).ToArray();
                if(nearby.Length==0)continue;
                var data=MapForestFile.Read(Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile,48L<<20,chunk.forestInstances.revision);
                var trees=data.trees.Where(t=>!nearby.Any(b=>Touches(t,chunk.forestInstances,b))).ToList();
                if(trees.Count==data.trees.Length)continue;
                removed+=data.trees.Length-trees.Count;
                if(trees.Count==0)
                {
                    foreach(var stream in Object.FindObjectsOfType<MapStreamController>())stream.chunks=stream.chunks.Where(c=>c!=chunk).ToArray();
                    var patch=chunk.GetComponent<MapDetailPatch>();
                    foreach(var detail in Object.FindObjectsOfType<MapDetailController>())detail.patches=detail.patches.Where(p=>p!=patch).ToArray();
                    Object.DestroyImmediate(chunk.gameObject);continue;
                }
                var far=PcgForestAngleCards.Build(trees,chunk.name+"Overview");AssetDatabase.CreateAsset(far,assetFolder+"/"+far.name+".asset");
                chunk.relativeFile=relativeFolder+"/"+chunk.name+".bytes";
                chunk.meshBytes=MapForestWriter.Write(trees,chunk.forestInstances.revision,Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile);
                chunk.overview.GetComponent<MeshFilter>().sharedMesh=far;
            }
            return removed;
        }
        static bool Touches(PcgForestTree tree,MapForestInstanceSet models,Bounds footprint)
        {
            var b=models.Model(tree.palette,tree.variant).bounds;
            float radius=new Vector2(Mathf.Abs(b.center.x)+b.extents.x,Mathf.Abs(b.center.z)+b.extents.z).magnitude*tree.height/models.referenceHeight;
            float dx=Mathf.Max(0,Mathf.Max(footprint.min.x-tree.position.x,tree.position.x-footprint.max.x));
            float dz=Mathf.Max(0,Mathf.Max(footprint.min.z-tree.position.z,tree.position.z-footprint.max.z));
            return dx*dx+dz*dz<=radius*radius;
        }
    }
}
