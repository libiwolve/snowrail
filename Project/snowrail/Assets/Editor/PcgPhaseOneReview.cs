using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgPhaseOneReview
    {
        const string ScenePath = "Assets/Scenes/SandboxMap.unity";
        [Serializable] public class Report
        {
            public string backup;
            public int centers, scatter, offlineFootprint, previousFootprint, reclaimedCells, correctedCells, meshes;
            public Vector3 centerReview;
        }
        public static void Build()
        {
            Directory.CreateDirectory(PcgPhaseOneAssets.Output);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var pcg = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "[PCG]");
            if (pcg.Find("[PCG聚落]")?.Find("[Town12941] 河湾暖站")) throw new InvalidOperationException("阶段一已安装，禁止重复覆盖。");
            string backup = Path.Combine(PcgPhaseOneAssets.Output, "SandboxMap-beforePhaseOne-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity");
            File.Copy(ScenePath, backup, false);
            var data = MapDataLoader.LoadFromStreamingAssets();
            var settings = PcgPhaseOneAssets.Configure(pcg, data);
            PcgClimate.Apply(data, settings.climate); PcgLakeBasin.Apply(data, settings); PcgBiome.Apply(data, settings.biome);
            // Legacy calculation is diagnostic only. Its result never drives new scenery.
            PcgSettlement.Apply(data, settings.settlement);
            var previous = data.Cells.ToDictionary(c => c.Index, c => c.Settlement);
            PcgLayoutPreparation.Apply(data, settings); PcgResource.Apply(data, settings.resource, settings.biome);
            PcgPhaseOneTests.Check(data, settings);
            var candidate = data.Cells.Where(c => c.X > 175 && c.X < 351 && c.Z > 108 && c.Z < 216 && previous[c.Index] > 0 && c.Settlement == 0)
                .OrderByDescending(c => c.Forest).FirstOrDefault() ?? data.Cells[33000];
            var report = new Report { backup = backup, centers = data.Layout.Settlements.centers.Length, scatter = data.Layout.Settlements.scatter.Length,
                offlineFootprint = data.Cells.Count(c => c.Settlement > 0), previousFootprint = previous.Values.Count(v => v > 0),
                reclaimedCells = data.Cells.Count(c => previous[c.Index] > 0 && c.Settlement == 0),
                correctedCells = data.Cells.Count(c => previous[c.Index] != c.Settlement), centerReview = new Vector3(candidate.X, candidate.Height, candidate.Z) };
            PcgPhaseOneCapture.Save(scene, pcg, new Vector3(304.25f, 5.73f, 65.23f), 17, "01-town-before.png");
            PcgPhaseOneCapture.Save(scene, pcg, report.centerReview, 24, "03-center-before.png", 20);

            var terrain = Enumerable.Range(0, 6).Select(i => AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Terrain_" + MapData.TerrainName(i) + ".mat")).ToArray();
            var staging = new GameObject("Phase one staging"); staging.transform.SetParent(pcg, false);
            var context = new PcgContext(data, settings, staging.transform, terrain, null);
            foreach (var layer in new IPcgLayer[] { new SettlementLayer(), new SoilLayer(), new BushLayer(), new TreeLayer(), new StoneLayer() }) layer.Build(context);
            Directory.CreateDirectory(PcgPhaseOneAssets.Root + "/Meshes"); AssetDatabase.Refresh();
            foreach (var f in staging.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!f.sharedMesh || AssetDatabase.Contains(f.sharedMesh)) continue;
                AssetDatabase.CreateAsset(f.sharedMesh, PcgPhaseOneAssets.Root + "/Meshes/Generated" + (report.meshes++).ToString("D3") + ".asset");
            }
            foreach (Transform child in staging.transform.Cast<Transform>().ToArray())
            {
                var existing = pcg.Find(child.name); if (existing) Object.DestroyImmediate(existing.gameObject);
                child.SetParent(pcg, false);
            }
            Object.DestroyImmediate(staging);
            var oldTown = pcg.Find("[Town12941] 河湾暖站"); if (oldTown) Object.DestroyImmediate(oldTown.gameObject);
            foreach (var system in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PcgMapSystem>(true)))
            { system.generationSettings = settings; EditorUtility.SetDirty(system); }
            AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(PcgPhaseOneAssets.Output, "phase-one-report.json"), JsonUtility.ToJson(report, true));
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("主场景副本保存失败。");
            Debug.Log("PHASE_ONE_BUILT " + JsonUtility.ToJson(report));
        }
        public static void VerifySaved()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var pcg = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "[PCG]");
            var settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(PcgPhaseOneAssets.SettingsPath);
            var data = MapDataLoader.LoadFromStreamingAssets(); PcgLayoutPreparation.Apply(data, settings); PcgPhaseOneTests.Check(data, settings);
            if (!pcg.Find("[PCG聚落]/[Town12941] 河湾暖站")) throw new Exception("暖站未保存。");
            var yard = pcg.Find("[PCG聚落]/[Town12941] 河湾暖站/Freight yard - working apron");
            if (!yard) throw new Exception("货场未保存。");
            var zone = settings.siteAppearances[0].zones[0].bounds;
            foreach (var renderer in yard.GetComponentsInChildren<Renderer>())
            {
                var p = pcg.InverseTransformPoint(renderer.bounds.center);
                if (p.x < zone.min.x || p.x > zone.max.x || p.z < zone.min.z || p.z > zone.max.z)
                    throw new Exception("货场物件偏离预留作业区：" + renderer.name);
            }
            var systems = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PcgMapSystem>(true)).ToArray();
            if (systems.Length == 0 || systems.Any(s => s.generationSettings != settings)) throw new Exception("地图运行配置未接通。");
            foreach (var system in systems)
                if (!system.EnsureLoaded() || system.Data.Cells.Any(c => c.Settlement != data.Layout.LevelAt(c.Index)))
                    throw new Exception("运行时据点查询与场景布局不一致。");
            foreach (var r in pcg.GetComponentsInChildren<MeshRenderer>(true))
            {
                var f = r.GetComponent<MeshFilter>();
                if (!f || !f.sharedMesh || r.sharedMaterials.Any(m => !m)) throw new Exception("缺失模型或材质：" + r.name);
            }
            var report = JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(PcgPhaseOneAssets.Output, "phase-one-report.json")));
            PcgPhaseOneCapture.Save(scene, pcg, new Vector3(304.25f, 5.73f, 65.23f), 17, "02-town-after.png");
            PcgPhaseOneCapture.Save(scene, pcg, new Vector3(302, 5.5f, 63), 9, "06-freight-close.png");
            PcgPhaseOneCapture.Save(scene, pcg, report.centerReview, 24, "04-center-after.png", 20);
            PcgPhaseOneCapture.Save(scene, pcg, new Vector3(263, 10, 162), 190, "05-map-after.png", 0);
            File.WriteAllText(Path.Combine(PcgPhaseOneAssets.Output, "verified.txt"), "PASS: saved scene reopened; shared layout, regeneration, asset references and configuration checked.");
            Debug.Log("PHASE_ONE_SAVED_VERIFIED");
        }

        // Upgrade an already-built phase-one preview without regenerating unrelated scenery.
        public static void RepairFreight()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var pcg = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "[PCG]");
            var settings = AssetDatabase.LoadAssetAtPath<PcgSettings>(PcgPhaseOneAssets.SettingsPath);
            var site = settings.siteAppearances[0];
            var town = pcg.Find("[PCG聚落]/[Town12941] 河湾暖站");
            var clone = Object.Instantiate(site.prefab, pcg);
            clone.transform.localPosition = site.position; clone.transform.localRotation = Quaternion.Euler(site.rotation);
            Object.DestroyImmediate(clone.transform.Find("Freight yard - working apron").gameObject);
            var data = MapDataLoader.LoadFromStreamingAssets();
            var plan = JsonUtility.FromJson<FreightPlacement>(File.ReadAllText("Assets/Art/RiverbendTown/MapPilot12941/placement.json"));
            site.zones[0].bounds = PcgFreightKit.AddYard(clone.transform, pcg, data, plan.origin, plan.yaw);
            clone.transform.SetParent(null, true); clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            site.prefab = PrefabUtility.SaveAsPrefabAsset(clone, PcgPhaseOneAssets.Root + "/RiverbendProduction.prefab");
            Object.DestroyImmediate(clone);
            var replacement = (GameObject)PrefabUtility.InstantiatePrefab(site.prefab, town.parent);
            replacement.name = town.name; replacement.transform.localPosition = site.position; replacement.transform.localRotation = Quaternion.Euler(site.rotation);
            Object.DestroyImmediate(town.gameObject);
            EditorUtility.SetDirty(site); AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("货场修正保存失败。");
            VerifySaved();
        }
        [Serializable] class FreightPlacement { public Vector3 origin; public float yaw; }
    }
}
