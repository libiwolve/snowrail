using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>Portable city sources; actual sites, rail links, occupancy and ground fitting are downstream decisions.</summary>
    public static class WinterRegionalCityTemplates
    {
        public const string Folder = "Assets/Art/WinterRegionalCities";
        public const string TransportRequest = Folder + "/Transport/Request.asset";
        public const string MiningRequest = Folder + "/Mining/Request.asset";
        const string CityModels = "Assets/Art/WinterCityVariedV03/Modules/";

        [MenuItem("Snowrail/聚落/建立两座区域城市模板")]
        public static void Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑状态建立区域城市模板。");
            Ensure(false); Ensure(true);
        }

        static void Ensure(bool mining)
        {
            string dir = Folder + (mining ? "/Mining" : "/Transport");
            string[] files = { "ArtKit", "Definition", "Layout", "Request", "Composition" };
            int count = files.Count(n => File.Exists(dir + "/" + n + ".asset"));
            if (count == files.Length)
            {
                var request = Required<SettlementGenerationRequest>(dir + "/Request.asset");
                if (!request.definition || !request.art || !request.layout || !Required<SettlementComposition>(dir + "/Composition.asset"))
                    throw new InvalidOperationException("区域城市已有资产但引用不齐：" + dir);
                return; // preserve editable assets on subsequent runs
            }
            if (count != 0) throw new InvalidOperationException("区域城市目录已有部分配置，保留已有编辑：" + dir);
            var kit = ScriptableObject.CreateInstance<SettlementArtKit>();
            var definition = ScriptableObject.CreateInstance<SettlementDefinition>();
            var layout = ScriptableObject.CreateInstance<SettlementLayoutPattern>();
            var template = ScriptableObject.CreateInstance<SettlementGenerationRequest>();
            SettlementComposition composition = null;
            try
            {
                kit.name = "ArtKit"; definition.name = "Definition"; layout.name = "Layout"; template.name = "Request";
                var common = new[] { Home(2), Home(3), Home(4), Home(5), Home(6),
                    Module("heat", SettlementFacility.Heating, CityModels + "集中供热厂.prefab", .87f),
                    Module("power", SettlementFacility.Power, CityModels + "独立发电房.prefab"),
                    Module("works", SettlementFacility.Workshop, CityModels + "维修与生产库.prefab", .90f),
                    Module("water", SettlementFacility.WaterStore, CityModels + "保温水塔.prefab"),
                    Module("store", SettlementFacility.Warehouse, "Assets/Art/WinterSmallSettlements/Modules/储粮仓.prefab") };
                var signature = mining ? Module("oreLoader", SettlementFacility.Workshop, "Assets/Art/WinterMineTemplate/装矿架/装矿架.prefab") :
                    Module("freightDepot", SettlementFacility.Warehouse, "Assets/Art/TerraceTown9445/Modules/warehouse.prefab");
                if (!mining)
                {
                    // The reused rail goods hall is an imported mesh; fit its real extents to a city plot rather than assume FBX units.
                    Bounds b;
                    var measure = UnityEngine.Object.Instantiate(signature.prefab);
                    try { measure.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); measure.transform.localScale = Vector3.one; b = SettlementCompositionBaker.BoundsOf(measure); }
                    finally { UnityEngine.Object.DestroyImmediate(measure); }
                    float width = Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x)) * 2;
                    float depth = Mathf.Max(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z)) * 2;
                    if (width < .1f || depth < .1f) throw new InvalidDataException("区域仓库没有可用的模型包围。");
                    signature.scale = Mathf.Min(8.6f / width, 6.4f / depth);
                }
                kit.modules = common.Concat(new[] { signature }).ToArray();
                kit.foundationMaterial = Required<Material>(CityModels + "旧混凝土.mat");
                kit.pathMaterial = Required<Material>("Assets/Art/WinterSettledStations/压实雪路.mat"); kit.clearance = .35f;
                layout.supportedScale = SettlementScale.City;
                layout.displayName = mining ? "矿业能源城" : "运输仓储城";
                layout.notes = mining ? "矮矿工住宅、集中高楼与北侧检修/供能两排；北端收窄，装矿架不表示新增可采矿点。" :
                    "南部双列仓储与装运维修；中部集中的职工楼群沿六角折街向北降为矮住宅。";
                WinterRegionalCityLayout.Fill(layout, mining);
                definition.scale = SettlementScale.City; definition.livelihood = mining ? SettlementLivelihood.Mining : SettlementLivelihood.Transport;
                definition.heating = SettlementHeat.DistrictHeating; definition.power = mining ? SettlementPower.PowerStation : SettlementPower.LocalGenerator;
                definition.water = SettlementWater.MeltedSnow; definition.food = SettlementFood.Imported;
                definition.status = SettlementDesignStatus.Proposed;
                definition.facilities = layout.rows.GroupBy(r => r.facility).Select(g => new SettlementFacilityCount { facility = g.Key, count = g.Sum(r => r.capacity) }).ToArray();
                definition.notes = "区域城市美术模板；未定实际选址，不新增车站、轨线或矿洞，建筑数不代表人口或产量。" + layout.notes;
                definition.Validate();
                template.siteId = -1; template.seed = mining ? 71383 : 51241;
                template.art = kit; template.definition = definition; template.layout = layout;
                composition = SettlementRecipeGenerator.Generate(template);
                if (composition.modules.Length != (mining ? 36 : 35)) throw new InvalidDataException("区域城市模板建筑数异常：" + layout.displayName);
                Directory.CreateDirectory(dir); AssetDatabase.Refresh();
                AssetDatabase.CreateAsset(kit, dir + "/ArtKit.asset"); AssetDatabase.CreateAsset(definition, dir + "/Definition.asset");
                AssetDatabase.CreateAsset(layout, dir + "/Layout.asset"); AssetDatabase.CreateAsset(template, dir + "/Request.asset");
                AssetDatabase.CreateAsset(composition, dir + "/Composition.asset"); AssetDatabase.SaveAssets();
                Debug.Log(layout.displayName + "模板已生成，" + composition.modules.Length + "模块；选择实际地图格后复制 Request 烘焙。" + dir);
            }
            finally
            {
                foreach (var asset in new ScriptableObject[] { composition, template, layout, definition, kit })
                    if (asset && !AssetDatabase.Contains(asset)) UnityEngine.Object.DestroyImmediate(asset);
            }
        }
        static T Required<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("区域城市模板缺少资源：" + path);
        static SettlementArtModule Home(int floors) => Module("home" + floors, SettlementFacility.Housing, CityModels + floors + "层寒地住宅.prefab");
        static SettlementArtModule Module(string id, SettlementFacility facility, string path, float scale = 1) =>
            new SettlementArtModule { id = id, facility = facility, prefab = Required<GameObject>(path), scale = scale };
    }
}
