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
    /// <summary>Persistent engineering consumer. Published entry points never accept diagnostic declarations.</summary>
    public static class PcgWorldRailEngineering
    {
        public const string Folder="Assets/LocalP1World/RailEngineering";
        internal const string CandidateFolder="Assets/LocalP1World/EngineeringCandidate";
        [Serializable] sealed class Manifest
        {
            public string terrainRevision,pHash,stationHash,sourceHash,profileHash;
            public bool published;public int geometryVersion,bridges,culverts,roadbedChunks,roadbedSegments,rayChecks;
            public long nearBytes;public PcgEngineeringStreamWriter.Payload[] payloads;
        }
        sealed class Part : IDisposable
        {
            public Mesh near,overview;public string name;
            public void Dispose(){if(near)Object.DestroyImmediate(near);if(overview&&overview!=near)Object.DestroyImmediate(overview);}
        }
        public static GameObject BuildOrVerify()
        {
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
            var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);
            var input=PcgBridgeInput.Read(world.world,rail,out string hash);
            var layout=(PcgJsonLayoutSource)world.world.settings.layoutSource;
            return BuildOrVerify(world,map,rail,input.crossings,Path.Combine(Application.streamingAssetsPath,layout.railwayFile),hash,true,Folder,"P1Engineering");
        }
        public static GameObject BuildPublished(PcgWorldPresentation world,MapData map,RailCurveSource rail,string folder,string relativeChunks)
        {
            var input=PcgBridgeInput.Read(world.world,rail,out string hash);
            var layout=(PcgJsonLayoutSource)world.world.settings.layoutSource;
            return BuildOrVerify(world,map,rail,input.crossings,Path.Combine(Application.streamingAssetsPath,layout.railwayFile),hash,true,folder,relativeChunks);
        }
        public static PcgRailEngineeringProfile ValidateProfile(PcgWorldPresentation world)
        {
            // Existing worlds retain their historical engineering asset. New recipes bind their own explicitly.
            var profile=world.railEngineering?world.railEngineering:
                AssetDatabase.LoadAssetAtPath<PcgRailEngineeringProfile>(PcgBridgePreview.ProfilePath);
            if(!profile)throw new InvalidOperationException("缺少桥梁与路基配置，请在世界表现配方中连接 railEngineering。");
            profile.Validate();
            if(profile.railSurface!=world.railSurface)
                throw new InvalidOperationException("桥梁与路基配置的 railSurface 必须引用世界表现配方中的同一轨面资产。");
            if(profile.roadbedFootHalfWidth>world.world.settings.clearance.trackHalfWidth)
                throw new InvalidOperationException("路基坡脚宽度超出世界共享铁路净空。");
            return profile;
        }
        static GameObject BuildOrVerify(PcgWorldPresentation world,MapData map,RailCurveSource rail,PcgBridgeInput.Entry[] spans,string source,string sourceHash,bool published,string folder,string relativeChunks)
        {
            var profile=ValidateProfile(world);
            var stations=world.world.LoadStations(map,rail);var curve=rail.Curves.Single();var points=new Vector3[curve.p.Length/3];
            for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[3*i],curve.p[3*i+1],curve.p[3*i+2])-rail.RootOffset;
            var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
            var manifest=new Manifest{terrainRevision=world.world.mapSource.Revision,pHash=rail.File.pHash,stationHash=stations.SourceHash,sourceHash=sourceHash,
                profileHash=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(profile)).ToString(),geometryVersion=PcgRailGeometryCuts.Version,published=published};
            if(Directory.Exists(folder))
            {
                if(!File.Exists(folder+"/manifest.json"))throw new InvalidOperationException("工程缓存未完整；保留现有文件，先诊断并备份。");
                var saved=JsonUtility.FromJson<Manifest>(File.ReadAllText(folder+"/manifest.json"));
                if(saved.geometryVersion!=manifest.geometryVersion||saved.published!=published||saved.terrainRevision!=manifest.terrainRevision||saved.pHash!=manifest.pHash||
                    saved.stationHash!=manifest.stationHash||saved.sourceHash!=sourceHash||saved.profileHash!=manifest.profileHash)
                    throw new InvalidOperationException("工程输入或生成版本已变化，先明确备份再重生成。");
                return VerifySaved(folder,saved,profile);
            }
            // Reject incomplete official declarations before creating any output directories or assets.
            PcgEngineeringValidation.Inputs(map,spline,rail.RailTopOffset,rail.RootOffset,profile,spans);
            var parts=new List<Part>();GameObject root=null;
            try
            {
                for(int i=0;i<spans.Length;i++)
                {
                    var span=spans[i];Mesh mesh;
                    if(span.kind=="bridge")
                    {
                        var bridge=PcgBridgeGeometry.Build(i,span.sStart,span.sEnd,spline,map,rail.RailTopOffset,profile);
                        if(bridge.footprintCells.Any(id=>map.Layout.IsSettlementCell(id))){Object.DestroyImmediate(bridge.mesh);throw new InvalidOperationException("桥梁侵入聚落占地。");}
                        mesh=bridge.mesh;manifest.bridges++;
                    }
                    else using(var culvert=PcgCulvertGeometry.Build(spline,map,rail.RailTopOffset,span.sStart,span.sEnd,profile))
                    {mesh=Object.Instantiate(culvert.mesh);manifest.culverts++;}
                    parts.Add(new Part{near=mesh,overview=mesh,name="Crossing"+i.ToString("D2")});
                }
                PcgBridgePreview.VerifyForestClearance(map,world,parts.Select(p=>p.near));
                foreach(var roadbed in PcgRoadbedGeometry.Build(spline,map,rail.RailTopOffset,profile,spans))using(roadbed)
                {
                    if(roadbed.skippedWater>0)throw new InvalidOperationException("正式跨水声明之外仍有路基水边缺口。");
                    manifest.roadbedSegments+=roadbed.segments.Length;if(!roadbed.near)continue;
                    parts.Add(new Part{near=Object.Instantiate(roadbed.near),overview=Object.Instantiate(roadbed.overview),name=roadbed.near.name});manifest.roadbedChunks++;
                }
                manifest.rayChecks=PcgEngineeringValidation.Meshes(parts.Select(p=>p.near),spline,rail.RailTopOffset,profile,spans);
                if(PcgEngineeringStreamWriter.Hash(source)!=sourceHash)throw new InvalidOperationException("生成期间工程声明发生变化，请在输入稳定后重试。");
                root=new GameObject(published?"P1 railway engineering":"P1 candidate railway engineering");
                var layer=root.AddComponent<PcgRailEngineeringLayer>();layer.profile=profile;layer.terrainRevision=manifest.terrainRevision;layer.curveHash=manifest.pHash;layer.engineeringFileHash=sourceHash;
                layer.coverageStatus=published?"Published inputs; complete static support and bank checks; runtime validation is separate.":"DIAGNOSTIC CANDIDATE: no publication or daily-scene integration.";
                var writer=new PcgEngineeringStreamWriter(root.transform,profile.railSurface,folder,relativeChunks);
                foreach(var part in parts)writer.Add(part.near,part.overview,part.name);
                writer.Complete();manifest.payloads=writer.payloads.ToArray();manifest.nearBytes=manifest.payloads.Sum(p=>p.bytes);
                PrefabUtility.SaveAsPrefabAsset(root,folder+"/Engineering.prefab");AssetDatabase.SaveAssets();
                File.WriteAllText(folder+"/manifest.json",JsonUtility.ToJson(manifest,true));AssetDatabase.Refresh();
                return VerifySaved(folder,manifest,profile);
            }
            finally{if(root)Object.DestroyImmediate(root);foreach(var part in parts)part.Dispose();}
        }
        static GameObject VerifySaved(string folder,Manifest manifest,PcgRailEngineeringProfile profile)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Engineering.prefab");
            if(!prefab||prefab.GetComponent<PcgRailEngineeringLayer>()?.profile!=profile)throw new InvalidOperationException("工程Prefab或配置引用缺失。");
            var stream=prefab.GetComponent<MapStreamController>();
            if(!stream||stream.profile!=profile.railSurface.budget||!stream.detail||stream.detail.profile!=profile.railSurface.detail||stream.chunks.Length!=manifest.payloads.Length||stream.detail.patches.Length!=stream.chunks.Length)
                throw new InvalidOperationException("工程加载预算、近远配置或块引用缺失。");
            string root=Path.GetFullPath(Path.Combine(Application.streamingAssetsPath,"WildernessChunks"));
            foreach(var payload in manifest.payloads)
            {
                string path=Path.GetFullPath(Path.Combine(root,payload.file));
                if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!File.Exists(path)||PcgEngineeringStreamWriter.Hash(path)!=payload.sha256)
                    throw new InvalidOperationException("工程近景数据缺失或校验失败："+payload.file);
                var chunk=stream.chunks.SingleOrDefault(c=>c&&c.relativeFile==payload.file);var filter=chunk?chunk.GetComponent<MeshFilter>():null;
                if(!chunk||chunk.meshBytes!=payload.bytes||!chunk.overview||chunk.material!=profile.railSurface.material||!filter||!filter.sharedMesh)
                    throw new InvalidOperationException("工程分块渲染引用不完整："+payload.file);
            }
            return prefab;
        }
        public static void BuildCandidateCache()
        {
            const string output="Library/P1EngineeringCache";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Use the independent validation project.");
                var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-crossingCandidate");if(at<0)throw new Exception("Explicit candidate required.");
                string source=Path.GetFullPath(args[at+1]);string hash=PcgEngineeringStreamWriter.Hash(source);
                var input=JsonUtility.FromJson<PcgBridgeInput.FileData>(File.ReadAllText(source));
                var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);
                var first=BuildOrVerify(world,map,rail,input.crossings,source,hash,false,CandidateFolder,"P1EngineeringCandidate");
                var before=PcgEngineeringStreamWriter.Hash(CandidateFolder+"/Engineering.prefab");
                var second=BuildOrVerify(world,map,rail,input.crossings,source,hash,false,CandidateFolder,"P1EngineeringCandidate");
                if(first!=second||before!=PcgEngineeringStreamWriter.Hash(CandidateFolder+"/Engineering.prefab"))throw new Exception("Verified cache was not reused.");
                File.Copy(CandidateFolder+"/manifest.json",output+"/manifest.json",true);
                File.WriteAllText(output+"/verified.txt",$"PASS: generated/reused persistent combined engineering cache; chunks={first.GetComponent<MapStreamController>().chunks.Length}; actual profile/budget/LOD/payload hashes verified. No saved scene. Candidate cache cannot be reused by published entry point.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        internal static GameObject PrepareCandidateCache(string source)
        {
            source=Path.GetFullPath(source);var input=JsonUtility.FromJson<PcgBridgeInput.FileData>(File.ReadAllText(source));
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);
            return BuildOrVerify(world,map,rail,input.crossings,source,PcgEngineeringStreamWriter.Hash(source),false,CandidateFolder,"P1EngineeringCandidate");
        }
        public static void VerifyPublishedInputs()
        {
            const string output="Library/P1EngineeringPublished";Directory.CreateDirectory(output);
            try{BuildOrVerify();File.WriteAllText(output+"/verified.txt","PASS: published cache generated or verified.\n");EditorApplication.Exit(0);}
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}
