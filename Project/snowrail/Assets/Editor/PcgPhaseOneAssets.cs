using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgPhaseOneAssets
    {
        public const string Root = "Assets/Art/MapPhaseOne";
        public const string Config = "Assets/Settings/PcgLayout";
        public const string SettingsPath = "Assets/Settings/PcgSettings/PcgSettings.asset";
        public static string Output
        {
            get
            {
                var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-riverbendOutput");
                return i >= 0 && i + 1 < args.Length ? Path.Combine(args[i + 1], "阶段一") : Path.GetFullPath(Path.Combine(Application.dataPath, "../../../美术/河湾暖站-v01/阶段一"));
            }
        }
        public static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); }
            return asset;
        }
        public static PcgSettings Configure(Transform pcg, MapData data)
        {
            Directory.CreateDirectory(Root); Directory.CreateDirectory(Config); Directory.CreateDirectory(Output); AssetDatabase.Refresh();
            var settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(SettingsPath);
            if (!settings) throw new InvalidOperationException("现役配置丢失。");
            var source = Asset<PcgJsonLayoutSource>(Config + "/WinterLayout.asset");
            source.settlementsFile = "settlement_winter304x216.json";
            source.railwayFile = "rail_winter304x216.json";
            source.columns = data.Cols; source.rows = data.Rows;
            settings.layoutSource = source;
            settings.clearance = Asset<PcgClearanceSettings>(Config + "/VegetationClearance.asset");
            settings.ruins = Asset<PcgRuinSettings>(Config + "/WaysideDetails.asset");
            settings.siteAppearances = new PcgSiteAppearance[0];
            PcgLayoutPreparation.Apply(data, settings);

            var town = pcg.Find("[Town12941] 河湾暖站");
            var rail = pcg.Find("[PCG铁轨-河湾样式]");
            if (!town || !rail) throw new InvalidOperationException("当前场景必须包含已验收的暖站和铁路。");
            var site = Asset<PcgSiteAppearance>(Config + "/Riverbend12941.asset");
            site.name = "河湾暖站"; site.centerCell = 12941; site.position = town.localPosition; site.rotation = town.localEulerAngles;
            var clone = Object.Instantiate(town.gameObject); clone.name = "河湾暖站";
            clone.transform.SetPositionAndRotation(town.position, town.rotation);
            var overlay = clone.transform.Find("Station branch detail - existing route preserved");
            if (overlay)
            {
                var buffer = overlay.Find("Terminal buffer beam"); if (buffer) buffer.SetParent(clone.transform, true);
                Object.DestroyImmediate(overlay.gameObject);
            }
            var plan = JsonUtility.FromJson<Placement>(File.ReadAllText("Assets/Art/RiverbendTown/MapPilot12941/placement.json"));
            site.reservedCells = plan.reservedCells;
            var yardBounds = PcgFreightKit.AddYard(clone.transform, pcg, data, plan.origin, plan.yaw);
            site.zones = new[] { new PcgSiteZone { purpose = "仓库装卸与堆料院", bounds = yardBounds } };
            clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            site.prefab = PrefabUtility.SaveAsPrefabAsset(clone, Root + "/RiverbendProduction.prefab"); Object.DestroyImmediate(clone);
            settings.siteAppearances = new[] { site };
            PcgLayoutPreparation.Apply(data, settings);

            var railClone = Object.Instantiate(rail.gameObject); railClone.name = "Riverbend Railway";
            railClone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var railStyle = Asset<PcgBakedRailAppearance>(Config + "/RiverbendRailStyle.asset");
            railStyle.prefab = PrefabUtility.SaveAsPrefabAsset(railClone, Root + "/RiverbendRailway.prefab"); Object.DestroyImmediate(railClone);
            railStyle.sourceSignature = PcgBakedRailAppearance.Signature(data); settings.railwayAppearance = railStyle;
            foreach (var a in new ScriptableObject[] { source, settings.clearance, settings.ruins, site, railStyle, settings }) EditorUtility.SetDirty(a);
            // Keep the historical entry asset wired too; it must not create another configuration world.
            var legacy = AssetDatabase.LoadAssetAtPath<PcgSettings>("Assets/Settings/PcgSettings.asset");
            if (legacy) { EditorUtility.CopySerialized(settings, legacy); EditorUtility.SetDirty(legacy); }
            AssetDatabase.SaveAssets(); return settings;
        }
        [Serializable] class Placement { public int[] reservedCells; public Vector3 origin; public float yaw; }
    }
}
