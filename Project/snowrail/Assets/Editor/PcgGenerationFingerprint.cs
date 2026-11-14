using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Content-based generation identity. Reads source bytes, not prepared map
    /// cells; modified files with unchanged length/time/revision are still detected.</summary>
    public static class PcgGenerationFingerprint
    {
        [Serializable] public sealed class Entry { public string path,sha256; }
        [Serializable] public sealed class Document
        { public int schema=1;public string unityVersion,digest;public Entry[] files; }
        static readonly string[] Builders={"PcgProtectedWorldGeneration","PcgGenerationFingerprint","PcgProtectedTerrainGeometry","PcgProtectedTerrainOverview","PcgSurfaceError","PcgTerrainMeshAppearance","PcgTerrainNormalField","PcgTerrainNormalBake","PcgTerrainPublication","PcgWorldTerrainGeometry","PcgWorldForest","PcgForestGroundProxy","MapMeshWriter"};

        public static Document Capture(PcgWorldPresentation presentation,PcgTerrainSurfaceProfile surface,Material forest,string scene)
        {
            if(!presentation||!surface||!forest||presentation.world!=surface.world)throw new InvalidOperationException("生成输入不完整或不是同一世界。");
            surface.Validate();var world=presentation.world;
            if(!(world.mapSource is IPcgFileInput map)||!(world.settings.layoutSource is IPcgFileInput layout))
                throw new InvalidOperationException("可替换地图/布局输入必须实现IPcgFileInput，明确列出其外部数据依赖后才能安全恢复生成。");
            var paths=new HashSet<string>(StringComparer.Ordinal);
            foreach(var root in new UnityEngine.Object[]{presentation,surface,forest})
            {
                string path=AssetDatabase.GetAssetPath(root);if(string.IsNullOrEmpty(path))throw new InvalidOperationException("生成输入必须是已保存资产。");
                foreach(string dependency in AssetDatabase.GetDependencies(path,true))Add(dependency);
            }
            if(!string.IsNullOrEmpty(scene))Add(scene);foreach(string path in map.InputFiles)Add(path);foreach(string path in layout.InputFiles)Add(path);
            Add(Streaming(world.curveFile));Add(Streaming(world.stationFile));
            foreach(string folder in new[]{"Assets/Scripts/Map/PCG","Assets/Scripts/Map/Presentation","Assets/Scripts/Train"})
                foreach(string source in Directory.GetFiles(folder,"*.cs",SearchOption.AllDirectories))Add(source);
            foreach(string builder in Builders)Add("Assets/Editor/"+builder+".cs");
            if(string.IsNullOrEmpty(scene))
            {
                // Unity's serialized dependency list may omit local shader #includes on a clean import.
                Add("Assets/Shaders/JourneyLighting.hlsl");
                foreach(string builder in Directory.GetFiles("Assets/Editor","*.cs",SearchOption.AllDirectories))Add(builder);
                foreach(string asset in new[]{PcgBridgePreview.ProfilePath,PcgTrainJourneyScene.ProfilePath,PcgLandmarkKit.ProfilePath,PcgFrozenCascadeAssets.ProfilePath,
                    PcgFrozenCascadeAssets.Folder+"/FrozenCascades.prefab"})foreach(string dependency in AssetDatabase.GetDependencies(asset,true))Add(dependency);
            }
            Add("ProjectSettings/ProjectVersion.txt");Add("Packages/manifest.json");Add("Packages/packages-lock.json");
            return FromFiles(paths);
            void Add(string path)
            {
                if(path=="Resources/unity_builtin_extra"||path=="Library/unity default resources")return;
                string relative=Relative(path);if(!File.Exists(Physical(relative)))throw new FileNotFoundException("生成依赖缺失",relative);
                paths.Add(relative);if(File.Exists(Physical(relative+".meta")))paths.Add(relative+".meta");
            }
        }
        public static Document FromFiles(IEnumerable<string> paths)
        {
            var entries=paths.Select(Relative).Distinct(StringComparer.Ordinal).OrderBy(p=>p,StringComparer.Ordinal)
                .Select(p=>new Entry{path=p,sha256=HashFile(p)}).ToArray();
            var doc=new Document{unityVersion=Application.unityVersion,files=entries};doc.digest=Digest(doc);return doc;
        }
        public static void RequireSame(Document saved,Document current)
        {
            Validate(saved);Validate(current);
            if(saved.digest==current.digest)return;
            var old=saved.files.ToDictionary(f=>f.path,f=>f.sha256,StringComparer.Ordinal);
            var now=current.files.ToDictionary(f=>f.path,f=>f.sha256,StringComparer.Ordinal);
            var changed=old.Keys.Union(now.Keys).Where(p=>!old.TryGetValue(p,out var a)||!now.TryGetValue(p,out var b)||a!=b).Take(8);
            throw new InvalidDataException("生成输入已变化，拒绝混用旧缓存。请保留旧输出并显式生成新版本："+string.Join(", ",changed));
        }
        public static void SaveNew(string path,Document document)
        {
            Validate(document);using(var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write),new UTF8Encoding(false)))writer.Write(JsonUtility.ToJson(document,true));
        }
        public static Document Read(string path)
        {
            if(!File.Exists(path))throw new InvalidDataException("旧缓存缺少输入指纹，无法证明可安全恢复；不会给旧产物补签当前版本。");
            var doc=JsonUtility.FromJson<Document>(File.ReadAllText(path));Validate(doc);return doc;
        }
        public static void VerifyFiles(Document document)=>RequireSame(document,FromFiles(document.files.Select(f=>f.path)));
        static void Validate(Document doc)
        {
            if(doc==null||doc.schema!=1||doc.files==null||doc.files.Length==0||doc.files.Any(f=>f==null||string.IsNullOrEmpty(f.path)||string.IsNullOrEmpty(f.sha256))||
               doc.files.Select(f=>f.path).Distinct(StringComparer.Ordinal).Count()!=doc.files.Length||doc.digest!=Digest(doc))throw new InvalidDataException("生成指纹不完整或内容被改动。");
        }
        static string Digest(Document doc)
        {
            string content=doc.schema+"\n"+doc.unityVersion+"\n"+string.Join("\n",doc.files.Select(f=>f.path+"\0"+f.sha256));
            using(var hash=SHA256.Create())return Hex(hash.ComputeHash(Encoding.UTF8.GetBytes(content)));
        }
        public static string HashFile(string path){using(var hash=SHA256.Create())using(var file=File.OpenRead(Physical(path)))return Hex(hash.ComputeHash(file));}
        static string Physical(string path)
        {
            if(File.Exists(path)||!path.StartsWith("Packages/",StringComparison.Ordinal))return path;
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
            if(package==null)return path;
            return Path.Combine(package.resolvedPath,path.Substring(("Packages/"+package.name+"/").Length));
        }
        static string Hex(byte[] bytes)=>BitConverter.ToString(bytes).Replace("-","");
        static string Relative(string path)
        {
            string root=Path.GetFullPath(".")+Path.DirectorySeparatorChar,full=Path.GetFullPath(path);
            if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("生成依赖必须位于可复制的工程目录内："+path);
            return full.Substring(root.Length).Replace('\\','/');
        }
        static string Streaming(string file)
        {
            if(string.IsNullOrWhiteSpace(file))throw new InvalidDataException("未指定线路/站区文件。");
            string root=Path.GetFullPath(Application.streamingAssetsPath)+Path.DirectorySeparatorChar,path=Path.GetFullPath(Path.Combine(root,file));
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("线路/站区文件越界。");return path;
        }
    }
}
