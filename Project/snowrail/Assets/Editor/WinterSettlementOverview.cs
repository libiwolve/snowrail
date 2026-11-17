using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Photographs the saved main sandbox and inventories its actual place instances.</summary>
    public static class WinterSettlementOverview
    {
        const string ScenePath = "Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        const int Width = 3200, Height = 1600;
        [Serializable] sealed class StationDocument { public string mapRevision, pHash; public Station[] stations; }
        [Serializable] sealed class Station { public string siteId, stationId, name; public int centerCell; }

        [MenuItem("Snowrail/聚落/查看当前聚落全图分布")]
        public static void Capture()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty || scene.path != ScenePath ||
                SceneManager.sceneCount != 1 || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("请在已保存的正常主沙盘编辑场景查看聚落分布。");
            var p = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var roots = scene.GetRootGameObjects();
            var boot = roots.SelectMany(r => r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
            if (!p || !p.world || !p.world.settings || !p.places || !p.places.document || boot.world != p.world ||
                boot.places != p.places || boot.expectedPlaceFingerprint != p.places.ContentFingerprint)
                throw new InvalidDataException("保存场景与现役地点来源不一致，先完成地点接入再取景。");
            var main = Camera.main;
            if (!main || main.gameObject.scene != scene) throw new InvalidOperationException("当前主沙盘缺少主相机。");
            var transforms = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            var terrain = roots.SelectMany(r => r.GetComponentsInChildren<MapStreamChunk>(true))
                .Where(c => c.relativeFile != null && c.relativeFile.Replace('\\', '/').Contains("/Terrain/")).ToArray();
            if (terrain.Length == 0) throw new InvalidDataException("当前场景没有已保存的全图地形块。");
            var bounds = terrain[0].WorldBounds;
            foreach (var chunk in terrain) bounds.Encapsulate(chunk.WorldBounds);
            var table = new StringBuilder("# 当前聚落全图分布\n\n");
            table.AppendLine("来源：`" + scene.path + "`。PNG 为当前保存场景的真实俯视图，图上方为 +Z，右方为 +X；未添加标记或重生成地图。");
            table.AppendLine("坐标取当前预制体根的世界位置（Unity 米）；中心格和文档 ID 保持来源原值。外部地点的 Proposed 状态不代表已接入运营停站。\n");
            table.AppendLine("| 文档地点 ID | 名称/类别 | 规模 | 中心格 | 世界 X, Y, Z | 状态/站 ID |");
            table.AppendLine("|---|---|---|---:|---|---|");
            var doc = JsonUtility.FromJson<PcgPlaceDocument>(p.places.document.text);
            if (doc?.places == null || doc.terrainSource == null || doc.places.Length != p.places.bindings.Length ||
                doc.terrainSource.revision != boot.expectedTerrainRevision || doc.terrainSource.curveHash != boot.expectedCurveHash ||
                doc.terrainSource.stationHash != boot.expectedStationHash)
                throw new InvalidDataException("地点文档与当前保存世界版本不符。");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var photographed = new List<Transform>();
            void Row(string id, string label, string scale, string status, PcgSiteAppearance appearance)
            {
                if (string.IsNullOrEmpty(id) || !ids.Add(id) || !appearance || !appearance.prefab)
                    throw new InvalidDataException("地点身份重复或外观缺失：" + id);
                var instance = transforms.Single(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                    PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == appearance.prefab);
                var expected = p.world.mapSource.RootOffset + appearance.position;
                if (!instance.gameObject.activeInHierarchy || Vector3.Distance(instance.position, expected) > .005f ||
                    Quaternion.Angle(instance.rotation, Quaternion.Euler(appearance.rotation)) > .02f)
                    throw new InvalidDataException("实际地点未启用或与源位置不符：" + id);
                var renderers = instance.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled &&
                    (main.cullingMask & (1 << r.gameObject.layer)) != 0).ToArray();
                if (renderers.Length == 0) throw new InvalidDataException("地点没有主相机可见模型：" + id);
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                photographed.Add(instance);
                string Clean(string text) => (text ?? "").Replace("|", "/").Replace("\r", " ").Replace("\n", " ");
                table.AppendLine(FormattableString.Invariant($"| {Clean(id)} | {Clean(label)} | {Scale(scale)} | {appearance.centerCell} | {instance.position.x:F2}, {instance.position.y:F2}, {instance.position.z:F2} | {Clean(status)} |"));
            }
            foreach (var place in doc.places.OrderBy(v => v.id, StringComparer.Ordinal))
            {
                var binding = p.places.bindings.Single(b => b.placeId == place.id);
                if (binding.appearance.centerCell != place.centerCell || binding.appearanceGuid != place.appearance?.guid)
                    throw new InvalidDataException("地点文档与外观映射不符：" + place.id);
                Row(place.id, place.kind, place.scale, place.status, binding.appearance);
            }
            string streamRoot = Path.GetFullPath(Application.streamingAssetsPath);
            string stationsPath = Path.GetFullPath(Path.Combine(streamRoot, p.world.stationFile));
            if (!stationsPath.StartsWith(streamRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("站点文件不在 StreamingAssets 内。");
            var stations = JsonUtility.FromJson<StationDocument>(File.ReadAllText(stationsPath));
            if (stations?.stations == null || stations.mapRevision != boot.expectedTerrainRevision || stations.pHash != boot.expectedCurveHash)
                throw new InvalidDataException("站表与当前保存地图不同源。");
            foreach (var appearance in p.world.settings.siteAppearances)
            {
                var station = stations.stations.Single(s => s.centerCell == appearance.centerCell);
                var request = p.settlements.Single(r => r.siteId == appearance.centerCell);
                if (!request.definition) throw new InvalidDataException("站镇缺少统一规模定义。");
                Row(station.siteId, station.name, request.definition.scale.ToString(), station.stationId, appearance);
            }
            table.AppendLine("\n外部地点来源：`" + AssetDatabase.GetAssetPath(p.places.document) + "`；两站 ID 来源：`" + p.world.stationFile + "`。");
            table.AppendLine("表中规模来自地点文档/统一聚落定义；矿洞等非聚落地点可能未设规模。未读取或改变运行时探索状态。");
            string output = Path.GetFullPath("../../美术/主项目集成-2026-11-13/rural-settlements/views");
            Directory.CreateDirectory(output);
            string previous = Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var go = new GameObject("临时聚落全图取景") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var camera = go.AddComponent<Camera>(); camera.CopyFrom(main); camera.enabled = false;
                camera.orthographic = true; camera.aspect = (float)Width / Height;
                camera.orthographicSize = Mathf.Max(bounds.extents.z, bounds.extents.x / camera.aspect) * 1.035f;
                float elevation = Mathf.Max(1700, bounds.size.y + 100);
                camera.nearClipPlane = .1f; camera.farClipPlane = elevation + bounds.size.y + 500;
                camera.rect = new Rect(0, 0, 1, 1);
                camera.transform.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.max.y + elevation, bounds.center.z),
                    Quaternion.LookRotation(Vector3.down, Vector3.forward));
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS", output);
                WinterTeamViews.Save(camera, "world", Width, Height);
                File.WriteAllText(Path.Combine(output, "places.md"), table.ToString(), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(output, "world-capture.txt"),
                    FormattableString.Invariant($"{scene.path}\n{Width}x{Height}; terrain chunks={terrain.Length}; actual places={photographed.Count}; world bounds={bounds}; place fingerprint={boot.expectedPlaceFingerprint}\nSaved mesh overviews and real place prefabs; temporary orthographic camera, no scene save, source regeneration, model replacement or runtime claim.\n"));
            }
            finally { Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS", previous); Object.DestroyImmediate(go); }
            Debug.Log("聚落全图与地点表已输出：" + output);
        }

        static string Scale(string value)
        {
            switch (value)
            {
                case "Dwelling": return "散居";
                case "Village": return "村庄";
                case "Town": return "城镇";
                case "City": return "城市";
                case "Unknown": return "未设定";
                default: return string.IsNullOrEmpty(value) ? "未设定" : value;
            }
        }
    }
}
