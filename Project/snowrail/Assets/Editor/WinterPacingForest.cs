using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Restore only the moved site's old/new vicinity, preserving all other saved forest edits.
    internal sealed class WinterPacingForest
    {
        readonly PcgWorldPresentation world;
        readonly MapData map;
        readonly Bounds[] areas;
        readonly Dictionary<int,List<PcgForestTree>> candidates=new Dictionary<int,List<PcgForestTree>>();
        readonly string stamp;

        internal WinterPacingForest(PcgWorldPresentation world,MapData map,MapProtectedSurface surface,
            PcgLandscapeData landscape,RailCurveSource rail,PcgSiteAppearance oldSite,PcgSiteAppearance newSite,string stamp)
        {
            this.world=world;this.map=map;this.stamp=stamp;
            var shapes=world.vegetation.variants.AsEnumerable();
            if(world.vegetation.palette)shapes=shapes.Concat(world.vegetation.palette.entries.SelectMany(e=>e.models));
            float radius=shapes.Where(m=>m).Max(m=>{
                var b=m.bounds;return new Vector2(Mathf.Abs(b.center.x)+b.extents.x,Mathf.Abs(b.center.z)+b.extents.z).magnitude;
            })/world.vegetation.referenceHeight;
            float maxHeight=map.Cells.Select(c=>c.Biome).Distinct().Select(world.world.settings.biome.RuleOf)
                .Where(rule=>rule!=null).Max(rule=>Mathf.Max(.05f,rule.treeHeight))*world.vegetation.treeHeight*(1+world.vegetation.heightVariation);
            float halo=world.world.settings.clearance.siteEdgeMargin+Mathf.Max(oldSite.treeTransitionWidth,newSite.treeTransitionWidth)+radius*maxHeight+map.CellW;
            areas=new[]{oldSite,newSite}.Select(site=>{
                var b=site.zones[0].bounds;foreach(var z in site.zones)b.Encapsulate(z.bounds);
                foreach(int id in site.reservedCells){var cell=map.Cells[id];b.Encapsulate(new Vector3(cell.X,0,cell.Z));}
                b.Expand(new Vector3(halo*2,0,halo*2));return b;
            }).ToArray();
            var ids=new HashSet<int>();int columns=(map.Cols+world.chunkCells-1)/world.chunkCells;
            foreach(var cell in map.Cells)if(InArea(new Vector3(cell.X,0,cell.Z)))
                ids.Add((cell.Index/map.Cols/world.chunkCells)*columns+(cell.Index%map.Cols/world.chunkCells));
            var poles=world.tracksideLine?PcgTracksideLineArt.Plan(map,surface,rail,world.tracksideLine):null;
            foreach(int id in ids.OrderBy(i=>i))
            {
                int col=id%columns*world.chunkCells,row=id/columns*world.chunkCells;
                var trees=PcgForestScatter.Candidates(map,world.world.settings.biome,world.vegetation,col,row,world.chunkCells,world.chunkCells,landscape);
                trees=PcgForestScatter.Filter(map,trees.Where(t=>InArea(t.position)).ToArray(),world.vegetation);
                trees=PcgForestScatter.Ground(map,trees,world.vegetation,surface);
                if(poles!=null)trees.RemoveAll(t=>!PcgTracksideLineArt.ClearsTree(t,poles));
                candidates.Add(id,trees);
            }
        }
        bool InArea(Vector3 p)=>areas.Any(b=>p.x>=b.min.x&&p.x<=b.max.x&&p.z>=b.min.z&&p.z<=b.max.z);

        internal string Apply(Transform root,string scenePath)
        {
            var stream=root.GetComponentsInChildren<MapStreamController>(true).Single(s=>s.detail&&s.detail.profile==world.vegetation.detail&&s.chunks.Any(c=>c&&c.forestInstances));
            var original=stream.chunks.Where(c=>c&&c.forestInstances&&!c.GetComponentInParent<PcgSettlementEdgeLayer>()).ToArray();
            if(original.Length==0)throw new InvalidDataException("迁移缺少原生态森林。");
            var models=original[0].forestInstances;models.Validate();
            var farMaterial=original[0].overview.sharedMaterial;
            if(farMaterial.shader.name!=PcgForestMaterialContract.AngleShader)throw new InvalidDataException("迁移需要现役角度图集。");
            var chunks=stream.chunks.ToList();var patches=stream.detail.patches.ToList();
            string folder=Path.GetDirectoryName(scenePath).Replace('\\','/')+"/PacingForest/"+stamp+"/"+Path.GetFileNameWithoutExtension(scenePath);
            string relative="PacingForest/"+stamp+"/"+Path.GetFileName(Path.GetDirectoryName(scenePath))+"/"+Path.GetFileNameWithoutExtension(scenePath);
            Directory.CreateDirectory(folder);Directory.CreateDirectory("Assets/StreamingAssets/WildernessChunks/"+relative);AssetDatabase.Refresh();
            var military=(world.abandonedRails??Array.Empty<PcgAbandonedRailProfile>()).Where(p=>p&&p.enabled).Select(p=>p.appearance).ToArray();
            int before=0,after=0,changed=0;
            foreach(var pair in candidates)
            {
                string name="Forest"+pair.Key.ToString("D4");
                var chunk=original.SingleOrDefault(c=>c.name==name);
                if(chunk&&(chunk.transform.parent!=stream.transform||chunk.transform.localPosition!=Vector3.zero||chunk.transform.localRotation!=Quaternion.identity||chunk.transform.localScale!=Vector3.one))
                    throw new InvalidDataException("保留未知森林变换："+name);
                var saved=chunk?MapForestFile.Read(Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile,48L<<20,models.revision).trees:Array.Empty<PcgForestTree>();
                var restored=PcgCorridorForestExclusion.FilterCandidates(pair.Value,models,military,world.world.settings.clearance.siteEdgeMargin);
                foreach(var tree in restored)
                    if(models.Model(tree.palette,tree.variant)!=world.vegetation.Model(tree)||Mathf.Abs(models.referenceHeight-world.vegetation.referenceHeight)>.00001f)
                        throw new InvalidDataException("迁移森林树形版本不同。");
                var trees=saved.Where(t=>!InArea(t.position)).Concat(restored).OrderBy(t=>t.cellId).ToList();
                before+=saved.Length;after+=trees.Count;changed++;
                if(trees.Count==0)
                {
                    if(chunk){chunks.Remove(chunk);patches.RemoveAll(p=>p.stream==chunk);Object.DestroyImmediate(chunk.gameObject);}continue;
                }
                var mesh=PcgForestAngleCards.Build(trees,name+"Overview");AssetDatabase.CreateAsset(mesh,folder+"/"+name+".asset");
                long bytes=MapForestWriter.Write(trees,models.revision,"Assets/StreamingAssets/WildernessChunks/"+relative+"/"+name+".bytes");
                if(!chunk)
                {
                    var go=new GameObject(name);go.transform.SetParent(stream.transform,false);go.AddComponent<MeshFilter>();
                    var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=farMaterial;
                    chunk=go.AddComponent<MapStreamChunk>();chunk.overview=renderer;chunk.material=models.material;chunk.forestInstances=models;
                    var patch=go.AddComponent<MapDetailPatch>();patch.stream=chunk;patch.farRenderer=renderer;chunks.Add(chunk);patches.Add(patch);
                }
                chunk.overview.GetComponent<MeshFilter>().sharedMesh=mesh;chunk.relativeFile=relative+"/"+name+".bytes";chunk.meshBytes=bytes;
                var bounds=mesh.bounds;
                foreach(var tree in trees){var b=models.Model(tree.palette,tree.variant).bounds;float s=tree.height/models.referenceHeight;bounds.Encapsulate(new Bounds(tree.position+b.center*s,b.size*s));}
                chunk.localBounds=bounds;
            }
            stream.chunks=chunks.ToArray();stream.detail.patches=patches.ToArray();
            return $"{changed} local forest chunks; trees {before} -> {after}";
        }
    }
}
