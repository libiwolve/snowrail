using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgP1TownAssets
    {
        static SettlementGenerationRequest Request(string name, int site, string pattern, SettlementLivelihood livelihood)
        {
            string path = PcgP1WorldAssets.Folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(path); if (existing) return existing;
            var template = AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>("Assets/Settings/Settlements/Generate_Layout_" + pattern + ".asset");
            if (!template) throw new InvalidOperationException("缺少可复用城镇生成模板：" + pattern);
            var definition = Object.Instantiate(template.definition); definition.name = name + "Definition";
            definition.livelihood = livelihood; definition.status = SettlementDesignStatus.Proposed;
            definition.notes = "P1长途样段的城镇规模提案；复用统一设施结构。供暖、供电和主粮补给沿用城镇基础配置，未设定玩法产量。站区朝向与实际占地须待最终线路后验证。";
            definition.Validate(); AssetDatabase.CreateAsset(definition, PcgP1WorldAssets.Folder + "/" + definition.name + ".asset");
            var request = Object.Instantiate(template); request.name = name; request.siteId = site; request.seed = site;
            request.definition = definition; request.offset = Vector2.zero; request.orientation = 0;
            AssetDatabase.CreateAsset(request, path); return request;
        }

        public static SettlementGenerationRequest[] Ensure()
        {
            var presentation = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
            if (!presentation) throw new InvalidOperationException("缺少P1表现配方。");
            if (!presentation.stationPlatform)
            {
                string path = PcgP1WorldAssets.Folder + "/P1StationPlatform.asset";
                var platform = AssetDatabase.LoadAssetAtPath<PcgStationPlatformProfile>(path);
                if (!platform)
                {
                    string carPath = PcgP1WorldAssets.Folder + "/P1TrainCars.asset";
                    var train = AssetDatabase.LoadAssetAtPath<TrainCarSet>(carPath);
                    if (!train) { train = ScriptableObject.CreateInstance<TrainCarSet>(); AssetDatabase.CreateAsset(train, carPath); }
                    var template = AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>("Assets/Settings/Settlements/Generate_Layout_Court.asset");
                    if (!template || !template.art) throw new InvalidOperationException("站台缺少城镇材质来源。");
                    platform = ScriptableObject.CreateInstance<PcgStationPlatformProfile>();
                    platform.train = train; platform.deckMaterial = template.art.pathMaterial; platform.supportMaterial = template.art.foundationMaterial;
                    AssetDatabase.CreateAsset(platform, path);
                }
                platform.Validate(); presentation.stationPlatform = platform;
                EditorUtility.SetDirty(presentation); AssetDatabase.SaveAssets();
            }
            if (!presentation.townSiting)
            {
                string path = PcgP1WorldAssets.Folder + "/P1TownSiting.asset";
                var siting = AssetDatabase.LoadAssetAtPath<PcgTownSitingProfile>(path);
                if (!siting) { siting = ScriptableObject.CreateInstance<PcgTownSitingProfile>(); siting.name = "P1TownSiting"; AssetDatabase.CreateAsset(siting, path); }
                presentation.townSiting = siting; EditorUtility.SetDirty(presentation); AssetDatabase.SaveAssets();
            }
            presentation.stationPlatform.Validate(); EditorUtility.SetDirty(presentation.stationPlatform); AssetDatabase.SaveAssets();
            if (presentation.settlements != null && presentation.settlements.Length > 0) return presentation.settlements;
            var requests = new[] { Request("P1WestTown", 76851, "Court", SettlementLivelihood.Forestry),
                Request("P1EastTown", 460694, "Street", SettlementLivelihood.Transport) };
            var catalog = presentation.world.settings.settlementCatalog;
            if (!catalog) throw new InvalidOperationException("缺少P1统一聚落目录。");
            foreach (var request in requests)
                if (!catalog.sites.Any(b => b.siteId == request.siteId))
                    catalog.sites = catalog.sites.Concat(new[] { new SettlementBinding { siteId = request.siteId,
                        displayName = request.siteId == 76851 ? "西站补给镇（样段）" : "方舟站前哨（样段）", seed = request.seed, definition = request.definition } }).ToArray();
            presentation.settlements = requests; EditorUtility.SetDirty(presentation); EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets(); return requests;
        }

        public static void Measure()
        {
            const string reportPath = "Library/P1TownEvidence/sizing.txt";
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(reportPath));
            try
            {
                var requests = Ensure();
                var presentation = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var map = presentation.world.LoadMapData();
                var report = new StringBuilder("Sizing proposals only; no P1 town registered or final rail clearance accepted.\n");
                CheckRasterizer();
                foreach (var request in requests)
                {
                    var composition = SettlementRecipeGenerator.Generate(request);
                    SettlementCompositionBaker.Result built = null;
                    try
                    {
                        built = SettlementCompositionBaker.Build(composition, map);
                        var renderers = built.root.GetComponentsInChildren<Renderer>();
                        var bounds = renderers[0].bounds; foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                        var zones = built.footprints.Concat(composition.openCourts.Select(b => new Bounds(built.root.transform.position + b.center, b.size))).ToArray();
                        var owned = map.Layout.Footprint(request.siteId).ToArray();
                        var reserved = PcgFootprintCells.Cover(map, zones, owned);
                        if (!owned.All(reserved.Contains)) throw new Exception("Art reservation lost administrative cells");
                        if (!map.Settlements.TryGet(request.siteId, out var info) || !info.HasDefinition || info.Scale != SettlementScale.Town)
                            throw new Exception("P1 endpoint has no readable shared town definition");
                        report.AppendLine($"Site={request.siteId}; KindLevel={map.Layout.LevelAt(request.siteId)}; Scale={info.Scale}; Layout={request.layout.name}; Models={composition.modules.Length}; SizeXZ={bounds.size.x:F3},{bounds.size.z:F3}; AdministrativeCells={owned.Length}; ProposedReservationCells={reserved.Length}; ReservationWaterCells={reserved.Count(id => map.Cells[id].IsLake || map.Cells[id].IsRiver)}");
                    }
                    finally { if (built != null) Object.DestroyImmediate(built.root); Object.DestroyImmediate(composition); }
                }
                report.AppendLine("PASS: same settlement information schema, distinct layouts, art-zone-to-hex reservation mapping.\nStation orientation/elevation and dry-land/rail collision checks remain pending final route.");
                File.WriteAllText(reportPath, report.ToString()); EditorApplication.Exit(0);
            }
            catch (Exception error) { File.WriteAllText(reportPath, "FAIL\n" + error); EditorApplication.Exit(1); }
        }

        static void CheckRasterizer()
        {
            var cells = new MapCellDto[9];
            for (int row = 0; row < 3; row++) for (int col = 0; col < 3; col++)
            {
                int id = row * 3 + col; cells[id] = new MapCellDto { i = id, x = (col + (row & 1) * .5f) * 1.7320508f, z = row * 1.5f, nb = new int[0] };
            }
            var map = new MapData(new MapDataDto { cols = 3, rows = 3, cellW = 1.7320508f, cells = cells });
            var center = map.Cells[4];
            var small = new Bounds(new Vector3(center.X, 0, center.Z), new Vector3(.1f, 1, .1f));
            if (!PcgFootprintCells.Cover(map, new[] { small }, new int[0]).SequenceEqual(new[] { 4 })) throw new Exception("Hex center rasterization failed");
            var crossing = new Bounds(new Vector3(center.X + .8660254f, 0, center.Z), new Vector3(.2f, 1, .2f));
            if (!PcgFootprintCells.Cover(map, new[] { crossing }, new[] { 0 }).SequenceEqual(new[] { 0, 4, 5 }))
                throw new Exception("Footprint crossing a shared hex edge omitted a cell");
        }
    }
}
