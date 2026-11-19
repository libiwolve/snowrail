using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Recover stale imported references from existing files; never regenerate or rewrite the world.</summary>
    public static class PcgEnvironmentReferences
    {
        public static string[] Missing(GameObject prefab)
        {
            var errors=new List<string>();
            if(!prefab)return new[]{"Environment.prefab 未导入或文件缺失"};
            foreach(var stream in prefab.GetComponentsInChildren<MapStreamController>(true))
            {
                if(stream.chunks==null){errors.Add(stream.name+": 分块列表缺失");continue;}
                for(int i=0;i<stream.chunks.Length;i++)
                {
                    var chunk=stream.chunks[i];
                    if(!chunk){errors.Add(stream.name+": 分块引用 #"+i+" 缺失");continue;}
                    string name=stream.name+"/"+chunk.name;var filter=chunk.GetComponent<MeshFilter>();
                    if(!chunk.overview)errors.Add(name+": 远景 Renderer 缺失");
                    if(!chunk.material)errors.Add(name+": 近景材质缺失");
                    if(chunk.overview && !chunk.overview.sharedMaterial)errors.Add(name+": 远景材质缺失");
                    if(!filter || !filter.sharedMesh)errors.Add(name+": 远景 Mesh 缺失");
                    if(string.IsNullOrEmpty(chunk.relativeFile) || !File.Exists(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile)))
                        errors.Add(name+": 近景文件缺失 "+chunk.relativeFile);
                }
            }
            return errors.ToArray();
        }
        public static GameObject LoadVerified()
        {
            string path=PcgWorldEnvironment.Folder+"/Environment.prefab";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);var missing=Missing(prefab);
            if(missing.Length==0)return prefab;
            // External cache copies can change .meta files while Unity still holds the old GUID map.
            // Refresh that map before asking for dependencies: unresolved GUIDs are otherwise omitted.
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);missing=Missing(prefab);
            if(missing.Length==0)return prefab;
            // A copied .meta may retain its timestamp, so Refresh can miss the identity change.
            // Unresolved GUIDs are absent from GetDependencies: inspect the local cache metadata directly.
            ImportChangedIdentities(PcgWorldEnvironment.Folder);
            ImportChangedIdentities(Path.GetDirectoryName(PcgWorldRailSurface.PrefabPath));
            // A transferred cache may be present on disk before all of its dependencies have imported.
            // Import leaves GUIDs, source assets, scenes and user edits intact.
            var dependencies=AssetDatabase.GetDependencies(path,true)
                .Concat(AssetDatabase.GetDependencies(PcgWorldRailSurface.PrefabPath,true))
                .Where(p=>p.StartsWith("Assets/",StringComparison.Ordinal) && File.Exists(p) &&
                    (p.EndsWith(".asset",StringComparison.OrdinalIgnoreCase) || p.EndsWith(".mat",StringComparison.OrdinalIgnoreCase)))
                .Distinct().OrderBy(p=>p).ToArray();
            foreach(string dependency in dependencies)Import(dependency);
            Import(PcgWorldRailSurface.PrefabPath);Import(path);
            prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);missing=Missing(prefab);
            if(missing.Length>0)throw new InvalidOperationException("环境资源引用仍不完整（已重新导入现有文件，未重生成地图）：\n"+string.Join("\n",missing));
            Debug.Log("P1 环境资源引用已从现有文件恢复；本地地图和场景未重生成。");
            return prefab;
        }
        static void Import(string path)
        {
            if(File.Exists(path))AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
        }
        static void ImportChangedIdentities(string folder)
        {
            if(!Directory.Exists(folder))return;
            foreach(string meta in Directory.EnumerateFiles(folder,"*.meta",SearchOption.AllDirectories))
            {
                string asset=meta.Substring(0,meta.Length-5).Replace('\\','/');
                if(!File.Exists(asset))continue;
                string line=File.ReadLines(meta).FirstOrDefault(value=>value.StartsWith("guid:",StringComparison.Ordinal));
                if(line==null)continue;
                string diskGuid=line.Substring(5).Trim();
                if(diskGuid.Length!=32)continue;
                if(!string.Equals(diskGuid,AssetDatabase.AssetPathToGUID(asset),StringComparison.OrdinalIgnoreCase))
                {
                    // Timestamp-only refresh can retain a stale source identity even across editor restarts.
                    // Invalidate metadata content with YAML whitespace, then restore its exact bytes.
                    ReloadMetadata(meta);
                    Import(asset);
                    if(!string.Equals(diskGuid,AssetDatabase.AssetPathToGUID(asset),StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("资源导入身份与磁盘仍不一致："+asset+"；保留文件，未改写GUID。");
                }
            }
        }
        static void ReloadMetadata(string path)
        {
            byte[] original=File.ReadAllBytes(path);
            byte[] invalidated=new byte[original.Length+1];Array.Copy(original,invalidated,original.Length);invalidated[original.Length]=10;
            string backup="Library/P1EnvironmentReferences/metadata-backups/"+Guid.NewGuid().ToString("N")+".meta";
            Directory.CreateDirectory(Path.GetDirectoryName(backup));File.WriteAllBytes(backup,original);
            try
            {
                File.WriteAllBytes(path,invalidated);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            }
            finally
            {
                // Preserve an external edit if another process changed the file during refresh.
                if(!File.ReadAllBytes(path).SequenceEqual(invalidated))
                    throw new IOException("资源元数据在刷新期间被外部修改，未覆盖；原内容备份："+backup);
                File.WriteAllBytes(path,original);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            }
        }
    }
}
