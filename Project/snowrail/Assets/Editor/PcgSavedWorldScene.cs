using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Open the persistent result without re-running generation/preparation.
    /// Full logical verification remains in bootstrap before gameplay consumers start.</summary>
    public static class PcgSavedWorldScene
    {
        public static string Open()
        {
            PcgTerrainPublication.RequireSettled();
            PcgColdWorldRecipe.RequirePublished();
            if(Application.isPlaying)throw new InvalidOperationException("请在编辑状态打开已保存沙盘。");
            if(!File.Exists(PcgLandmarkScene.ScenePath))throw new FileNotFoundException("本地长途沙盘尚未生成。");
            if(SceneManager.GetActiveScene().path!=PcgLandmarkScene.ScenePath||SceneManager.sceneCount!=1)
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath,OpenSceneMode.Single);
            return Verify(SceneManager.GetActiveScene());
        }
        public static string Verify(Scene scene)
        {
            PcgTerrainPublication.RequireSettled();
            var roots=scene.GetRootGameObjects();
            var world=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
            if(!world.world||!world.world.mapSource||!world.mapSystem||!world.consumers||
                string.IsNullOrWhiteSpace(world.expectedTerrainRevision)||string.IsNullOrWhiteSpace(world.expectedCurveHash)||string.IsNullOrWhiteSpace(world.expectedStationHash))
                throw new InvalidDataException("保存场景的世界或版本绑定缺失。");
            if(world.world.mapSource.Revision!=world.expectedTerrainRevision)throw new InvalidDataException("保存场景与地图归档版本不同；请保留旧场景并主动生成新版本。");
            if(world.surfaceProfile&&world.surfaceProfile.world!=world.world)throw new InvalidDataException("保存地表与世界不同源。");
            if(PcgBranchPreparation.ContentFingerprint(world.branches)!=(world.expectedBranchFingerprint??""))
                throw new InvalidDataException("保存场景与支线来源/净空不同。");
            if(world.places && world.places.ContentFingerprint!=world.expectedPlaceFingerprint || !world.places&&!string.IsNullOrEmpty(world.expectedPlaceFingerprint))
                throw new InvalidDataException("保存场景与地点来源/占地不同。");
            if(PcgSettlementStopRegions.ContentFingerprint(world.settlementStops)!=(world.expectedStopFingerprint??""))
                throw new InvalidDataException("保存场景与停靠点/入镇路来源不同。");
            if(world.landscape&&(!world.surfaceProfile||world.landscape.ContentFingerprint!=world.expectedLandscapeFingerprint)||!world.landscape&&!string.IsNullOrEmpty(world.expectedLandscapeFingerprint))
                throw new InvalidDataException("保存场景的山系与森林适生输入缺失或改变。");
            var curve=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Streaming(world.world.curveFile)));
            if(curve==null||curve.curves==null||curve.curves.Length==0||curve.curves.Any(c=>c==null||c.p==null||c.p.Length<6||c.p.Length%3!=0)||
               string.IsNullOrWhiteSpace(curve.signature)||curve.terrainRevision!=world.expectedTerrainRevision||
               !string.Equals(curve.pHash,world.expectedCurveHash,StringComparison.OrdinalIgnoreCase)||
               !string.Equals(RailCurveContract.HashPackage(curve.curves),world.expectedCurveHash,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("保存场景与实际线路点数组不同。");
            using(var sha=SHA256.Create())
            {
                string text=File.ReadAllText(Streaming(world.world.stationFile));
                string hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");
                if(!string.Equals(hash,world.expectedStationHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("保存场景与站区内容不同。");
            }
            var streams=roots.SelectMany(r=>r.GetComponentsInChildren<MapStreamController>(true)).ToArray();
            if(streams.Length==0)throw new InvalidDataException("保存场景没有环境分块。");
            int chunks=0;
            foreach(var stream in streams)
            {
                if(!stream.profile||!stream.detail||!stream.detail.profile||stream.chunks.Length==0||stream.detail.patches.Length!=stream.chunks.Length)
                    throw new InvalidDataException("保存场景的分块控制器配置不完整。");
                foreach(var chunk in stream.chunks)
                {
                    if(!chunk||!chunk.material||!chunk.overview||!chunk.overview.GetComponent<MeshFilter>()||!chunk.overview.GetComponent<MeshFilter>().sharedMesh||
                        !File.Exists(Streaming("WildernessChunks/"+chunk.relativeFile)))throw new InvalidDataException("保存场景有缺失的分块文件或资源引用。");
                    if(chunk.forestInstances)
                    {
                        chunk.forestInstances.Validate();
                        if(chunk.material!=chunk.forestInstances.material)throw new InvalidDataException("森林分块实例材质与模型组不一致。");
                    }
                    chunks++;
                }
                if(stream.detail.patches.Any(p=>!p||!p.stream||!stream.chunks.Contains(p.stream)))throw new InvalidDataException("保存场景的远近分块绑定不一致。");
            }
            return "已打开保存版本："+streams.Length+"层 / "+chunks+"块。资源引用与线路/站区版本匹配；未重新生成或加载整张逻辑地图。完整逻辑验签在进入运行时执行。";
        }
        static string Streaming(string relative)
        {
            string root=Path.GetFullPath(Application.streamingAssetsPath)+Path.DirectorySeparatorChar;
            string path=Path.GetFullPath(Path.Combine(root,relative??""));
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("分块或数据路径越界。");return path;
        }
    }
}
