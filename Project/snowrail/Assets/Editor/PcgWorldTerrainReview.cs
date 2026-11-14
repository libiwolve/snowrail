using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgWorldTerrainReview
    {
        public const string ScenePath = PcgLocalScenePaths.BuildStages+"/P1TerrainReviewLocal.unity";
        public const string Cache = "Assets/LocalP1Terrain";
        public const string Chunks = "Assets/StreamingAssets/WildernessChunks/P1TerrainLocal";
        public const string ProfilePath = PcgP1WorldAssets.Folder + "/P1Presentation.asset";

        [MenuItem("Snowrail/开发诊断/P1生成中间层/生成地形分块")]
        public static void Build()
        {
            BuildPersistent();
            if(Application.isBatchMode)EditorApplication.Exit(0);
        }

        internal static void BuildPersistent(PcgWorldPresentation requested=null)
        {
            PcgLocalScenePaths.Ensure();
            if (HasGeneratedFiles(Cache) || HasGeneratedFiles(Chunks) || File.Exists(ScenePath))
                throw new InvalidOperationException("本地P1地形已生成。请先打开验收场景；重生成入口将另行备份已有版本。");
            var profile = requested?requested:EnsureProfile();
            if (!profile.world || !profile.terrainMaterial || !profile.terrainDetail || !profile.terrainBudget ||
                profile.chunkCells < 8 || profile.chunkCells > 64 || profile.overviewStride < 1 ||
                profile.chunkCells % profile.overviewStride != 0)
                throw new InvalidOperationException("P1表现配置不完整，分块格数必须能整除总览采样间隔。");
            bool shared=profile.sharedSurface;
            string cache=shared?"Assets/LocalP1World/SharedSurface":Cache;
            string relative=shared?"P1SharedSurface":"P1TerrainLocal";
            string chunkFolder="Assets/StreamingAssets/WildernessChunks/"+relative;
            if(shared&&(HasGeneratedFiles(cache)||HasGeneratedFiles(chunkFolder)))throw new InvalidOperationException("共同地表缓存已存在，不覆盖。");
            // Opening a single scene unloads assets referenced only by editor stack locals.
            string profilePath=AssetDatabase.GetAssetPath(profile);
            var previous = EditorSceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);
            Directory.CreateDirectory(cache); Directory.CreateDirectory(chunkFolder); AssetDatabase.Refresh();
            profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(profilePath);
            if(!profile)throw new InvalidOperationException("无法重读地形配方："+profilePath);
            PcgTerrainSurfaceProfile surfaceConfig=null;
            var terrainWorld=profile.world;
            if(shared)
            {
                if(profile.sharedSurface.world!=profile.world||!profile.groundForestOverviewMaterial)throw new InvalidOperationException("首次共同地表配方必须绑定源世界及贴地远景材质。");
                // The authoritative town footprints must exist before terrain protection.
                terrainWorld=PcgWorldTowns.BuildLocal(profile,out _);
                surfaceConfig=UnityEngine.Object.Instantiate(profile.sharedSurface);surfaceConfig.world=terrainWorld;surfaceConfig.name="Surface";
                AssetDatabase.CreateAsset(surfaceConfig,cache+"/Surface.asset");
            }
            var map = terrainWorld.LoadMapData();
            if(shared)terrainWorld.LoadFinalRail(map);
            var protectedSurface=shared?new MapProtectedSurface(map,surfaceConfig):null;
            var root = new GameObject(shared?"P1 共同地表 · 聚落铁路水岸保护":"P1 权威地形 · 尚未接入铁路与植被");
            root.transform.position = profile.world.mapSource.RootOffset;
            var detail = root.AddComponent<MapDetailController>(); detail.profile = profile.terrainDetail; detail.refreshedByStreaming = true;
            var stream = root.AddComponent<MapStreamController>(); stream.detail = detail; stream.profile = profile.terrainBudget;
            var patches = new List<MapDetailPatch>(); var chunks = new List<MapStreamChunk>();
            long bytes = 0, farBytes = 0, largest = 0; int id = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int row = 0; row < map.Rows; row += profile.chunkCells)
            for (int col = 0; col < map.Cols; col += profile.chunkCells)
            {
                string number = (id++).ToString("D4");
                float floor=map.MinHeight-terrainWorld.settings.terrain.skirtDepth;
                var near = shared?PcgProtectedTerrainGeometry.Detail(protectedSurface,col,row,profile.chunkCells,floor,"Terrain"+number):PcgWorldTerrainGeometry.Detail(map, profile, col, row, "Terrain" + number);
                var far = shared?PcgProtectedTerrainOverview.Build(protectedSurface,surfaceConfig,col,row,profile.chunkCells,floor,"Overview"+number,out _):PcgWorldTerrainGeometry.Overview(map, profile, col, row, "Overview" + number);
                if(shared){PcgTerrainMeshAppearance.Apply(near,map,profile);PcgTerrainMeshAppearance.Apply(far,map,profile);PcgTerrainMeshAppearance.PrepareOverview(far,profile.terrainMaterial);}
                long size = MapMeshWriter.Write(near, chunkFolder + "/Terrain" + number + ".bytes");
                string overviewPath=cache+(shared?"/Overview.asset":"/Overview0000.asset");
                if (id == 1) AssetDatabase.CreateAsset(far,overviewPath);
                else AssetDatabase.AddObjectToAsset(far,overviewPath);
                var holder = new GameObject("地形 " + number); holder.transform.SetParent(root.transform, false);
                holder.AddComponent<MeshFilter>().sharedMesh = far;
                var renderer = holder.AddComponent<MeshRenderer>(); renderer.sharedMaterial = profile.terrainMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var chunk = holder.AddComponent<MapStreamChunk>();
                chunk.relativeFile = relative+"/Terrain" + number + ".bytes";
                chunk.meshBytes = size; chunk.localBounds = near.bounds;
                var bounds = chunk.localBounds; bounds.Encapsulate(far.bounds); chunk.localBounds = bounds;
                chunk.material = profile.terrainMaterial; chunk.overview = renderer;
                var patch = holder.AddComponent<MapDetailPatch>(); patch.stream = chunk; patch.farRenderer = renderer;
                chunks.Add(chunk); patches.Add(patch);
                bytes += size; largest = Math.Max(largest, size); farBytes += far.vertexCount * 36L + far.triangles.Length * 4L;
                UnityEngine.Object.DestroyImmediate(near);
                if (id % 100 == 0) Debug.Log("P1 terrain chunks: " + id);
            }
            detail.patches = patches.ToArray(); stream.chunks = chunks.ToArray();
            if(shared&&surfaceConfig.sharedTopNormals)
            {
                var result=PcgTerrainNormalBake.Apply(stream.chunks,Mathf.CeilToInt(map.Cols/(float)profile.chunkCells));
                bytes=result.nearBytes;farBytes=result.farBytes;
                largest=0;foreach(var chunk in stream.chunks)largest=Math.Max(largest,chunk.meshBytes);
            }
            if(shared){var main=AssetDatabase.LoadMainAssetAtPath(cache+"/Overview.asset");main.name="Overview";EditorUtility.SetDirty(main);}
            var light = new GameObject("Sun").AddComponent<Light>(); light.type = LightType.Directional;
            light.intensity = 1.1f; light.transform.rotation = Quaternion.Euler(35, -35, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.65f, .72f, .78f);
            var camera = new GameObject("Main Camera").AddComponent<Camera>(); camera.tag = "MainCamera";
            camera.orthographic = true; camera.orthographicSize = map.Rows * .92f;
            camera.nearClipPlane = .1f; camera.farClipPlane = 6000;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.67f, .75f, .80f);
            var center = root.transform.position + new Vector3(map.Cols * map.CellW * .5f, 0, map.Rows * .75f);
            camera.transform.position = center + new Vector3(0, 1900, -1200); camera.transform.LookAt(center);
            detail.observers = new[] { camera }; detail.Refresh();
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.Refresh();
            Directory.CreateDirectory("Library/P1TerrainEvidence");
            File.WriteAllText("Library/P1TerrainEvidence/build.txt", $"Terrain-only integration; not train acceptance.\nCells={map.Cells.Length}\nChunks={chunks.Count}\nNearPayloadBytes={bytes}\nLargestChunkBytes={largest}\nResidentOverviewBytes={farBytes}\nBuildSeconds={watch.Elapsed.TotalSeconds:F2}\n");
            if (!Application.isBatchMode) { EditorSceneManager.SetActiveScene(previous); EditorSceneManager.CloseScene(scene, true); }
        }

        static bool HasGeneratedFiles(string folder) => Directory.Exists(folder) &&
            Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Any(path => !path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase));

        static PcgWorldPresentation EnsureProfile()
        {
            var current = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(ProfilePath);
            if (current) return current;
            var world = PcgP1WorldAssets.Ensure();
            var profile = ScriptableObject.CreateInstance<PcgWorldPresentation>(); profile.world = world;
            profile.name = "P1Presentation";
            var material = new Material(Shader.Find("Snowrail/Journey Art")); material.name = "P1Terrain";
            AssetDatabase.CreateAsset(material, PcgP1WorldAssets.Folder + "/P1Terrain.mat"); profile.terrainMaterial = material;
            var detail = ScriptableObject.CreateInstance<MapDetailProfile>(); detail.name = "P1TerrainDetail";
            detail.referenceTreeHeight = 1.5f; detail.enterNearPixels = 8; detail.leaveNearPixels = 6; detail.focusRadius = 45;
            AssetDatabase.CreateAsset(detail, PcgP1WorldAssets.Folder + "/P1TerrainDetail.asset"); profile.terrainDetail = detail;
            var budget = ScriptableObject.CreateInstance<MapStreamingProfile>(); budget.name = "P1TerrainBudget";
            budget.maxResidentChunks = 32; budget.maxMeshMiB = 48; budget.prefetchRadius = 130; budget.releaseDelay = 3;
            AssetDatabase.CreateAsset(budget, PcgP1WorldAssets.Folder + "/P1TerrainBudget.asset"); profile.terrainBudget = budget;
            AssetDatabase.CreateAsset(profile, ProfilePath); AssetDatabase.SaveAssets(); return profile;
        }
    }
}
