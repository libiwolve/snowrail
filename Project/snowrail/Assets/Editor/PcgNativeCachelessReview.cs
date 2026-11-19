using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools
{
    public static class PcgNativeCachelessReview
    {
        public static void Run()
        {
            var moved=new List<KeyValuePair<string,string>>();
            try{
                string output=Environment.GetEnvironmentVariable("P1_BAKE_REVIEW");
                var recipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>("Assets/Settings/LongJourneyP1/P1NativeRecipe.asset");
                var files=recipe.catalog.entries.Select(e=>Path.Combine(Application.streamingAssetsPath,"NativeMapMeshes",e.bundleFile))
                    .Concat(new[]{AssetDatabase.GetAssetPath(recipe.catalog),"ProjectSettings/ProjectSettings.asset"}).ToArray();
                Func<string[]> snapshot=()=>files.Select(p=>MapNativeMeshBaker.HashFile(p)+"|"+File.GetLastWriteTimeUtc(p).Ticks).ToArray();
                var before=snapshot();
                foreach(var e in recipe.catalog.entries){
                    if(!System.Text.RegularExpressions.Regex.IsMatch(e.bundleFile,"^mesh-[0-9a-f]{64}$"))throw new Exception("Unexpected cache key");
                    string path=Path.Combine("Library/NativeMapBake",e.bundleFile.Substring(5),"entry.json");
                    string backup=Path.Combine(output,e.bundleFile+"-cache-entry.json");
                    if(File.Exists(path)){File.Move(path,backup);moved.Add(new KeyValuePair<string,string>(path,backup));}
                }
                var result=MapNativeMeshBaker.Bake(recipe);
                if(result.built!=0||result.reused!=2||!snapshot().SequenceEqual(before))throw new Exception("Persistent catalog could not replace missing Library cache.");
                File.WriteAllText(Path.Combine(output,"cacheless-verified.txt"),"PASS: both Library entry manifests absent, both bundles reused via saved catalog; source/hash/version validated; catalog/bundles/settings contents and timestamps unchanged.");
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);return;}
            finally{
                foreach(var p in moved)if(!File.Exists(p.Key))File.Move(p.Value,p.Key);
            }
            EditorApplication.Exit(0);
        }
    }
}
