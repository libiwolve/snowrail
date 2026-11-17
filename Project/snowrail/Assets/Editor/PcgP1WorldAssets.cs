using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>Creates explicit P1 input assets once; existing user tuning is never overwritten.</summary>
    public static class PcgP1WorldAssets
    {
        public const string Folder = "Assets/Settings/LongJourneyP1";
        public const string RecipePath = Folder + "/P1World.asset";

        [MenuItem("Snowrail/沙盘表现/P1 长途地图/创建或定位数据配方")]
        public static void SelectRecipe()
        {
            Selection.activeObject = Ensure();
        }

        public static PcgWorldRecipe Ensure()
        {
            var existing = AssetDatabase.LoadAssetAtPath<PcgWorldRecipe>(RecipePath);
            if (existing) return existing;
            var template = AssetDatabase.LoadAssetAtPath<PcgSceneRecipe>("Assets/Settings/PcgSettings/SandboxSceneRecipe.asset");
            if (!template || !template.settings) throw new InvalidOperationException("缺少现役沙盘配置模板。");
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var source = GetOrCreate<PcgArchiveMapSource>("P1Terrain", x =>
            {
                x.manifestFile = "MapArchives/P1/manifest.json";
                x.expectedRevision = "p1-terrain-c76cccd93da6a60d";
            });
            var layout = GetOrCreate<PcgJsonLayoutSource>("P1Layout", x =>
            {
                x.columns = 1200; x.rows = 700;
                x.settlementsFile = "long_settlement_p1.json";
                x.railwayFile = "long_rail_p1.json";
            });
            var settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(Folder + "/P1Settings.asset");
            if (!settings)
            {
                settings = UnityEngine.Object.Instantiate(template.settings);
                settings.name = "P1Settings";
                settings.layoutSource = layout;
                settings.siteAppearances = new PcgSiteAppearance[0];
                settings.railwayAppearance = null;
                settings.settlementCatalog = GetOrCreate<SettlementCatalog>("P1Settlements", x => x.sites = new SettlementBinding[0]);
                AssetDatabase.CreateAsset(settings, Folder + "/P1Settings.asset");
            }
            var recipe = GetOrCreate<PcgWorldRecipe>("P1World", x =>
            {
                x.mapSource = source; x.settings = settings;
                x.curveFile = "long_rail_curve_p1.json";
                x.stationFile = "long_stations_p1.json";
            });
            AssetDatabase.SaveAssets();
            return recipe;
        }

        static T GetOrCreate<T>(string name, Action<T> configure) where T : ScriptableObject
        {
            string path = Folder + "/" + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>(); asset.name = name;
            configure(asset); AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        public static void ValidateInputs()
        {
            const string report = "Library/P1WorldEvidence/inputs.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(report));
            GameObject host = null;
            try
            {
                var recipe = Ensure();
                var timer = System.Diagnostics.Stopwatch.StartNew();
                var map = recipe.LoadMapData();
                timer.Stop();
                if (map.Cols != 1200 || map.Rows != 700 || map.Layout == null || map.Settlements == null)
                    throw new Exception("P1 配方没有生成预期的统一世界。");
                host = new GameObject("P1 input validation"); host.SetActive(false);
                var system = host.AddComponent<PcgMapSystem>();
                system.AdoptPreparedData(map, recipe.settings);
                if (!system.EnsureLoaded() || !ReferenceEquals(system.Data, map) || !ReferenceEquals(system.Data.Placement, map.Placement))
                    throw new Exception("地图服务没有复用同一份地图与净空。");
                var hex = system.HexOf(76851); system.RevealAround(hex, 1);
                system.AdoptPreparedData(map, recipe.settings);
                if (!system.IsExplored(hex)) throw new Exception("重复接入清除了探索状态。");
                string rail;
                try { recipe.LoadFinalRail(map); rail = "Curve contract accepted; stations and physical journey still require validation."; }
                catch (InvalidDataException error) { rail = "NOT READY: " + error.Message; }
                File.WriteAllText(report, $"PASS: P1 input assets and shared map adoption.\nCells={map.Cells.Length}\nLoadAndPrepareMs={timer.ElapsedMilliseconds}\nRecipe={RecipePath}\nRail={rail}\nThis is not formal scene or train acceptance.\n");
                UnityEngine.Object.DestroyImmediate(host);
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                if (host) UnityEngine.Object.DestroyImmediate(host);
                File.WriteAllText(report, "FAIL\n" + error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }
    }
}
