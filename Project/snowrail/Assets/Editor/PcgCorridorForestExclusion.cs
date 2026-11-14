using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Scene-local forest derivatives for narrow, map-local scenery footprints.</summary>
    public static class PcgCorridorForestExclusion
    {
        [Serializable] sealed class Footprint
        {
            public Bounds bounds;
            public float transition, density;
        }
        [Serializable] sealed class FootprintSet { public Footprint[] zones; }

        // Reuse the exact corridor exclusion when restoring ecological candidates after a site moves.
        internal static List<PcgForestTree> FilterCandidates(IEnumerable<PcgForestTree> trees,
            MapForestInstanceSet models,PcgSiteAppearance[] sites,float margin)
        {
            var footprints=sites.SelectMany(s=>s.zones.Select(z=>{
                var bounds=z.bounds;bounds.Expand(new Vector3(2*margin,0,2*margin));
                return new Footprint{bounds=bounds,transition=s.treeTransitionWidth,density=Mathf.Clamp01(s.treeEdgeDensity)};
            })).ToArray();
            var radii=new Dictionary<Mesh,float>();
            return trees.Where(t=>Keeps(t,models,radii,footprints)).ToList();
        }

        public static int Apply(Transform worldRoot, PcgSiteAppearance[] sites, PcgWorldPresentation profile,
            IMapSurface surface, string assetFolder, string relativeFolder, string corridorFingerprint)
        {
            if (!worldRoot || !profile || !profile.vegetation || surface == null ||
                sites == null || sites.Length == 0 || string.IsNullOrWhiteSpace(corridorFingerprint))
                throw new ArgumentException("廊道排树需要地图根、同源地表、森林配方、分段占地及指纹。");
            if (Application.isPlaying) throw new InvalidOperationException("请退出 Play 后更新廊道森林。");
            if (!profile.vegetation.shareTreeModels)
                throw new InvalidOperationException("廊道排树只支持共享树模型森林，不能跳过旧合并网格森林。");

            float margin = profile.world.settings.clearance.siteEdgeMargin;
            var footprints = new List<Footprint>();
            foreach (var site in sites)
            {
                if (!site || site.zones == null || site.zones.Length == 0)
                    throw new ArgumentException("廊道缺少分段净空范围。");
                foreach (var zone in site.zones)
                {
                    var bounds = zone.bounds;
                    bounds.Expand(new Vector3(2 * margin, 0, 2 * margin));
                    footprints.Add(new Footprint { bounds = bounds, transition = site.treeTransitionWidth,
                        density = Mathf.Clamp01(site.treeEdgeDensity) });
                }
            }

            var controllers = worldRoot.GetComponentsInChildren<MapStreamController>(true);
            var chunks = worldRoot.GetComponentsInChildren<MapStreamChunk>(true);
            var forestControllers = controllers.Where(s => s.profile == profile.vegetation.budget ||
                (s.detail && s.detail.profile == profile.vegetation.detail) || s.chunks.Any(c => c && c.forestInstances)).ToArray();
            foreach (var stream in forestControllers)
            {
                if (stream.Loading) throw new InvalidOperationException("森林正在加载，请完成加载后再修订缓存。");
                if (stream.chunks.Any(c => c && (!chunks.Contains(c) || !c.forestInstances)))
                    throw new InvalidOperationException("森林控制器包含地图根以外或非共享树模型分块：" + stream.name);
            }
            if (forestControllers.Length == 0)
                throw new InvalidOperationException("地图根下没有可修订的共享模型森林控制器。");

            var details = worldRoot.GetComponentsInChildren<MapDetailController>(true);
            string streamRoot = Application.streamingAssetsPath + "/WildernessChunks/";
            string settingsHash = Hash128.Compute(corridorFingerprint + "|" +
                JsonUtility.ToJson(new FootprintSet { zones = footprints.ToArray() }) + "|" +
                AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(profile)) + "|" +
                string.Join("|", new[] { "PcgCorridorForestExclusion", "PcgForestAngleCards", "PcgForestGroundProxy", "PcgWorldForest" }
                    .Select(n => PcgGenerationFingerprint.HashFile("Assets/Editor/" + n + ".cs")))).ToString();
            assetFolder = assetFolder.TrimEnd('/', '\\');
            relativeFolder = relativeFolder.TrimEnd('/', '\\');
            int removed = 0;
            foreach (var chunk in chunks.Where(c => c.forestInstances))
            {
                var toMap=worldRoot.worldToLocalMatrix*chunk.transform.localToWorldMatrix;
                var mapBounds=new Bounds(toMap.MultiplyPoint3x4(chunk.localBounds.center),Vector3.zero);
                foreach(float x in new[]{chunk.localBounds.min.x,chunk.localBounds.max.x})
                foreach(float y in new[]{chunk.localBounds.min.y,chunk.localBounds.max.y})
                foreach(float z in new[]{chunk.localBounds.min.z,chunk.localBounds.max.z})mapBounds.Encapsulate(toMap.MultiplyPoint3x4(new Vector3(x,y,z)));
                if(Mathf.Abs(toMap.MultiplyVector(Vector3.right).magnitude-1)>.001f||Mathf.Abs(toMap.MultiplyVector(Vector3.up).magnitude-1)>.001f||Mathf.Abs(toMap.MultiplyVector(Vector3.forward).magnitude-1)>.001f)
                    throw new InvalidDataException("森林廊道排树不支持缩放的块："+chunk.name);
                // Only a broad-phase candidate test; removal always tests each narrow zone below.
                float reach = new Vector2(mapBounds.size.x, mapBounds.size.z).magnitude;
                var nearby = footprints.Where(f => Near(mapBounds, f.bounds, reach + f.transition)).ToArray();
                if (nearby.Length == 0) continue;
                var models = chunk.forestInstances;
                string input = streamRoot + chunk.relativeFile;
                var saved = MapForestFile.Read(input, 48L << 20, models.revision);
                if (Mathf.Abs(models.referenceHeight - profile.vegetation.referenceHeight) > .00001f ||
                    saved.trees.Select(t => (t.palette, t.variant)).Distinct().Any(key =>
                        models.Model(key.palette, key.variant) != profile.vegetation.Model(new PcgForestTree { palette = key.palette, variant = key.variant })))
                    throw new InvalidDataException("森林树形与配方不一致，不能换用不同冠幅清退：" + chunk.name);
                var radii = new Dictionary<Mesh, float>();
                var trees = saved.trees.Where(t => {var mapped=t;mapped.position=toMap.MultiplyPoint3x4(t.position);return Keeps(mapped, models, radii, nearby);}).ToList();
                if (trees.Count == saved.trees.Length) continue;
                removed += saved.trees.Length - trees.Count;
                if (trees.Count == 0)
                {
                    chunk.Release();
                    foreach (var stream in controllers) stream.chunks = stream.chunks.Where(c => c != chunk).ToArray();
                    foreach (var detail in details) detail.patches = detail.patches.Where(p => !p || p.stream != chunk).ToArray();
                    Object.DestroyImmediate(chunk.gameObject);
                    continue;
                }

                var material = chunk.overview.sharedMaterial;
                string shader = material.shader.name;
                if (shader != PcgForestMaterialContract.AngleShader && shader != "Snowrail/Journey Forest Ground Proxy")
                    throw new InvalidDataException("未知森林远景材质：" + shader);
                string signature = Hash128.Compute(settingsHash + "|" + PcgGenerationFingerprint.HashFile(input) + "|" +
                    AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(models)) + "|" +
                    AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(material))).ToString();
                string name = chunk.name + "-" + signature;
                string relative = relativeFolder + "/" + name + ".bytes";
                string output = streamRoot + relative;
                if (string.Equals(Path.GetFullPath(input), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("不能覆盖廊道排树的输入缓存。");
                string meshPath = assetFolder + "/" + name + ".asset";
                var generated = shader == PcgForestMaterialContract.AngleShader
                    ? PcgForestAngleCards.Build(trees, name)
                    : PcgWorldForest.Overview(trees, name, surface);
                Mesh mesh;
                try
                {
                    mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if (mesh) VerifyMesh(generated, mesh);
                    if (File.Exists(output)) MapForestWriter.Verify(trees, MapForestFile.Read(output, 48L << 20, models.revision));
                    else MapForestWriter.Write(trees, models.revision, output);
                    if (!mesh)
                    {
                        if (File.Exists(meshPath)) throw new IOException("远景缓存路径已有非网格文件：" + meshPath);
                        Directory.CreateDirectory(assetFolder); AssetDatabase.Refresh();
                        AssetDatabase.CreateAsset(generated, meshPath); mesh = generated; generated = null;
                    }
                }
                finally { if (generated) Object.DestroyImmediate(generated); }
                chunk.Release();
                chunk.relativeFile = relative; chunk.meshBytes = trees.Count * 144L;
                chunk.overview.GetComponent<MeshFilter>().sharedMesh = mesh;
                var bounds = mesh.bounds;
                foreach (var tree in trees)
                {
                    var b = models.Model(tree.palette, tree.variant).bounds;
                    float scale = tree.height / models.referenceHeight;
                    bounds.Encapsulate(new Bounds(tree.position + b.center * scale, b.size * scale));
                }
                chunk.localBounds = bounds;
                EditorUtility.SetDirty(chunk);
            }
            return removed;
        }

        static bool Near(Bounds chunk, Bounds zone, float reach) =>
            chunk.max.x + reach >= zone.min.x && chunk.min.x - reach <= zone.max.x &&
            chunk.max.z + reach >= zone.min.z && chunk.min.z - reach <= zone.max.z;

        static bool Keeps(PcgForestTree tree, MapForestInstanceSet models, Dictionary<Mesh, float> radii, Footprint[] footprints)
        {
            var mesh = models.Model(tree.palette, tree.variant);
            if (!radii.TryGetValue(mesh, out float unitRadius))
            {
                var b = mesh.bounds;
                unitRadius = new Vector2(Mathf.Abs(b.center.x) + b.extents.x,
                    Mathf.Abs(b.center.z) + b.extents.z).magnitude / models.referenceHeight;
                radii.Add(mesh, unitRadius);
            }
            float radius = unitRadius * tree.height, density = 1;
            foreach (var footprint in footprints)
            {
                var b = footprint.bounds;
                float dx = Mathf.Max(0, Mathf.Max(b.min.x - tree.position.x, tree.position.x - b.max.x));
                float dz = Mathf.Max(0, Mathf.Max(b.min.z - tree.position.z, tree.position.z - b.max.z));
                float distanceSquared = dx * dx + dz * dz;
                if (distanceSquared <= radius * radius) return false;
                if (footprint.transition > 0)
                    density = Mathf.Min(density, Mathf.Lerp(footprint.density, 1,
                        Mathf.Clamp01(Mathf.Sqrt(distanceSquared) / footprint.transition)));
            }
            // Same deterministic transition sample as PcgPlacementMask; no extra random thinning on rerun.
            unchecked
            {
                uint h = (uint)Mathf.RoundToInt(tree.position.x * 100) * 73856093u ^
                    (uint)Mathf.RoundToInt(tree.position.z * 100) * 19349663u;
                h ^= h >> 16; h *= 2246822519u; h ^= h >> 13;
                return (h & 0xFFFFFF) / 16777216f <= density;
            }
        }

        static void VerifyMesh(Mesh expected, Mesh actual)
        {
            if (expected.bounds != actual.bounds || expected.indexFormat != actual.indexFormat ||
                !expected.vertices.SequenceEqual(actual.vertices) || !expected.triangles.SequenceEqual(actual.triangles) ||
                !expected.normals.SequenceEqual(actual.normals) || !expected.colors32.SequenceEqual(actual.colors32) ||
                !expected.uv.SequenceEqual(actual.uv) || !expected.uv2.SequenceEqual(actual.uv2) ||
                !expected.uv3.SequenceEqual(actual.uv3) || !expected.uv4.SequenceEqual(actual.uv4))
                throw new InvalidDataException("廊道远景缓存与同源重建结果不同，保留旧文件：" + AssetDatabase.GetAssetPath(actual));
        }
    }
}
