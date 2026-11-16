using System;
using System.IO;
using System.Linq;
using Snowrail.Map.PCG;
using Snowrail.Map.Regions;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.ArtTools.Regions
{
    internal static class StationEntranceCapture
    {
        // Retained scene only: no scene save, route simulation or regeneration.
        public static void Run()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local + "/latest.txt"));
            var world = UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            var plan = JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var leg = plan.legs[0];
            var city = plan.sites.Single(s => s.id == leg.startSiteId);
            string folder = "../../美术/地区远征-站口交接/" + plan.worldId;
            Directory.CreateDirectory(folder);
            var view = UnityEngine.Object.FindObjectOfType<RegionAtlasView>();
            RegionSceneCapture.Frame(view.mapCamera, (city.position + city.railPosition) * .5f, 18);
            RegionSceneCapture.Capture(view.mapCamera, Path.Combine(folder, "城市站口.png"));
            world.persist = false;
            world.Initialize();
            PcgExplorationContext Read(string name, Vector3 position, int radius)
            {
                if (!RegionAtlasExploration.TryCapture(world, position, radius, Vector2.zero, Vector2.up, 1,
                    "station-entry-sample", 0, out var context, out string error)) throw new InvalidDataException(error);
                File.WriteAllText(Path.Combine(folder, name + ".json"), context.ToJson(true));
                return context;
            }
            var port = Read("station", city.railPosition, 0);
            var siteId = plan.worldId + "/" + city.id;
            var place = port.Area.Places.Single(p => p.PlaceId == siteId);
            if (!port.MapEntrySuitable || !place.RouteConnected || place.FootprintCellsInArea.Count != 0 ||
                !place.AssociatedCellsInArea.Contains(port.Area.CenterCell) || port.Area.Cells.Single().Region != "Settlement" ||
                port.Area.Cells.Single().PlaceId != siteId) throw new InvalidDataException("站口被当成占地或荒野");
            var district = Read("station-radius-four", city.railPosition, 4);
            var same = district.Area.Cells.Single(c => c.CellId == port.Area.CenterCell);
            if (same.PlaceId != siteId || same.Region != "Settlement" ||
                !district.Area.Places.Single(p => p.PlaceId == siteId).AssociatedCellsInArea.Contains(same.CellId))
                throw new InvalidDataException("扩大查询改变了站口身份");
            var core = Read("reserved", city.position, 0);
            if (!core.Area.Rejection.Contains("Occupied") || !core.Area.Places.Single(p => p.PlaceId == siteId)
                .FootprintCellsInArea.Contains(core.Area.CenterCell)) throw new InvalidDataException("聚落占地丢失");
            var snow = district.Area.Cells.First(c => !c.HasWater && c.Region == "Wilderness" && string.IsNullOrEmpty(c.PlaceId));
            if (Read("nearby-wilderness", snow.MapLocalCenter, 0).Area.Places.Count != 0) throw new InvalidDataException("荒野变为站区");
            var south = plan.sites.Single(s => s.id == leg.southSiteId);
            var wet = Read("shore", Vector3.Lerp(south.railPosition, south.position, .53f), 0);
            if (wet.Area.Cells.Single().HasWater && (!wet.Area.Rejection.Contains("Water") ||
                wet.Area.Cells.Single().Region == "Settlement")) throw new InvalidDataException("聚落盖过水面");
            Debug.Log("Station entrance samples saved: " + folder);
        }
    }
}
