using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class MapNativeMeshBaker
    {
        const string Version="native-mesh-v1-lossless";
        const string AssetsFolder="Assets/GeneratedNativeMapMeshes";
        public sealed class Result {public int built,reused;}
        [MenuItem("Snowrail/生成或复用选中配方的原生网格")]
        static void Selected()
        {
            var recipe=Selection.activeObject as MapNativeMeshBakeRecipe;
            if(!recipe)throw new InvalidOperationException("请先选择原生网格烘焙配方。");
            var r=Bake(recipe);Debug.Log($"原生网格：新建 {r.built}，复用 {r.reused}。");
        }
        public static Result Bake(MapNativeMeshBakeRecipe recipe)
        {
            if(!recipe||!recipe.catalog||!AssetDatabase.Contains(recipe.catalog)||recipe.relativeFiles.Length==0)
                throw new InvalidOperationException("Missing saved catalog or source list.");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("This native mesh recipe currently supports Windows x64 only.");
            if(recipe.relativeFiles.Any(string.IsNullOrWhiteSpace)||recipe.relativeFiles.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=recipe.relativeFiles.Length)
                throw new InvalidDataException("Empty or duplicate source path.");
            string root=Path.GetFullPath(Path.Combine(Application.streamingAssetsPath,"WildernessChunks"))+Path.DirectorySeparatorChar;
            string catalogPath=AssetDatabase.GetAssetPath(recipe.catalog);
            var previousEntries=recipe.catalog.entries;
            var relativeFiles=(string[])recipe.relativeFiles.Clone();
            var paths=relativeFiles.Select(p=>Path.GetFullPath(Path.Combine(root,p))).ToArray();
            if(paths.Any(p=>!p.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!File.Exists(p)))throw new InvalidDataException("Invalid source below WildernessChunks.");
            var entries=new MapNativeChunkCatalog.Entry[paths.Length];var result=new Result();
            // Do not change the live catalog until every new entry has completed.
            for(int i=0;i<paths.Length;i++){
                string sourceHash=HashFile(paths[i]);
                string key=Hash(Encoding.UTF8.GetBytes(Version+"|"+Application.unityVersion+"|win64|"+relativeFiles[i]+"|"+sourceHash)).ToLowerInvariant();
                string cache=Path.Combine("Library/NativeMapBake",key),metadata=Path.Combine(cache,"entry.json");
                MapNativeChunkCatalog.Entry entry=null;
                if(File.Exists(metadata)){
                    try{entry=JsonUtility.FromJson<MapNativeChunkCatalog.Entry>(File.ReadAllText(metadata));}catch(ArgumentException){entry=null;}
                }else entry=previousEntries.FirstOrDefault(e=>e.relativeFile==relativeFiles[i]);
                string bundle=entry==null?null:Path.Combine(Application.streamingAssetsPath,"NativeMapMeshes",entry.bundleFile??"");
                if(entry==null||entry.relativeFile!=relativeFiles[i]||entry.sourceSha256!=sourceHash||entry.bundleFile!="mesh-"+key
                    ||entry.crc==0||!File.Exists(bundle)||HashFile(bundle)!=entry.bundleSha256)entry=null;
                if(entry!=null){entries[i]=entry;result.reused++;continue;}
                Directory.CreateDirectory(cache);
                entry=Build(paths[i],relativeFiles[i],sourceHash,key,cache);
                File.WriteAllText(metadata,JsonUtility.ToJson(entry,true));
                entries[i]=entry;result.built++;
            }
            var catalog=AssetDatabase.LoadAssetAtPath<MapNativeChunkCatalog>(catalogPath);
            if(!catalog)throw new InvalidOperationException("Destination catalog disappeared during build.");
            string before=JsonUtility.ToJson(catalog);
            var temp=ScriptableObject.CreateInstance<MapNativeChunkCatalog>();temp.entries=entries;
            bool changed=JsonUtility.ToJson(temp)!=before;Object.DestroyImmediate(temp);
            if(changed){catalog.entries=entries;EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();}
            return result;
        }
        static MapNativeChunkCatalog.Entry Build(string source,string relative,string sourceHash,string key,string cache)
        {
            var data=MapMeshFile.Read(source);Mesh mesh;
            using(var upload=new MapMeshUpload(data,"native-"+key)){
                while(upload.NextStage!="gpu upload")upload.Step();mesh=upload.Take();
            }
            var bounds=mesh.bounds;
            if(!AssetDatabase.IsValidFolder(AssetsFolder))AssetDatabase.CreateFolder("Assets","GeneratedNativeMapMeshes");
            string asset=AssetsFolder+"/"+key+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(asset);
            var serializedMesh=new SerializedObject(mesh);var readable=serializedMesh.FindProperty("m_IsReadable");
            if(readable==null){Object.DestroyImmediate(mesh);throw new InvalidOperationException("Missing mesh readability property.");}
            readable.boolValue=false;serializedMesh.ApplyModifiedPropertiesWithoutUndo();
            if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(existing);}
            else AssetDatabase.CreateAsset(mesh,asset);
            AssetDatabase.SaveAssets();
            var settings=new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var compression=settings.FindProperty("VertexChannelCompressionMask");
            if(compression==null)throw new InvalidOperationException("Vertex compression setting unavailable; cannot guarantee lossless geometry.");
            int saved=compression.intValue;
            string bundleName="mesh-"+key;
            try{
                compression.intValue=0;settings.ApplyModifiedPropertiesWithoutUndo();
                var manifest=BuildPipeline.BuildAssetBundles(cache,new[]{new AssetBundleBuild{assetBundleName=bundleName,assetNames=new[]{asset},addressableNames=new[]{"mesh"}}},
                    BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode,BuildTarget.StandaloneWindows64);
                if(!manifest)throw new IOException("Native mesh build failed.");
            }finally{
                settings.Update();compression=settings.FindProperty("VertexChannelCompressionMask");
                compression.intValue=saved;settings.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.SaveAssets();
            }
            if(HashFile(source)!=sourceHash)throw new IOException("Source changed while baking; catalog not replaced.");
            string path=Path.Combine(cache,bundleName);
            if(!BuildPipeline.GetCRCForAssetBundle(path,out uint crc)||crc==0)throw new IOException("Native build has no CRC.");
            string output=Path.Combine(Application.streamingAssetsPath,"NativeMapMeshes");Directory.CreateDirectory(output);
            File.Copy(path,Path.Combine(output,bundleName),true);
            return new MapNativeChunkCatalog.Entry{relativeFile=relative,bundleFile=bundleName,meshName="mesh",crc=crc,
                meshBytes=data.Bytes,vertices=data.vertices.Length,indices=data.triangles.Length,nearBounds=bounds,
                sourceSha256=sourceHash,bundleSha256=HashFile(path)};
        }
        static string Hash(byte[] bytes){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","");}
        public static string HashFile(string path){using(var h=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");}
    }
}
