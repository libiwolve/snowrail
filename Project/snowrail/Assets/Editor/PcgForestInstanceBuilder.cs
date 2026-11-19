using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgForestInstanceBuilder
    {
        public static MapStreamController BuildInto(Transform parent, MapData map, PcgWorldPresentation presentation,
            string assetFolder, string relativeChunks, IMapSurface surface, Material overview,
            List<PcgTracksideLineArt.Pole> poles, bool resume,PcgLandscapeData landscape=null)
        {
            var forest = presentation.vegetation;
            if (overview.shader.name != PcgForestMaterialContract.AngleShader)
                throw new InvalidOperationException("共享树模型需要配套角度图集。");
            string dataFolder = "Assets/StreamingAssets/WildernessChunks/" + relativeChunks;
            if (!resume && (Directory.Exists(assetFolder) || Directory.Exists(dataFolder)))
                throw new InvalidOperationException("森林实例输出已存在；请保留原场景并使用新目录。");
            Directory.CreateDirectory(assetFolder); Directory.CreateDirectory(dataFolder); AssetDatabase.Refresh();
            var models = Capture(forest, assetFolder, resume);
            var root = new GameObject("P1生态植被 · 共享树模型"); root.transform.SetParent(parent, false);
            var detail = root.AddComponent<MapDetailController>(); detail.profile = forest.detail; detail.refreshedByStreaming = true;
            var stream = root.AddComponent<MapStreamController>(); stream.detail = detail; stream.profile = forest.budget;
            var chunks = new List<MapStreamChunk>(); var patches = new List<MapDetailPatch>();
            int index = 0;
            for (int row = 0; row < map.Rows; row += presentation.chunkCells)
            for (int col = 0; col < map.Cols; col += presentation.chunkCells, index++)
            {
                var trees = PcgForestScatter.Filter(map, PcgForestScatter.Candidates(map, presentation.world.settings.biome,
                    forest, col, row, presentation.chunkCells, presentation.chunkCells,landscape), forest);
                if (surface != null) trees = PcgForestScatter.Ground(map, trees, forest, surface);
                if (poles != null) trees.RemoveAll(t => !PcgTracksideLineArt.ClearsTree(t, poles));
                if (trees.Count == 0) continue;
                string name = "Forest" + index.ToString("D4"), dataPath = dataFolder + "/" + name + ".bytes";
                long bytes;
                if (resume && File.Exists(dataPath))
                {
                    var saved = MapForestFile.Read(dataPath, trees.Count * 144L, models.revision);
                    MapForestWriter.Verify(trees, saved); bytes = saved.Bytes;
                }
                else bytes = MapForestWriter.Write(trees, models.revision, dataPath);
                if (bytes > forest.budget.maxMeshMiB * 1024L * 1024L)
                    throw new InvalidOperationException(name + "实例记录超过加载预算。");
                string proxyPath = assetFolder + "/" + name + "Overview.asset";
                var proxy = resume ? AssetDatabase.LoadAssetAtPath<Mesh>(proxyPath) : null;
                if (!proxy)
                {
                    proxy = PcgForestAngleCards.Build(trees, name + "Overview");
                    AssetDatabase.CreateAsset(proxy, proxyPath);
                }
                var holder = new GameObject(name); holder.transform.SetParent(root.transform, false);
                holder.AddComponent<MeshFilter>().sharedMesh = proxy;
                var renderer = holder.AddComponent<MeshRenderer>(); renderer.sharedMaterial = overview;
                var chunk = holder.AddComponent<MapStreamChunk>(); chunk.relativeFile = relativeChunks + "/" + name + ".bytes";
                chunk.meshBytes = bytes; chunk.localBounds = proxy.bounds; chunk.material = models.material;
                chunk.forestInstances = models; chunk.overview = renderer;
                var bounds = chunk.localBounds;
                foreach (var tree in trees)
                {
                    var b = models.Model(tree.palette, tree.variant).bounds;
                    float scale = tree.height / models.referenceHeight;
                    bounds.Encapsulate(new Bounds(tree.position + b.center * scale, b.size * scale));
                }
                chunk.localBounds = bounds;
                var patch = holder.AddComponent<MapDetailPatch>(); patch.stream = chunk; patch.farRenderer = renderer;
                chunks.Add(chunk); patches.Add(patch);
                if (chunks.Count % 64 == 0) AssetDatabase.SaveAssets();
            }
            detail.patches = patches.ToArray(); stream.chunks = chunks.ToArray(); return stream;
        }

        static MapForestInstanceSet Capture(PcgForestProfile profile, string folder, bool resume)
        {
            string path = folder + "/ForestModels.asset";
            string revision = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(profile)).ToString();
            var existing = AssetDatabase.LoadAssetAtPath<MapForestInstanceSet>(path);
            if (resume && existing)
            {
                existing.Validate();
                if (existing.revision != revision) throw new InvalidOperationException("森林断点模型与当前配置不同。");
                return existing;
            }
            var models = ScriptableObject.CreateInstance<MapForestInstanceSet>();
            models.referenceHeight = profile.referenceHeight; models.revision = revision;
            int count = profile.palette ? profile.palette.entries.Length + 1 : 1;
            models.models = new Mesh[count * 3];
            for (int palette = 0; palette < count; palette++) for (int variant = 0; variant < 3; variant++)
                models.models[palette * 3 + variant] = profile.palette ? profile.palette.Model(palette, variant, profile.variants) : profile.variants[variant];
            var material = new Material(profile.nearMaterial) { name = "Shared forest detail", enableInstancing = true };
            material.SetFloat("_TreeInstancesEnabled", 1);
            AssetDatabase.CreateAsset(material, folder + "/SharedForest.mat"); models.material = material;
            AssetDatabase.CreateAsset(models, path); models.Validate(); return models;
        }
    }
}
