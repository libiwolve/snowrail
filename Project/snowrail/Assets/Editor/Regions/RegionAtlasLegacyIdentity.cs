using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Historical authoring identity only; shared two-station plans keep their supplied worldId.
    internal static class RegionAtlasLegacyIdentity
    {
        internal static void Assign(RegionAtlasPlan plan,RegionAtlasProfile p)
        {
            string inputs=JsonUtility.ToJson(plan)+File.ReadAllText(AssetDatabase.GetAssetPath(p))+File.ReadAllText(AssetDatabase.GetAssetPath(p.landscape));
            if(p.nature.terrainMode==AtlasTerrainMode.WatershedRanges)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.watershed));
            foreach(var s in new[]{p.city,p.town,p.village,p.dwelling,p.miningVillage})inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(s));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.routeRules))+File.ReadAllText(AssetDatabase.GetAssetPath(p.lakeIce));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.nature))+File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.climate))+File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.biome))+File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.resources))+File.ReadAllText(AssetDatabase.GetAssetPath(p.nature.settlement));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.spring)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.sanctuary)).ToString();
            // Saved farm references must participate immediately, just like settlement combinations below.
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.sanctuary.farm));
            foreach(var module in p.sanctuary.farm.modules)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(module.prefab));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.impact)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.reports)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.reports));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.routeDamage));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.routeDamage)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.terminusStop)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.forest)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.scenery))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.scenery)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.bridges))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.bridges)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.overpasses))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.overpasses));
            if(p.enableTunnels)inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.tunnels)).ToString();
            if(p.enableRailNetwork)foreach(var settings in new Object[]{p.networkLayout,p.networkHazards,p.networkMineSiding,p.wildHouseholds})
                inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(settings)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.expansion))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.expansion));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.fishTrade)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.commodityTrade)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.mineSiding));
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.iceFish)).ToString();
            if(p.expansion.mine)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.expansion.mine));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.turnouts))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.turnouts)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.railEarthworks));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.linePoles))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.linePoles));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.fallout))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.fallout));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.supplyArt))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.supplyArt));
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.glacier))+AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.glacier)).ToString();
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.settlementArt)).ToString();
            // Saved combination references must participate immediately, even before the dependency cache refreshes.
            foreach(var rule in p.settlementArt.rules)foreach(var variant in rule.variants){
                inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(variant));
                foreach(var module in variant.modules)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(module.prefab));
            }
            inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.settlementEdges)).ToString();
            inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(p.traces));
            foreach(var rule in p.traces.rules){inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(rule));foreach(var prefab in rule.variants)inputs+=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(prefab)).ToString();}
            foreach(var resource in p.nature.resources.resources)inputs+=File.ReadAllText(AssetDatabase.GetAssetPath(resource));
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(inputs))).Replace("-","").Substring(0,12);
        }
    }
}
