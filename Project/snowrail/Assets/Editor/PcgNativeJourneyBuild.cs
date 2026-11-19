using System;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgNativeJourneyBuild
    {
        const string Settings="Assets/Settings/LongJourneyP1/";
        public static void Run()
        {
            try{
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                    throw new Exception("Independent project required.");
                var recipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>(Settings+"P1NativeRecipe.asset");
                MapNativeMeshBaker.Bake(recipe);
                recipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>(Settings+"P1NativeRecipe.asset");
                foreach(string name in new[]{"P1TerrainBudget","P1ForestBudget"}){
                    var budget=AssetDatabase.LoadAssetAtPath<MapStreamingProfile>(Settings+name+".asset");
                    if(!budget)throw new Exception("Missing budget "+name);
                    if(budget.nativeMeshes==recipe.catalog)continue;
                    budget.nativeMeshes=recipe.catalog;EditorUtility.SetDirty(budget);
                }
                AssetDatabase.SaveAssets();
                PcgMeshUploadDelivery.Run();
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
