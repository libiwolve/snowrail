using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgWorldRailSurface
    {
        public const string Folder = "Assets/LocalP1World/RailSurface";
        public const string Chunks = "Assets/StreamingAssets/WildernessChunks/P1RailSurfaceLocal";
        public const string PrefabPath = Folder + "/RailSurface.prefab";
        [Serializable] sealed class Manifest
        {
            public string terrainRevision, pHash, profileHash;
            public int chunks, sleepers;
            public long nearBytes, overviewBytes;
        }

        public static PcgRailSurfaceProfile EnsureProfile()
        {
            var presentation = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
            if (!presentation || !presentation.stationPlatform || !presentation.terrainMaterial)
                throw new InvalidOperationException("先准备P1表现及实际列车配置。");
            if (presentation.railSurface) { presentation.railSurface.Validate(); return presentation.railSurface; }
            string folder = PcgP1WorldAssets.Folder;
            var profile = AssetDatabase.LoadAssetAtPath<PcgRailSurfaceProfile>(folder+"/P1RailSurface.asset");
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<PcgRailSurfaceProfile>(); profile.name = "P1RailSurface";
                profile.train = presentation.stationPlatform.train; profile.material = presentation.terrainMaterial;
                var detail = ScriptableObject.CreateInstance<MapDetailProfile>(); detail.name = "P1RailSurfaceDetail";
                detail.referenceTreeHeight = profile.sleeperWidth; detail.enterNearPixels = 8; detail.leaveNearPixels = 5; detail.focusRadius = 50;
                AssetDatabase.CreateAsset(detail, folder+"/P1RailSurfaceDetail.asset"); profile.detail = detail;
                var budget = ScriptableObject.CreateInstance<MapStreamingProfile>(); budget.name = "P1RailSurfaceBudget";
                budget.maxResidentChunks = 16; budget.maxMeshMiB = 16; budget.prefetchRadius = 100; budget.releaseDelay = 3;
                AssetDatabase.CreateAsset(budget, folder+"/P1RailSurfaceBudget.asset"); profile.budget = budget;
                AssetDatabase.CreateAsset(profile, folder+"/P1RailSurface.asset");
            }
            profile.Validate(); presentation.railSurface = profile; EditorUtility.SetDirty(presentation); AssetDatabase.SaveAssets(); return profile;
        }

        [MenuItem("Snowrail/沙盘表现/P1 长途地图/生成或校验本地钢轨与枕木")]
        public static void BuildSelected()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请在编辑状态生成铁路表现。");
            EnsureProfile();
            var presentation = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
            Selection.activeObject = BuildLocal(presentation, out string report); Debug.Log(report);
        }

        public static GameObject BuildLocal(PcgWorldPresentation presentation, out string report)
        {
            if (!presentation || !presentation.world || !presentation.railSurface) throw new InvalidOperationException("缺少铁路表现配方。");
            var profile = presentation.railSurface; profile.Validate();
            var map = presentation.world.LoadMapData(); var rail = presentation.world.LoadFinalRail(map);
            if (profile.HalfWidth > presentation.world.settings.clearance.trackHalfWidth)
                throw new InvalidOperationException("铁路表面超出共享净空半宽，须先同步净空配置。");
            string dependency = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(profile)).ToString();
            if (Directory.Exists(Folder) || Directory.Exists(Chunks))
            {
                var manifestPath = Folder+"/manifest.json";
                if (!File.Exists(manifestPath)) throw new InvalidOperationException("本地铁路缓存不完整；保留诊断并备份后再重生成。");
                var existing = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
                if (existing == null || existing.pHash != rail.File.pHash || existing.terrainRevision != presentation.world.mapSource.Revision || existing.profileHash != dependency)
                    throw new InvalidOperationException("本地铁路配方或来源已经改变；需显式备份重生成。");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                VerifyPersisted(prefab, existing.chunks);
                report = "PASS: retained existing rail surface assets; no regeneration.\n"+JsonUtility.ToJson(existing,true); return prefab;
            }
            Directory.CreateDirectory(Folder); Directory.CreateDirectory(Chunks); AssetDatabase.Refresh();
            var root = new GameObject("P1钢轨与枕木 · 最终曲线");
            var detailController = root.AddComponent<MapDetailController>(); detailController.profile = profile.detail; detailController.refreshedByStreaming = true;
            var stream = root.AddComponent<MapStreamController>(); stream.profile = profile.budget; stream.detail = detailController;
            var chunks = new List<MapStreamChunk>(); var patches = new List<MapDetailPatch>();
            var manifest = new Manifest { terrainRevision = presentation.world.mapSource.Revision, pHash = rail.File.pHash, profileHash = dependency };
            try
            {
                foreach (var curve in rail.Curves)
                foreach (var part in PcgRailSurfaceGeometry.Build(curve, rail.RootOffset, rail.RailTopOffset, profile))
                using (part)
                {
                    string name = "RailSurface"+chunks.Count.ToString("D3");
                    long bytes = MapMeshWriter.Write(part.near,Chunks+"/"+name+".bytes");
                    if (bytes > profile.budget.maxMeshMiB*1024L*1024L) throw new InvalidOperationException("单块铁路超过加载预算。");
                    // Save a clone so disposing the build result never destroys a persistent asset.
                    var overview = Object.Instantiate(part.overview); overview.name = name+"Overview";
                    AssetDatabase.CreateAsset(overview,Folder+"/"+overview.name+".asset");
                    var holder = new GameObject(name); holder.transform.SetParent(root.transform,false);
                    holder.AddComponent<MeshFilter>().sharedMesh = overview;
                    var renderer = holder.AddComponent<MeshRenderer>(); renderer.sharedMaterial = profile.material;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var chunk = holder.AddComponent<MapStreamChunk>(); chunk.relativeFile = "P1RailSurfaceLocal/"+name+".bytes";
                    chunk.material = profile.material; chunk.meshBytes = bytes; chunk.overview = renderer;
                    var bounds = part.near.bounds; bounds.Encapsulate(overview.bounds);
                    // Map coordinates reach thousands of units; keep float roundoff inside the culling envelope.
                    bounds.Expand(.004f); chunk.localBounds = bounds;
                    var patch = holder.AddComponent<MapDetailPatch>(); patch.stream = chunk; patch.farRenderer = renderer;
                    chunks.Add(chunk); patches.Add(patch);
                    manifest.sleepers += part.sleepers; manifest.nearBytes += bytes; manifest.overviewBytes += overview.vertexCount*36L+overview.triangles.Length*4L;
                }
                if (chunks.Count == 0) throw new InvalidOperationException("最终线路没有可生成的钢轨。");
                stream.chunks = chunks.ToArray(); detailController.patches = patches.ToArray(); manifest.chunks = chunks.Count;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root,PrefabPath); AssetDatabase.SaveAssets();
                VerifyPersisted(prefab,manifest.chunks);
                report = "PASS: verified final curve rail surface, shared train gauge, roundtripped streamed meshes and persistent overview.\n"+
                    "Steel/sleepers only; embankments, bridge supports, stations and runtime acceptance remain separate.\n"+JsonUtility.ToJson(manifest,true);
                File.WriteAllText(Folder+"/manifest.json",JsonUtility.ToJson(manifest,true)); File.WriteAllText(Folder+"/build-report.txt",report);
                AssetDatabase.Refresh(); return prefab;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void VerifyPersisted(GameObject prefab, int count)
        {
            if (!prefab) throw new InvalidOperationException("铁路Prefab丢失。");
            var stream = prefab.GetComponent<MapStreamController>(); var detail = prefab.GetComponent<MapDetailController>();
            if (!stream || !detail || stream.chunks.Length != count || detail.patches.Length != count || stream.detail != detail)
                throw new InvalidOperationException("铁路加载配置或分块引用丢失。");
            foreach (var chunk in stream.chunks)
            {
                if (!chunk || !chunk.overview || !chunk.material || !chunk.GetComponent<MeshFilter>().sharedMesh ||
                    !EditorUtility.IsPersistent(chunk.GetComponent<MeshFilter>().sharedMesh)) throw new InvalidOperationException("铁路网格引用不是持久资产。");
                var mesh = MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile));
                if (mesh.Bytes != chunk.meshBytes) throw new InvalidDataException("铁路网格负载与预算记录不同。");
                foreach (var vertex in mesh.vertices)
                    if (!chunk.localBounds.Contains(vertex)) throw new InvalidDataException("铁路裁剪边界没有覆盖近景网格。");
            }
        }

        public static void BuildAndVerify()
        {
            const string evidence = "Library/P1RailSurfaceEvidence"; Directory.CreateDirectory(evidence);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Use the independent validation project.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                EnsureProfile(); var profile = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                BuildLocal(profile,out string report); BuildLocal(profile,out string reuse);
                File.WriteAllText(evidence+"/verified.txt",report+"\n"+reuse); EditorApplication.Exit(0);
            }
            catch (Exception error) { File.WriteAllText(evidence+"/verified.txt","FAIL\n"+error); EditorApplication.Exit(1); }
        }
    }
}
