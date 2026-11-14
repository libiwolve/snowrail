using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.IO.Compression;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgNativeBakeReview
    {
        const string Settings="Assets/Settings/LongJourneyP1/";
        static string output;
        static MapNativeChunkCatalog.Entry[] entries;
        static int i;
        static AssetBundleCreateRequest open;
        static AssetBundleRequest read;
        static AssetBundle bundle;
        static readonly List<string> lines=new List<string>();
        static double started;
        public static void Run()
        {
            try{
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required");
                output=Environment.GetEnvironmentVariable("P1_BAKE_REVIEW");Directory.CreateDirectory(output);
                var recipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>(Settings+"P1NativeRecipe.asset");
                if(!recipe){
                    recipe=ScriptableObject.CreateInstance<MapNativeMeshBakeRecipe>();recipe.catalog=AssetDatabase.LoadAssetAtPath<MapNativeChunkCatalog>(Settings+"P1NativeMeshes.asset");
                    recipe.relativeFiles=new[]{"P1TerrainLocal/Terrain0040.bytes","P1ForestLocal/Forest0215.bytes"};
                    AssetDatabase.CreateAsset(recipe,Settings+"P1NativeRecipe.asset");AssetDatabase.SaveAssets();
                }
                var settingsBefore=File.ReadAllBytes("ProjectSettings/ProjectSettings.asset");File.WriteAllBytes(Path.Combine(output,"settings.before"),settingsBefore);
                var initial=MapNativeMeshBaker.Bake(recipe);
                recipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>(Settings+"P1NativeRecipe.asset");
                var state=Snapshot(recipe.catalog);
                var again=MapNativeMeshBaker.Bake(recipe);
                if(again.built!=0||again.reused!=2||!state.SequenceEqual(Snapshot(recipe.catalog)))throw new Exception("Identical bake modified generated assets.");
                lines.Add($"Initial built={initial.built} reused={initial.reused}; repeat built=0 reused=2; bytes+mtime snapshot unchanged.");

                // Dedicated fixture changes one normal; keep the real terrain and forest inputs untouched.
                string rel="NativeBakeReview/ChangedForest.bytes",testFile=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",rel);
                Directory.CreateDirectory(Path.GetDirectoryName(testFile));
                string source=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",recipe.relativeFiles[1]);
                byte[] payload;using(var f=File.OpenRead(source))using(var g=new GZipStream(f,CompressionMode.Decompress))using(var mem=new MemoryStream()){g.CopyTo(mem);payload=mem.ToArray();}
                File.Copy(source,testFile,true);
                string testRecipePath="Assets/GeneratedNativeMapMeshes/ReviewRecipe.asset";
                var testRecipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>(testRecipePath);
                if(!testRecipe){testRecipe=ScriptableObject.CreateInstance<MapNativeMeshBakeRecipe>();AssetDatabase.CreateAsset(testRecipe,testRecipePath);}
                testRecipe.relativeFiles=new[]{recipe.relativeFiles[0],rel};
                string fixture="Assets/GeneratedNativeMapMeshes/ReviewCatalog.asset";var catalog=AssetDatabase.LoadAssetAtPath<MapNativeChunkCatalog>(fixture);
                if(!catalog){catalog=ScriptableObject.CreateInstance<MapNativeChunkCatalog>();AssetDatabase.CreateAsset(catalog,fixture);}
                testRecipe.catalog=catalog;
                EditorUtility.SetDirty(testRecipe);AssetDatabase.SaveAssets();
                MapNativeMeshBaker.Bake(testRecipe);
                catalog=AssetDatabase.LoadAssetAtPath<MapNativeChunkCatalog>(fixture);testRecipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>(testRecipePath);
                string originalBundle=catalog.entries[1].bundleSha256;
                float normal=BitConverter.ToSingle(payload,24);Array.Copy(BitConverter.GetBytes(normal+.25f),0,payload,24,4);
                using(var f=File.Create(testFile))using(var g=new GZipStream(f,System.IO.Compression.CompressionLevel.Optimal))g.Write(payload,0,payload.Length);
                var changed=MapNativeMeshBaker.Bake(testRecipe);
                catalog=AssetDatabase.LoadAssetAtPath<MapNativeChunkCatalog>(fixture);
                recipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>(Settings+"P1NativeRecipe.asset");
                if(changed.built!=1||changed.reused!=1||catalog.entries[0].bundleSha256!=recipe.catalog.entries[0].bundleSha256||catalog.entries[1].bundleSha256==originalBundle)throw new Exception("Changed source was not isolated.");
                lines.Add("Same-path, same-size normal edit in fixture: built=1 reused=1; real source inputs untouched.");
                var invalid=ScriptableObject.CreateInstance<MapNativeMeshBakeRecipe>();invalid.catalog=catalog;invalid.relativeFiles=new[]{"../escape.bytes"};
                bool rejected=false;try{MapNativeMeshBaker.Bake(invalid);}catch(InvalidDataException){rejected=true;}
                if(!rejected)throw new Exception("Path escape accepted.");
                if(!settingsBefore.SequenceEqual(File.ReadAllBytes("ProjectSettings/ProjectSettings.asset")))throw new Exception("Project settings not restored byte-for-byte.");
                lines.Add("Path escape rejected; project settings byte-identical after each lossless bake.");
                entries=recipe.catalog.entries.Concat(new[]{catalog.entries[1]}).ToArray();
                Object.DestroyImmediate(invalid);
                StartRead();EditorApplication.update+=Poll;
            }catch(Exception e){Fail(e);}
        }
        static string[] Snapshot(MapNativeChunkCatalog c)
        {
            var files=c.entries.Select(e=>Path.Combine(Application.streamingAssetsPath,"NativeMapMeshes",e.bundleFile))
                .Concat(new[]{AssetDatabase.GetAssetPath(c),"ProjectSettings/ProjectSettings.asset"}).ToArray();
            return files.Select(p=>p+"|"+MapNativeMeshBaker.HashFile(p)+"|"+File.GetLastWriteTimeUtc(p).Ticks).ToArray();
        }
        static void StartRead(){
            var e=entries[i];open=AssetBundle.LoadFromFileAsync(Path.Combine(Application.streamingAssetsPath,"NativeMapMeshes",e.bundleFile),e.crc);
            started=EditorApplication.timeSinceStartup;
        }
        static void Poll()
        {
            try{
                if(EditorApplication.timeSinceStartup-started>90)throw new Exception("Native read timeout");
                if(open!=null){
                    if(!open.isDone)return;bundle=open.assetBundle;open=null;if(!bundle)throw new Exception("Native load failed");
                    read=bundle.LoadAssetAsync<Mesh>(entries[i].meshName);return;
                }
                if(!read.isDone)return;
                var mesh=read.asset as Mesh;if(!mesh||mesh.isReadable)throw new Exception("Expected read-only native mesh");
                var e=entries[i];var data=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",e.relativeFile));
                var reference=PcgNativeChunkPilot.FromPayload(data,"review");reference.UploadMeshData(false);
                if(mesh.bounds!=reference.bounds||PcgNativeChunkPilot.AttributeHash(mesh)!=PcgNativeChunkPilot.AttributeHash(reference))throw new Exception("GPU triangle attributes differ.");
                Object.DestroyImmediate(reference);bundle.Unload(true);bundle=null;if(mesh)throw new Exception("Native resource survived release.");
                lines.Add(e.relativeFile+" exact GPU triangle attributes, read-only flag, bounds, and unload PASS");
                if(++i<entries.Length){StartRead();return;}
                EditorApplication.update-=Poll;
                File.WriteAllLines(Path.Combine(output,"verified.txt"),new[]{"PASS: recipe-driven partial bake and reuse; native reload validation."}.Concat(lines));
                EditorApplication.Exit(0);
            }catch(Exception e){Fail(e);}
        }
        static void Fail(Exception e){EditorApplication.update-=Poll;Debug.LogException(e);if(output!=null)File.WriteAllText(Path.Combine(output,"failed.txt"),e.ToString());EditorApplication.Exit(1);}
    }
}
