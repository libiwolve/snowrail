using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Explicit persistent upgrade of the existing independent daily scene.
    /// Builds from the saved town world; never regenerates authoritative PCG input.</summary>
    public static class PcgProtectedWorldGeneration
    {
        const string Folder="Assets/LocalP1World/SharedSurface";
        const string Relative="P1SharedSurface";
        const string Chunks="Assets/StreamingAssets/WildernessChunks/"+Relative;
        const string Inputs=Folder+"/inputs.json";
        const string TerrainCheckpoint=Folder+"/terrain-checkpoint.json";
        [Serializable] sealed class Record
        {
            public string revision,curveHash,presentationHash,scene,backup,inputDigest;
            public int terrainChunks,forestChunks;
            public long terrainNearBytes,terrainFarBytes,forestFarBytes;
            public bool sceneSaved;
        }

        [MenuItem("Snowrail/开发诊断/P1生成中间层/接入共同地表与贴地植被")]
        public static void Run()
        {
            try { Build();if(Application.isBatchMode)EditorApplication.Exit(0); }
            catch(Exception e){Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
        }
        static void Build()
        {
            if(Application.isPlaying||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                throw new InvalidOperationException("本次升级仅允许独立工程的编辑状态。");
            bool resume=Environment.GetCommandLineArgs().Contains("-resumeSharedSurface");
            if(resume&&PcgTerrainPublication.Recover("shared-generation"))AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            PcgTerrainPublication.RequireSettled();
            if(!resume&&(Directory.Exists(Folder)||Directory.Exists(Chunks)))
                throw new InvalidOperationException("共同地表输出已存在；不会覆盖或重复生成。请先检查已有结果。");
            if(resume&&(!Directory.Exists(Folder)||!Directory.Exists(Chunks)||File.Exists(Folder+"/manifest.json")))
                throw new InvalidOperationException("仅可显式恢复未保存场景的中断生成。");
            if(!File.Exists(PcgLandmarkScene.ScenePath))throw new FileNotFoundException("需要现有持久长途沙盘。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
            var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
            var config=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/Settings/ArtGuides/P1ProtectedSurface.asset");
            var forestMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/ArtGuides/P1GroundForestOverview.mat");
            if(!presentation||!config||!forestMaterial||config.world!=presentation.world)
                throw new InvalidOperationException("共同地表必须绑定已保存的同一城镇世界和贴地远树材质。");
            config.Validate();
            var fingerprint=PcgGenerationFingerprint.Capture(presentation,config,forestMaterial,PcgLandmarkScene.ScenePath);
            if(resume)
            {
                PcgGenerationFingerprint.RequireSame(PcgGenerationFingerprint.Read(Inputs),fingerprint);
                PcgGenerationFingerprint.VerifyFiles(PcgGenerationFingerprint.Read(TerrainCheckpoint));
            }
            var streams=Object.FindObjectsOfType<MapStreamController>();
            var terrain=streams.Single(s=>s.chunks.Length>0&&s.chunks[0].relativeFile.StartsWith("P1TerrainLocal/",StringComparison.Ordinal));
            var forest=streams.Single(s=>s.chunks.Length>0&&s.chunks[0].relativeFile.StartsWith("P1ForestLocal/",StringComparison.Ordinal));
            if(terrain.chunks.Any(c=>c.transform.parent!=terrain.transform)||forest.chunks.Any(c=>c.transform.parent!=forest.transform))
                throw new InvalidOperationException("分块层级已改变，拒绝猜测替换范围。");
            string backup=Path.GetFullPath("../.unity-riverbend-sandbox-backups/shared-surface-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(backup);
            File.Copy(PcgLandmarkScene.ScenePath,Path.Combine(backup,"P1JourneyDressedLocal.unity"));
            File.Copy(PcgLandmarkScene.ScenePath+".meta",Path.Combine(backup,"P1JourneyDressedLocal.unity.meta"));
            File.Copy(PcgWorldEnvironment.ProfilePath,Path.Combine(backup,"Presentation.asset"));
            var map=presentation.world.LoadMapData();var rail=presentation.world.LoadFinalRail(map);
            var surface=new MapProtectedSurface(map,config);
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(Chunks);AssetDatabase.Refresh();
            if(!resume)PcgGenerationFingerprint.SaveNew(Inputs,fingerprint);
            var cached=resume?AssetDatabase.LoadAllAssetsAtPath(Folder+"/Overview.asset").OfType<Mesh>().ToDictionary(m=>m.name):null;
            // Unity names the first/main object after its asset file on import.
            if(resume&&cached.TryGetValue("Overview",out var first)){cached.Remove("Overview");cached.Add("Overview0000",first);}
            int expectedChunks=Mathf.CeilToInt(map.Cols/(float)presentation.chunkCells)*Mathf.CeilToInt(map.Rows/(float)presentation.chunkCells);
            if(resume&&(cached.Count!=expectedChunks||Directory.GetFiles(Chunks,"Terrain*.bytes").Length!=expectedChunks))
                throw new InvalidOperationException("地形缓存未完整，不能按完整地形阶段恢复。");
            var report=new Record{revision=presentation.world.mapSource.Revision,curveHash=rail.File.pHash,
                scene=PcgLandmarkScene.ScenePath,backup=backup,inputDigest=fingerprint.digest};
            var replacement=new GameObject("Shared terrain staging");
            var chunks=new List<MapStreamChunk>();var patches=new List<MapDetailPatch>();int id=0;
            float floor=map.MinHeight-presentation.world.settings.terrain.skirtDepth;
            for(int row=0;row<map.Rows;row+=presentation.chunkCells)
            for(int col=0;col<map.Cols;col+=presentation.chunkCells)
            {
                string number=(id++).ToString("D4");
                Mesh far;Bounds nearBounds;long size;
                if(resume)
                {
                    far=cached["Overview"+number];var saved=MapMeshFile.Read(Chunks+"/Terrain"+number+".bytes");size=saved.Bytes;
                    nearBounds=new Bounds(saved.vertices[0],Vector3.zero);foreach(var p in saved.vertices)nearBounds.Encapsulate(p);
                }
                else
                {
                    var near=PcgProtectedTerrainGeometry.Detail(surface,col,row,presentation.chunkCells,floor,"Terrain"+number);
                    far=PcgProtectedTerrainOverview.Build(surface,config,col,row,presentation.chunkCells,floor,"Overview"+number,out _);
                    PcgTerrainMeshAppearance.Apply(near,map,presentation);PcgTerrainMeshAppearance.Apply(far,map,presentation);
                    PcgTerrainMeshAppearance.PrepareOverview(far,presentation.terrainMaterial);
                    size=MapMeshWriter.Write(near,Chunks+"/Terrain"+number+".bytes");nearBounds=near.bounds;Object.DestroyImmediate(near);
                    if(id==1)AssetDatabase.CreateAsset(far,Folder+"/Overview.asset");
                    else AssetDatabase.AddObjectToAsset(far,Folder+"/Overview.asset");
                }
                if(size>terrain.profile.maxMeshMiB*1024L*1024L)throw new InvalidOperationException("地形单块超过加载预算。");
                var holder=new GameObject("地形 "+number);holder.transform.SetParent(replacement.transform,false);
                holder.AddComponent<MeshFilter>().sharedMesh=far;
                var renderer=holder.AddComponent<MeshRenderer>();renderer.sharedMaterial=presentation.terrainMaterial;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var chunk=holder.AddComponent<MapStreamChunk>();chunk.relativeFile=Relative+"/Terrain"+number+".bytes";
                chunk.meshBytes=size;chunk.material=presentation.terrainMaterial;chunk.overview=renderer;
                var bounds=nearBounds;bounds.Encapsulate(far.bounds);chunk.localBounds=bounds;
                var patch=holder.AddComponent<MapDetailPatch>();patch.stream=chunk;patch.farRenderer=renderer;
                chunks.Add(chunk);patches.Add(patch);report.terrainNearBytes+=size;report.terrainFarBytes+=PcgTerrainMeshAppearance.Payload(far);
                if(id%100==0)Debug.Log("Shared surface terrain: "+id);
            }
            AssetDatabase.SaveAssets();
            if(!resume)
            {
                var files=Directory.GetFiles(Chunks,"Terrain*.bytes").Concat(new[]{Folder+"/Overview.asset",Folder+"/Overview.asset.meta"});
                PcgGenerationFingerprint.SaveNew(TerrainCheckpoint,PcgGenerationFingerprint.FromFiles(files));
            }
            var newForest=PcgWorldForest.BuildInto(null,map,presentation,Folder+"/Forest",Relative+"/Forest",surface,forestMaterial,resume);
            report.terrainChunks=chunks.Count;report.forestChunks=newForest.chunks.Length;
            foreach(var chunk in newForest.chunks)report.forestFarBytes+=PcgTerrainMeshAppearance.Payload(chunk.overview.GetComponent<MeshFilter>().sharedMesh);
            // A long bake may overlap external DS/user edits. Do not publish meshes
            // from the earlier snapshot under changed inputs.
            PcgGenerationFingerprint.RequireSame(fingerprint,PcgGenerationFingerprint.Capture(presentation,config,forestMaterial,PcgLandmarkScene.ScenePath));
            var publication=PcgTerrainPublication.Begin("shared-generation",
                (config.sharedTopNormals?chunks.Select(c=>"Assets/StreamingAssets/WildernessChunks/"+c.relativeFile):Enumerable.Empty<string>())
                .Concat(new[]{Folder+"/Overview.asset",PcgLandmarkScene.ScenePath,PcgWorldEnvironment.ProfilePath,
                    AssetDatabase.GetAssetPath(config),Folder+"/manifest.json"}).ToArray());
            if(config.sharedTopNormals)
            {
                var normals=PcgTerrainNormalBake.Apply(chunks.ToArray(),Mathf.CeilToInt(map.Cols/(float)presentation.chunkCells));
                report.terrainNearBytes=normals.nearBytes;report.terrainFarBytes=normals.farBytes;
            }
            // Keep controller identities: train camera/focus links can refer to them.
            Replace(terrain,chunks.ToArray(),patches.ToArray());
            Replace(forest,newForest.chunks,newForest.detail.patches);
            Object.DestroyImmediate(replacement);Object.DestroyImmediate(newForest.gameObject);
            terrain.name="P1 共同地表 · 聚落铁路水岸保护";
            var main=AssetDatabase.LoadMainAssetAtPath(Folder+"/Overview.asset");main.name="Overview";EditorUtility.SetDirty(main);
            presentation.sharedSurface=config;presentation.groundForestOverviewMaterial=forestMaterial;
            EditorUtility.SetDirty(presentation);AssetDatabase.SaveAssets();
            report.presentationHash=AssetDatabase.GetAssetDependencyHash(PcgWorldEnvironment.ProfilePath).ToString();
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),PcgLandmarkScene.ScenePath))throw new IOException("共同地表场景保存失败。");
            report.sceneSaved=true;File.WriteAllText(Folder+"/manifest.json",JsonUtility.ToJson(report,true));AssetDatabase.Refresh();
            publication.Commit();
            Debug.Log("Shared surface persistent scene saved: "+JsonUtility.ToJson(report));
        }
        static void Replace(MapStreamController destination,MapStreamChunk[] chunks,MapDetailPatch[] patches)
        {
            var prefab=PrefabUtility.GetOutermostPrefabInstanceRoot(destination.gameObject);
            if(prefab)PrefabUtility.UnpackPrefabInstance(prefab,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            foreach(var old in destination.chunks)Object.DestroyImmediate(old.gameObject);
            foreach(var chunk in chunks)chunk.transform.SetParent(destination.transform,false);
            destination.chunks=chunks;destination.detail.patches=patches;
        }
    }
}
