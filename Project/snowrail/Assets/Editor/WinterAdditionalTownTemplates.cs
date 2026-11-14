using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Unplaced town compositions. Station buildings are visual proposals, never operating stops.</summary>
    public static class WinterAdditionalTownTemplates
    {
        public const string Folder = "Assets/Art/WinterAdditionalTowns";
        const string Small = "Assets/Art/WinterSmallSettlements/Modules/";
        const string Timber = "Assets/Art/WinterSmallSettlementIdentity/";
        const string Service = "Assets/Art/WinterSettledStations/WestDepot/ServiceModels/";
        public static readonly string[] Keys = { "Timber", "Supply" };

        [MenuItem("Snowrail/聚落/建立林材集运与雪原补给镇模板")]
        public static void Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑模式建立未选址城镇模板。");
            foreach (string key in Keys) Create(key);
        }
        public static void Apply() => Ensure();
        static void Create(string key)
        {
            bool timber = key == "Timber";
            string folder = Folder + "/" + key, compositionPath = folder + "/Composition.asset", definitionPath = folder + "/Definition.asset";
            var existing = AssetDatabase.LoadAssetAtPath<SettlementComposition>(compositionPath);
            var prior = AssetDatabase.LoadAssetAtPath<SettlementDefinition>(definitionPath);
            if (existing && prior)
            {
                prior.Validate();
                if (existing.centerCell != -1 || existing.modules == null || existing.modules.Any(m => !m.prefab))
                    throw new InvalidDataException("已有模板不完整或已直接选址，请保留并检查：" + folder);
                return;
            }
            if (existing || prior || Directory.Exists(folder)) throw new IOException("保留已有或未完成的模板目录：" + folder);
            var composition = ScriptableObject.CreateInstance<SettlementComposition>();
            var definition = ScriptableObject.CreateInstance<SettlementDefinition>();
            try
            {
                composition.name = "Composition"; composition.centerCell = -1;
                composition.displayName = timber ? "林材集运镇" : "雪原补给镇";
                composition.edgeClearance = .35f;
                composition.foundationMaterial = Required<Material>(Small + "炉铁.mat");
                composition.pathMaterial = Required<Material>("Assets/Art/WinterSettledStations/压实雪路.mat");
                composition.designNotes = "未选址 Proposed 城镇外观。三条120度分向雪街围绕中央空地，住宅沿不同侧错开；尽端作业支路沿60度方向。复制配方到实际格后逐幢贴共同地表并取得统一足印。住宅数不代表人口或产能。站务房只表达未来运输需求，不代表运营站点、接轨或已通车。不新增矿洞、码头、地热或生活玩法。";
                var modules = new List<SettlementModulePlacement>();
                var entrances = new List<SettlementEntrance>();
                var lanes = new List<SettlementLane>();
                var counts = new Dictionary<SettlementFacility, int>();
                var bounds = new Dictionary<GameObject, Bounds>();
                Bounds Model(GameObject prefab)
                {
                    if (!bounds.TryGetValue(prefab, out var b)) bounds.Add(prefab, b = LocalBounds(prefab));
                    return b;
                }
                void Add(SettlementModulePlacement m, SettlementFacility facility)
                {
                    modules.Add(m); counts.TryGetValue(facility, out int n); counts[facility] = n + 1;
                }
                void Lane(string name, Vector2 a, Vector2 b, float width = 1.05f) => lanes.Add(new SettlementLane { name = name, width = width, points = new[] { a, b } });
                Vector2 Direction(int arm)
                {
                    // Supply rotates the same hex directions by 60 degrees, with its own housing and service arrangement.
                    float angle = (arm * 120 + (timber ? 0 : 60)) * Mathf.Deg2Rad;
                    return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }
                static float Facing(Vector2 outward) => Mathf.Atan2(-outward.x, -outward.y) * Mathf.Rad2Deg;
                int houseIndex = 0;
                void House(int arm, float along, int side, bool insulated)
                {
                    var d = Direction(arm); var n = new Vector2(-d.y, d.x);
                    var at = d * along + n * (side * 6.0f);
                    float yaw = Facing(-n * side);
                    var prefab = Required<GameObject>(Small + (insulated ? "保温矮屋" : "林屋") + ".prefab");
                    var name = "home/" + houseIndex++;
                    Add(new SettlementModulePlacement { name = name, group = "住居街区" + (arm + 1), prefab = prefab,
                        offset = new Vector3(at.x, 0, at.y), yaw = yaw }, SettlementFacility.Housing);
                    var threshold = new Vector3(.35f, .20f, insulated ? -3.1f : -2.9f);
                    var door = Quaternion.Euler(0, yaw, 0) * threshold + new Vector3(at.x, 0, at.y);
                    var join = d * Vector2.Dot(new Vector2(door.x, door.z), d);
                    entrances.Add(new SettlementEntrance { moduleName = name, threshold = threshold, outward = Vector2.down,
                        laneJoin = join, width = .55f, landingDepth = .36f });
                }
                void Utility(int arm, int side, string id, string path, SettlementFacility facility, float width, float depth)
                {
                    var d = Direction(arm); var n = new Vector2(-d.y, d.x);
                    var target = d * 38 + n * (side * 6.5f);
                    float yaw = Facing(-n * side);
                    var prefab = Required<GameObject>(path); var b = Model(prefab);
                    float scale = Mathf.Min(1, width / b.size.x, depth / b.size.z);
                    var pivot = Quaternion.Euler(0, yaw, 0) * new Vector3(b.center.x * scale, 0, b.center.z * scale);
                    Add(new SettlementModulePlacement { name = id, group = "集运作业" + (arm + 1), prefab = prefab,
                        offset = new Vector3(target.x - pivot.x, 0, target.y - pivot.z), yaw = yaw, scale = Vector3.one * scale }, facility);
                    // Keep a short apron in front of the actual model envelope. No guessed service doorway is baked.
                    var near = target - n * side * (b.size.z * scale * .5f + .65f);
                    Lane(id + "短接路", d * 38, near, .8f);
                }
                for (int arm = 0; arm < 3; arm++)
                {
                    var d = Direction(arm);
                    Lane("分向雪街" + (arm + 1), Vector2.zero, d * 38, arm == 0 ? 1.25f : 1.05f);
                    // Alternating sides do not share a building row. All join points project from actual rotated thresholds.
                    if (timber)
                    {
                        House(arm, 12, -1, arm == 1); House(arm, 16, 1, arm == 2);
                        House(arm, 22, -1, arm != 1); House(arm, 26, 1, arm == 0);
                        if (arm < 2) House(arm, 30, -1, arm == 0);
                    }
                    else
                    {
                        House(arm, 12, arm == 1 ? 1 : -1, true); House(arm, 17, arm == 1 ? -1 : 1, false);
                        House(arm, 23, arm == 1 ? 1 : -1, arm != 2); House(arm, 28, arm == 1 ? -1 : 1, true);
                    }
                    // A sixty-degree bend extends each avenue into its service court.
                    var turn = Direction((arm + 1) % 3);
                    Lane("作业折街" + (arm + 1), d * 38, d * 38 + (d + turn).normalized * 4.0f, .8f);
                }
                if (timber)
                {
                    Utility(0, -1, "timberStore/0", Timber + "林村开敞木料仓.prefab", SettlementFacility.Warehouse, 5.5f, 5.2f);
                    Utility(0, 1, "saw/0", Timber + "林村锯木台.prefab", SettlementFacility.Workshop, 4, 4);
                    Utility(1, -1, "boards/0", Timber + "林村板材架.prefab", SettlementFacility.Warehouse, 4, 4);
                    Utility(1, 1, "heat/0", Small + "公共炉房.prefab", SettlementFacility.Heating, 5, 5);
                    Utility(2, -1, "station/0", "Assets/Art/TerraceTown9445/Modules/station.prefab", SettlementFacility.Station, 6, 5);
                    Utility(2, 1, "water/0", Small + "储水柜.prefab", SettlementFacility.WaterStore, 3, 3);
                }
                else
                {
                    Utility(0, -1, "warehouse/0", Service + "depot.prefab", SettlementFacility.Warehouse, 6, 5);
                    Utility(0, 1, "workshop/0", Service + "workshop.prefab", SettlementFacility.Workshop, 5.2f, 5);
                    Utility(1, -1, "heat/0", Small + "公共炉房.prefab", SettlementFacility.Heating, 5, 5);
                    Utility(1, 1, "water/0", Small + "储水柜.prefab", SettlementFacility.WaterStore, 3, 3);
                    Utility(2, 1, "station/0", "Assets/Art/TerraceTown9445/Modules/station.prefab", SettlementFacility.Station, 6, 5);
                }
                composition.modules = modules.ToArray(); composition.entrances = entrances.ToArray(); composition.lanes = lanes.ToArray();
                composition.openCourts = new[] { new Bounds(Vector3.zero, new Vector3(10, 1, 10)) };
                if(timber)WinterTimberBoiler.Configure(composition);
                else WinterSupplyTownLayout.Configure(composition);
                definition.name = "Definition"; definition.scale = SettlementScale.Town; definition.status = SettlementDesignStatus.Proposed;
                definition.livelihood = timber ? SettlementLivelihood.Forestry : SettlementLivelihood.Transport;
                definition.heating = SettlementHeat.SharedBoiler; definition.power = SettlementPower.None;
                definition.water = SettlementWater.MeltedSnow; definition.food = SettlementFood.Imported;
                definition.facilities = counts.Select(k => new SettlementFacilityCount { facility = k.Key, count = k.Value }).ToArray();
                definition.notes = composition.designNotes; definition.Validate();
                if (houseIndex != (timber ? 14 : 12) || modules.Count != (timber ? 20 : 17)) throw new InvalidDataException("城镇模板模块数量错误。");
                ValidatePlan(composition, Model);
                Directory.CreateDirectory(folder); AssetDatabase.Refresh();
                AssetDatabase.CreateAsset(composition, compositionPath); AssetDatabase.CreateAsset(definition, definitionPath); AssetDatabase.SaveAssets();
                Debug.Log(composition.displayName + "已建立未选址模板：" + houseIndex + "住宅，" + (modules.Count - houseIndex) + "支撑模块。");
            }
            finally
            {
                if (composition && !AssetDatabase.Contains(composition)) Object.DestroyImmediate(composition);
                if (definition && !AssetDatabase.Contains(definition)) Object.DestroyImmediate(definition);
            }
        }
        // Check only this authored layout against actual prefab extents, before saving editable source assets.
        static void ValidatePlan(SettlementComposition c, Func<GameObject, Bounds> model)
        {
            Vector2[] Rect(Bounds b, Matrix4x4 matrix)
            {
                return new[] { new Vector3(b.min.x, 0, b.min.z), new Vector3(b.max.x, 0, b.min.z), new Vector3(b.max.x, 0, b.max.z), new Vector3(b.min.x, 0, b.max.z) }
                    .Select(p => matrix.MultiplyPoint3x4(p)).Select(p => new Vector2(p.x, p.z)).ToArray();
            }
            var outlines = c.modules.Select(m => Rect(model(m.prefab), Matrix4x4.TRS(m.offset, Quaternion.Euler(0, m.yaw, 0), m.scale))).ToArray();
            for (int i = 0; i < outlines.Length; i++) for (int j = i + 1; j < outlines.Length; j++)
                if (SettlementGenerationChecks.Overlap(outlines[i], outlines[j])) throw new InvalidDataException("城镇建筑互相覆盖：" + c.modules[i].name + "/" + c.modules[j].name);
            void ClearSegment(Vector2 a, Vector2 b, float width, int exclude, string label)
            {
                var delta = b - a; if (delta.magnitude < .05f) throw new InvalidDataException("城镇连接过短：" + label);
                var n = new Vector2(-delta.y, delta.x).normalized * width * .5f;
                var polygon = new[] { a + n, b + n, b - n, a - n };
                for (int i = 0; i < outlines.Length; i++) if (i != exclude && SettlementGenerationChecks.Overlap(polygon, outlines[i]))
                    throw new InvalidDataException("城镇雪路穿过建筑：" + label + "/" + c.modules[i].name);
            }
            foreach (var lane in c.lanes) for (int i = 1; i < lane.points.Length; i++) ClearSegment(lane.points[i - 1], lane.points[i], lane.width, -1, lane.name);
            foreach (var entry in c.entrances)
            {
                int index = Array.FindIndex(c.modules, m => m.name == entry.moduleName); var m = c.modules[index];
                var door = m.offset + Quaternion.Euler(0, m.yaw, 0) * Vector3.Scale(entry.threshold, m.scale);
                ClearSegment(new Vector2(door.x, door.z), entry.laneJoin, entry.width, index, entry.moduleName + "入口");
            }
        }
        internal static Bounds LocalBounds(GameObject root)
        {
            bool any = false; var b = new Bounds();
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<Renderer>(); if (!f.sharedMesh || !r || !r.enabled) continue;
                foreach (var vertex in f.sharedMesh.vertices)
                {
                    var p = root.transform.InverseTransformPoint(f.transform.TransformPoint(vertex));
                    if (any) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            if (!any || b.size.x <= 0 || b.size.z <= 0) throw new InvalidDataException("模型没有可用尺寸：" + root.name);
            return b;
        }
        static T Required<T>(string path) where T : Object
        { var asset = AssetDatabase.LoadAssetAtPath<T>(path); if (!asset) throw new FileNotFoundException("城镇模板缺少既有资产：" + path); return asset; }
    }
}
