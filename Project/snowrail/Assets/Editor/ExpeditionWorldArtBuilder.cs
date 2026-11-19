using System;
using System.IO;
using Snowrail.Exploration;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>把沙盘的 PcgSceneRecipe 抄成探险图可用的 Resources 配方。</summary>
    public static class ExpeditionWorldArtBuilder
    {
        public const string Path = "Assets/Resources/Expedition/ExpeditionWorld.asset";
        const string RecipePath = "Assets/Settings/PcgSettings/SandboxSceneRecipe.asset";

        [MenuItem("Snowrail/探险/重建沙盘美术配方")]
        public static void Build()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<PcgSceneRecipe>(RecipePath);
            if (recipe == null) throw new InvalidOperationException("缺少沙盘配方：" + RecipePath);

            Directory.CreateDirectory("Assets/Resources/Expedition");
            var art = AssetDatabase.LoadAssetAtPath<ExpeditionWorldArt>(Path);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<ExpeditionWorldArt>();
                AssetDatabase.CreateAsset(art, Path);
            }

            art.settings = recipe.settings;
            art.terrainMaterials = recipe.terrainMaterials;
            art.waterMaterials = recipe.waterMaterials;

            // Keep the recipe at the documented P0 scope; these detail layers need a separate visual pass.
            art.soil = false;
            art.bush = false;
            art.steam = false;
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log("[探险世界] 沙盘美术配方已更新：" + Path);
        }
    }
}
