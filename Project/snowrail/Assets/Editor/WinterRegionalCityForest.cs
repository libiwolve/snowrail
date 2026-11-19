using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Incremental equivalent of the source generator for the forest chunks touched by the new sites.
    internal static class WinterRegionalCityForest
    {
        static PcgWorldPresentation profile;
        static MapData map;
        static MapProtectedSurface surface;

        internal static void Begin(PcgWorldPresentation p)
        {
            End();
            var next=p.world.LoadMapData();
            var rail=p.world.LoadFinalRail(next);
            var stations=p.world.LoadStations(next,rail);
            var eco=p.landscape.Read(next,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var ground=new MapProtectedSurface(next,p.sharedSurface,eco.Delta);
            PcgPlacePreparation.Apply(p.places,p.world,next,ground,rail.File.pHash,stations.SourceHash,p.landscape);
            PcgBranchPreparation.Apply(p.branches,p.world,next,rail,p.landscape);
            map=next;surface=ground;profile=p;
        }
        internal static void End(){profile=null;surface=null;map=null;}

        static Bounds Area(PcgSiteAppearance city)
        {
            var b=new Bounds(city.position,Vector3.zero);
            foreach(var z in city.zones)b.Encapsulate(z.bounds);
            foreach(int id in city.reservedCells){var c=map.Cells[id];b.Encapsulate(new Vector3(c.X,0,c.Z));}
            b.Expand(new Vector3(2,0,2)*(city.treeTransitionWidth+map.CellW+profile.world.settings.clearance.siteEdgeMargin));
            return b;
        }
        static bool CouldTouch(Bounds chunk,Bounds city)
        {
            // Original chunk bounds contain the root and model bounds of every saved tree.
            // Their diagonal is a conservative upper bound on any crown radius in this chunk.
            float d=new Vector2(chunk.size.x,chunk.size.z).magnitude;
            return chunk.max.x+d>=city.min.x&&chunk.min.x-d<=city.max.x&&chunk.max.z+d>=city.min.z&&chunk.min.z-d<=city.max.z;
        }
        internal static int Apply(Transform worldRoot,PcgSiteAppearance[] cities,string scenePath)
        {
            if(!profile||map==null||worldRoot.gameObject.scene.path!=scenePath)throw new InvalidOperationException("森林修订缺少现役世界或场景不符。");
            var areas=cities.Select(Area).ToArray();
            var roots=worldRoot.gameObject.scene.GetRootGameObjects();
            int removed=0;
            foreach(var stream in roots.SelectMany(r=>r.GetComponentsInChildren<MapStreamController>(true)))
            foreach(var c in stream.chunks.Where(c=>c.forestInstances&&areas.Any(a=>CouldTouch(c.localBounds,a))).ToArray())
            {
                var input=c.relativeFile;
                string streamRoot=Application.streamingAssetsPath+"/WildernessChunks/";
                var saved=MapForestFile.Read(streamRoot+input,48L<<20,c.forestInstances.revision);
                if(Mathf.Abs(c.forestInstances.referenceHeight-profile.vegetation.referenceHeight)>.00001f ||
                    saved.trees.Select(t=>(t.palette,t.variant)).Distinct().Any(key=>
                        c.forestInstances.Model(key.palette,key.variant)!=profile.vegetation.Model(new PcgForestTree{palette=key.palette,variant=key.variant})))
                    throw new InvalidDataException("当前树形与已保存森林不一致，不能按不同冠幅清退："+c.name);
                var trees=PcgForestScatter.Filter(map,saved.trees,profile.vegetation);
                if(trees.Count==saved.trees.Length)continue;
                removed+=saved.trees.Length-trees.Count;
                if(trees.Count==0)
                {
                    stream.chunks=stream.chunks.Where(v=>v!=c).ToArray();
                    stream.detail.patches=stream.detail.patches.Where(v=>v.stream!=c).ToArray();
                    Object.DestroyImmediate(c.gameObject);continue;
                }
                string farInput=AssetDatabase.GetAssetPath(c.overview.GetComponent<MeshFilter>().sharedMesh);
                string signature=Hash128.Compute(profile.places.ContentFingerprint+"|"+PcgGenerationFingerprint.HashFile(streamRoot+input)+"|"+
                    AssetDatabase.GetAssetDependencyHash(farInput)+"|"+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(profile.vegetation))).ToString();
                string name=c.name+"-"+signature;
                string rel=input.Split('/')[0]+"/RegionalCityForest/"+name+".bytes";
                string cache=Path.GetDirectoryName(scenePath).Replace('\\','/')+"/RegionalCityForest";
                if(!AssetDatabase.IsValidFolder(cache))AssetDatabase.CreateFolder(Path.GetDirectoryName(scenePath).Replace('\\','/'),"RegionalCityForest");
                string meshPath=cache+"/"+name+".asset";
                string data=streamRoot+rel;
                if(File.Exists(data))MapForestWriter.Verify(trees,MapForestFile.Read(data,48L<<20,c.forestInstances.revision));
                else MapForestWriter.Write(trees,c.forestInstances.revision,data);
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if(!mesh){
                    var shader=c.overview.sharedMaterial.shader.name;
                    if(shader==PcgForestMaterialContract.AngleShader)mesh=PcgForestAngleCards.Build(trees,c.name+"Overview");
                    else if(shader=="Snowrail/Journey Forest Ground Proxy")mesh=PcgWorldForest.Overview(trees,c.name+"Overview",surface);
                    else throw new InvalidDataException("未知森林远景材质："+shader);
                    AssetDatabase.CreateAsset(mesh,meshPath);
                }
                c.overview.GetComponent<MeshFilter>().sharedMesh=mesh;c.relativeFile=rel;c.meshBytes=trees.Count*144L;
                var bounds=mesh.bounds;
                foreach(var tree in trees){
                    var b=c.forestInstances.Model(tree.palette,tree.variant).bounds;
                    float s=tree.height/c.forestInstances.referenceHeight;
                    bounds.Encapsulate(new Bounds(tree.position+b.center*s,b.size*s));
                }
                c.localBounds=bounds;
            }
            return removed;
        }
    }
}
