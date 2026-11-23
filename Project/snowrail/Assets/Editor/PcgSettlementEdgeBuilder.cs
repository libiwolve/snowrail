using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.Presentation;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    public static class PcgSettlementEdgeBuilder
    {
        public static void BuildInto(Transform root,PcgWorldPresentation world,MapData map=null)
        {
            var profiles=world.settlementEdges??Array.Empty<PcgSettlementEdgeProfile>();
            if(profiles.Length==0)return;
            map??=world.world.mapSource.Load();
            int columns=(map.Cols+world.chunkCells-1)/world.chunkCells;
            // Join the existing forest controller, sharing its cameras, transition and residency policy.
            var stream=root.GetComponentsInChildren<MapStreamController>(true).SingleOrDefault(s=>
                s.detail&&s.detail.profile==world.vegetation.detail&&s.chunks.Any(c=>c&&c.forestInstances));
            if(!stream)throw new InvalidDataException("聚落林缘需要先接入同源共享森林层。");
            var reference=stream.chunks.First(c=>c&&c.forestInstances);
            var models=reference.forestInstances;models.Validate();
            var material=reference.overview.sharedMaterial;
            PcgForestMaterialContract.Validate(world.vegetation,material,false);
            if(material.shader.name!=PcgForestMaterialContract.AngleShader)
                throw new InvalidDataException("聚落林缘需要与森林相同的角度图集。");
            foreach(var profile in profiles)
            {
                if(!profile)throw new InvalidDataException("聚落林缘配置引用缺失。");
                if(profile.enabled)
                {
                    if(!profile.appearance||!profile.generatedPrefab||profile.forest!=world.vegetation||
                        profile.terrainRevision!=world.world.mapSource.Revision||profile.landscapeFingerprint!=world.landscape.ContentFingerprint)
                        throw new InvalidDataException("聚落林缘源与当前地图不符："+profile.name);
                    if(profile.sourceGeometryHash!=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(profile.appearance.prefab)).ToString())
                        throw new InvalidDataException("建筑外观已改变，请更新该聚落林缘："+profile.name);
                }
                var old=root.GetComponentsInChildren<PcgSettlementEdgeLayer>(true).Where(l=>l.profile==profile).ToArray();
                foreach(var layer in old)UnityEngine.Object.DestroyImmediate(layer.gameObject);
                stream.chunks=stream.chunks.Where(c=>c).ToArray();
                stream.detail.patches=stream.detail.patches.Where(p=>p).ToArray();
                if(!profile.enabled||profile.trees.Length==0)continue;
                var host=new GameObject("自然林缘 · "+profile.name);host.transform.SetParent(root,false);
                host.transform.localPosition=profile.appearance.position;
                host.AddComponent<PcgSettlementEdgeLayer>().profile=profile;
                string folder=Path.GetDirectoryName(AssetDatabase.GetAssetPath(profile)).Replace('\\','/')+"/Chunks";
                if(!Directory.Exists(folder)){Directory.CreateDirectory(folder);AssetDatabase.Refresh();}
                // Partition by the same authoritative cell IDs as the surrounding forest, not by town bounds.
                foreach(var group in profile.trees.GroupBy(t=>(t.cellId/map.Cols/world.chunkCells)*columns+
                    (t.cellId%map.Cols/world.chunkCells)).OrderBy(g=>g.Key))
                {
                    var trees=group.ToArray();string name="Forest"+group.Key.ToString("D4");
                    string meshPath=folder+"/"+name+"Overview.asset";
                    var fresh=PcgForestAngleCards.Build(trees,profile.name+name+"Overview");
                    var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if(mesh){EditorUtility.CopySerialized(fresh,mesh);UnityEngine.Object.DestroyImmediate(fresh);EditorUtility.SetDirty(mesh);}
                    else{mesh=fresh;AssetDatabase.CreateAsset(mesh,meshPath);}
                    string relative="SettlementEdges/"+AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(profile))+"/"+models.revision+"/"+name+".bytes";
                    long bytes=MapForestWriter.Write(trees,models.revision,"Assets/StreamingAssets/WildernessChunks/"+relative);
                    var holder=new GameObject(name);holder.transform.SetParent(host.transform,false);
                    holder.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=holder.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
                    var chunk=holder.AddComponent<MapStreamChunk>();
                    chunk.relativeFile=relative;chunk.meshBytes=bytes;chunk.forestInstances=models;
                    chunk.material=models.material;chunk.overview=renderer;chunk.localBounds=mesh.bounds;
                    var bounds=chunk.localBounds;
                    foreach(var tree in trees)
                    {
                        var b=models.Model(tree.palette,tree.variant).bounds;float scale=tree.height/models.referenceHeight;
                        bounds.Encapsulate(new Bounds(tree.position+b.center*scale,b.size*scale));
                    }
                    chunk.localBounds=bounds;
                    var patch=holder.AddComponent<MapDetailPatch>();patch.stream=chunk;patch.farRenderer=renderer;
                    stream.chunks=stream.chunks.Append(chunk).ToArray();
                    stream.detail.patches=stream.detail.patches.Append(patch).ToArray();
                }
            }
            EditorUtility.SetDirty(stream);EditorUtility.SetDirty(stream.detail);
            AssetDatabase.SaveAssets();
        }
    }
}
