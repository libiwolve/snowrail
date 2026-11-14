using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class WinterSandboxSourceInventory
    {
        [MenuItem("Snowrail/开发诊断/列出当前沙盘交付源文件")]
        static void Capture()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)
                throw new InvalidOperationException("请在编译完成后的编辑模式核对源文件。");
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            if(!p||!p.frozenLakes||!p.frozenLakes.enabled||!p.publishJourneyLocation)throw new InvalidDataException("当前配方缺少已接入的冰缘或列车地点发布。");
            var manifest=PcgGenerationFingerprint.Capture(p,p.sharedSurface,p.groundForestOverviewMaterial,null);
            var files=new HashSet<string>(manifest.files.Select(f=>f.path),StringComparer.Ordinal);
            // Branch/exploration variants and classroom tuning are loaded explicitly after base generation.
            foreach(var extra in new[]{"Assets/Art/GrainBranchTrain/GrainBranchTrain.prefab",WinterFoodWorldSource.Folder+"/Inputs/grain-branch-graph-04.json",WinterFoodWorldSource.Folder+"/ExplorationFog.asset",WinterFoodWorldSource.Folder+"/ClassroomJourney.asset"}){
                if(!File.Exists(extra))throw new FileNotFoundException(extra);
                foreach(var entry in AssetDatabase.GetDependencies(extra,true)){
                    if(entry.StartsWith("Resources/",StringComparison.Ordinal)||entry.StartsWith("Library/",StringComparison.Ordinal))continue;
                    files.Add(entry);if(File.Exists(entry+".meta"))files.Add(entry+".meta");
                }
            }
            if(files.Any(s=>s.StartsWith("Assets/Local",StringComparison.Ordinal)||s.StartsWith("Assets/StreamingAssets/WildernessChunks/",StringComparison.Ordinal)))
                throw new InvalidDataException("源依赖含本地生成结果，无法无缓存复现。");
            var dir=Path.GetFullPath("../../美术/主项目集成-2026-11-13/source-delivery/"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(dir);PcgGenerationFingerprint.SaveNew(Path.Combine(dir,"generation-inputs.json"),PcgGenerationFingerprint.FromFiles(files));
            Debug.Log("当前沙盘源输入已列出："+dir);
        }
    }
}
