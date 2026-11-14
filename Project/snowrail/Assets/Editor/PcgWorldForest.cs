using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgWorldForest
    {
        public static PcgForestProfile EnsureProfile()
        {
            var world = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
            if (!world) throw new InvalidOperationException("先生成P1地形及表现配方。");
            if (world.vegetation) return world.vegetation;
            string folder = PcgP1WorldAssets.Folder;
            var profile = AssetDatabase.LoadAssetAtPath<PcgForestProfile>(folder + "/P1Forest.asset");
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<PcgForestProfile>(); profile.name = "P1Forest";
                for (int i = 0; i < 3; i++)
                {
                    string name = "P1Tree" + i, path = folder + "/" + name + ".asset";
                    var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (!mesh) { mesh = JourneyArtGeometry.TreeModel(i, name); AssetDatabase.CreateAsset(mesh, path); }
                    profile.variants[i] = mesh;
                }
                profile.nearMaterial = world.terrainMaterial;
                profile.overviewMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/LongJourneyFinal/ForestOverview.mat");
                if (!profile.overviewMaterial) throw new InvalidOperationException("缺少已烘焙的三种树形远景图集。");
                var detail = ScriptableObject.CreateInstance<MapDetailProfile>(); detail.name = "P1ForestDetail";
                detail.referenceTreeHeight = profile.treeHeight; detail.enterNearPixels = 18; detail.leaveNearPixels = 12; detail.focusRadius = 45;
                AssetDatabase.CreateAsset(detail, folder + "/P1ForestDetail.asset"); profile.detail = detail;
                var budget = ScriptableObject.CreateInstance<MapStreamingProfile>(); budget.name = "P1ForestBudget";
                budget.maxResidentChunks = 32; budget.maxMeshMiB = 48; budget.prefetchRadius = 100; budget.releaseDelay = 3;
                AssetDatabase.CreateAsset(budget, folder + "/P1ForestBudget.asset"); profile.budget = budget;
                AssetDatabase.CreateAsset(profile, folder + "/P1Forest.asset");
            }
            world.vegetation = profile; EditorUtility.SetDirty(world); AssetDatabase.SaveAssets(); return profile;
        }

        public static Mesh Detail(IReadOnlyList<PcgForestTree> trees, PcgForestProfile profile, string name)
        {
            if (trees.Count == 0) throw new ArgumentException("没有树木，无需建立空网格。");
            var parts = new CombineInstance[trees.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                var tree = trees[i]; float scale = tree.height / profile.referenceHeight;
                parts[i] = new CombineInstance { mesh = profile.palette?profile.palette.Model(tree.palette,tree.variant,profile.variants):profile.variants[tree.variant], transform = Matrix4x4.TRS(tree.position, Quaternion.identity, Vector3.one * scale) };
            }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts, true, true);
            if(profile.colorVariation!=Vector2.zero){
                var uv=mesh.uv;int offset=0;
                for(int i=0;i<parts.Length;i++){
                    for(int k=0;k<parts[i].mesh.vertexCount;k++)uv[offset+k]=trees[i].colorJitter;
                    offset+=parts[i].mesh.vertexCount;
                }
                mesh.uv=uv;
            }
            mesh.RecalculateBounds(); return mesh;
        }

        public static Mesh Overview(IEnumerable<PcgForestTree> trees, string name,IMapSurface surface=null)
        {
            if(surface!=null)
            {
                if(!(surface is IMapSurfaceGeometry geometry))throw new ArgumentException("贴地远景需要与地形相同的三角面接口。");
                return PcgForestGroundProxy.Build(trees,geometry,name);
            }
            var builder = new JourneyArtGeometry.Builder();
            foreach (var tree in trees) builder.Proxy(new Vector4(tree.position.x, tree.position.y, tree.position.z, tree.height), tree.variant,tree.palette);
            return builder.Mesh(name);
        }

        /// <summary>Formal integration entry. No assets or scene objects are written before final rail verification.</summary>
        public static MapStreamController BuildInto(Transform parent, MapData map, PcgWorldPresentation presentation,
            string assetFolder, string relativeChunks,IMapSurface surface=null,Material groundOverviewMaterial=null,bool resume=false,PcgLandscapeData landscape=null)
        {
            var forest = presentation.vegetation;
            if(presentation.landscape && landscape==null)throw new InvalidOperationException("已指定山系生态，但生成调用未提供同源适生数据。");
            if (!forest || !forest.detail || !forest.budget || !forest.nearMaterial || !forest.overviewMaterial)
                throw new InvalidOperationException("P1植被配方未完整接线。");
            if(surface!=null&&(!ReferenceEquals(surface.Map,map)||!groundOverviewMaterial))
                throw new InvalidOperationException("贴地植被需要同源表面及对应的贴地远景材质。");
            PcgForestMaterialContract.Validate(forest,surface!=null?groundOverviewMaterial:forest.overviewMaterial,surface!=null);
            if(forest.palette && forest.palette.source!=presentation.world.settings.biome)
                throw new InvalidOperationException("森林配色与世界群落规则不同源。");
            var rail=presentation.world.LoadFinalRail(map);
            List<PcgTracksideLineArt.Pole> poles=null;
            if(presentation.tracksideLine){
                if(!(surface is MapProtectedSurface protectedSurface))throw new InvalidOperationException("沿轨电线需要共同保护地表。");
                poles=PcgTracksideLineArt.Plan(map,protectedSurface,rail,presentation.tracksideLine);
            }
            if(forest.shareTreeModels)
                return PcgForestInstanceBuilder.BuildInto(parent,map,presentation,assetFolder,relativeChunks,surface,
                    surface!=null?groundOverviewMaterial:forest.overviewMaterial,poles,resume,landscape);
            string folder = "Assets/StreamingAssets/WildernessChunks/" + relativeChunks;
            if (!resume&&(Directory.Exists(assetFolder) || Directory.Exists(folder))) throw new InvalidOperationException("植被输出已存在，不能覆盖。");
            Directory.CreateDirectory(assetFolder); Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            var root = new GameObject("P1生态植被 · 最终曲线净空"); root.transform.SetParent(parent, false);
            var detail = root.AddComponent<MapDetailController>(); detail.profile = forest.detail; detail.refreshedByStreaming = true;
            var stream = root.AddComponent<MapStreamController>(); stream.detail = detail; stream.profile = forest.budget;
            var chunks = new List<MapStreamChunk>(); var patches = new List<MapDetailPatch>();
            int index = 0;
            for (int row = 0; row < map.Rows; row += presentation.chunkCells)
            for (int col = 0; col < map.Cols; col += presentation.chunkCells, index++)
            {
                var candidates = PcgForestScatter.Candidates(map, presentation.world.settings.biome, forest, col, row, presentation.chunkCells, presentation.chunkCells,landscape);
                var trees = PcgForestScatter.Filter(map, candidates, forest); if (trees.Count == 0) continue;
                if(surface!=null)trees=PcgForestScatter.Ground(map,trees,forest,surface);
                if(poles!=null)trees.RemoveAll(t=>!PcgTracksideLineArt.ClearsTree(t,poles));
                if(trees.Count==0)continue;
                string name = "Forest" + index.ToString("D4");
                var mesh = Detail(trees, forest, name);
                string nearPath=folder + "/" + name + ".bytes";
                // A failed bake can resume, but existing geometry must match the newly
                // prepared input exactly before it is reused.
                long size;
                if(resume&&File.Exists(nearPath))
                {
                    var saved=MapMeshFile.Read(nearPath);
                    if(!System.Linq.Enumerable.SequenceEqual(saved.vertices,mesh.vertices)||!System.Linq.Enumerable.SequenceEqual(saved.triangles,mesh.triangles)||
                       !System.Linq.Enumerable.SequenceEqual(saved.normals,mesh.normals)||!System.Linq.Enumerable.SequenceEqual(saved.uv,mesh.uv)||!System.Linq.Enumerable.SequenceEqual(saved.colors,mesh.colors32))
                        throw new InvalidOperationException("植被断点与当前输入不同："+name);
                    size=saved.Bytes;
                }
                else size=MapMeshWriter.Write(mesh,nearPath);
                if (size > forest.budget.maxMeshMiB * 1024L * 1024L) throw new InvalidOperationException(name + "超过单个加载预算，请调整密度或分块。");
                string proxyPath=assetFolder+"/"+name+"Overview.asset";
                string receipt=assetFolder+"/"+name+"-checkpoint.json";
                var proxy=resume?AssetDatabase.LoadAssetAtPath<Mesh>(proxyPath):null;
                if(resume&&proxy&&surface!=null)PcgGenerationFingerprint.VerifyFiles(PcgGenerationFingerprint.Read(receipt));
                if(!proxy){var farMaterial=surface!=null?groundOverviewMaterial:forest.overviewMaterial;
                    proxy=farMaterial.shader.name==PcgForestMaterialContract.AngleShader?PcgForestAngleCards.Build(trees,name+"Overview"):Overview(trees,name+"Overview",surface);
                    AssetDatabase.CreateAsset(proxy,proxyPath);}
                if(surface!=null&&!File.Exists(receipt))
                    PcgGenerationFingerprint.SaveNew(receipt,PcgGenerationFingerprint.FromFiles(new[]{nearPath,proxyPath,proxyPath+".meta"}));
                var holder = new GameObject(name); holder.transform.SetParent(root.transform, false);
                holder.AddComponent<MeshFilter>().sharedMesh = proxy;
                var renderer = holder.AddComponent<MeshRenderer>(); renderer.sharedMaterial = surface!=null?groundOverviewMaterial:forest.overviewMaterial;
                var chunk = holder.AddComponent<MapStreamChunk>(); chunk.relativeFile = relativeChunks + "/" + name + ".bytes";
                chunk.meshBytes = size; chunk.localBounds = proxy.bounds; chunk.material = forest.nearMaterial; chunk.overview = renderer;
                var bounds = chunk.localBounds; bounds.Encapsulate(mesh.bounds); chunk.localBounds = bounds;
                var patch = holder.AddComponent<MapDetailPatch>(); patch.stream = chunk; patch.farRenderer = renderer;
                chunks.Add(chunk); patches.Add(patch); UnityEngine.Object.DestroyImmediate(mesh);
            }
            detail.patches = patches.ToArray(); stream.chunks = chunks.ToArray(); return stream;
        }
    }
}

