using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools
{
    public static class PcgSceneDeliveryManifest
    {
        [MenuItem("Snowrail/沙盘交付/导出轻量协作文件清单")]
        public static void Export()
        {
            var files = new HashSet<string>(AssetDatabase.GetDependencies("Assets/Scenes/SandboxMap.unity", true));
            // Include code and assembly boundaries, not every generated mesh or unrelated review scene.
            foreach (string file in Directory.GetFiles("Assets", "*", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (path.Contains("/CodexSandboxDeliveryBridge.") || path.Contains("/SandboxDeliveryAudit.")) continue;
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (new[]{".cs",".asmdef",".asmref",".rsp",".dll"}.Contains(extension) || path.Contains("/Resources/"))
                    files.UnionWith(AssetDatabase.GetDependencies(path, true));
            }
            foreach (string folder in new[]{"Packages","ProjectSettings"})
                foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) files.Add(file.Replace('\\','/'));
            // Render pipeline and build settings use GUID references outside the scene's dependency graph.
            foreach (string file in files.Where(p=>p.StartsWith("ProjectSettings/")).ToArray())
                foreach (Match match in Regex.Matches(File.ReadAllText(file), @"guid: ([0-9a-f]{32})"))
                {
                    string path=AssetDatabase.GUIDToAssetPath(match.Groups[1].Value);
                    if (path.EndsWith(".unity")) continue; // Other scenes belong to other work; this is a sandbox-only smoke project.
                    if (!string.IsNullOrEmpty(path)) files.UnionWith(AssetDatabase.GetDependencies(path,true));
                }
            foreach (string file in Directory.GetFiles("Assets/StreamingAssets", "*", SearchOption.AllDirectories)) files.Add(file.Replace('\\','/'));
            // Package asset paths are virtual aliases into Library/PackageCache, not distributable files.
            // Unity restores registry packages from manifest.json + packages-lock.json on a fresh machine.
            var packageFiles = new HashSet<string>(Directory.GetFiles("Packages", "*", SearchOption.AllDirectories).Select(p=>p.Replace('\\','/')));
            files.RemoveWhere(p=>p.StartsWith("Packages/") && !packageFiles.Contains(p));
            foreach (string file in files.ToArray())
            {
                if (File.Exists(file+".meta")) files.Add(file+".meta");
                string parent=Path.GetDirectoryName(file)?.Replace('\\','/');
                while (!string.IsNullOrEmpty(parent) && parent.StartsWith("Assets/"))
                {
                    if (File.Exists(parent+".meta")) files.Add(parent+".meta");
                    parent=Path.GetDirectoryName(parent)?.Replace('\\','/');
                }
            }
            string output="Library/SandboxDelivery"; Directory.CreateDirectory(output);
            File.WriteAllLines(output+"/share-files.txt",files.Where(File.Exists).OrderBy(p=>p));
            var large=files.Where(File.Exists).Where(p=>new FileInfo(p).Length>=100L*1024*1024).ToArray();
            if(large.Length>0) throw new InvalidOperationException("协作依赖含大于 100 MiB 文件："+string.Join(",",large));
            Debug.Log("SANDBOX_SHARE_MANIFEST_READY: "+output+"/share-files.txt");
        }
    }
}
