using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowrail.ArtTools
{
    // Incremental update of the four saved journeys. The place source and existing
    // city prefabs must already have been published; this tool never invents placements.
    public static class WinterRegionalCityScenes
    {
        const string Daily = "Assets/LocalWinterFoodWorldV01";
        const string Rebuild = "Assets/LocalWinterFoodRebuildV01";
        static readonly string[] Journeys = { "G1cSnowJourney", "G1cClassroomDemo", "G1cExplorationJourney", "GrainDelivery" };
        // Prior fingerprint of these frozen local scenes; do not bless edits to unrelated source inputs.
        const string PreviousPlaces = "FE2018AEFFC9A35A40FBF7ACC5A1871C66618636591480B383B04BFB93B544C5";

        [MenuItem("Snowrail/聚落/增量接入两座区域城市（现役四场景）")]
        public static void Apply() => ApplySet(Daily);

        [MenuItem("Snowrail/聚落/增量接入两座区域城市（已有重建副本）")]
        public static void ApplyRebuilt() => ApplySet(Rebuild);

        static void ApplySet(string folder) => ApplySites(
            new[] { folder }, new[] { "Transport", "Mining" }.Select(kind =>
                WinterRegionalCityTemplates.Folder + "/" + kind + "/Site/Appearance.asset").ToArray(),
            PreviousPlaces, "regional-cities");

        // Shared saved-scene transaction for the city and rural batches. All folders share
        // one prepared forest map; each retains its own immutable input caches and backup name.
        internal static void ApplySites(string[] folders, string[] appearancePaths, string previousPlaces, string batch)
        {
            Scene open = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 || open.isDirty ||
                string.IsNullOrEmpty(open.path) || !File.Exists(open.path) || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("请先保存并退出预制体编辑，在单个已保存场景的编辑状态运行。");
            var paths = folders.SelectMany(folder => Journeys.Select(name => folder + "/" + name + ".unity")).Distinct().ToArray();
            foreach (var path in paths) if (!File.Exists(path)) throw new FileNotFoundException("缺少既有场景；不新建或重烘。", path);
            var p = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            if (!p || !p.world || !p.world.mapSource || !p.places || !p.places.document)
                throw new InvalidDataException("缺少主工程现役地点来源。");
            var doc = JsonUtility.FromJson<PcgPlaceDocument>(p.places.document.text);
            var additions = appearancePaths.Select(path => RegisteredAppearance(p.places, doc, path)).ToArray();
            string current = p.places.ContentFingerprint;
            if (current == previousPlaces || additions.Length == 0 || additions.Select(a => a.centerCell).Distinct().Count() != additions.Length || additions.Select(a => a.prefab).Distinct().Count() != additions.Length)
                throw new InvalidDataException("新增聚落须先以独立中心、预制体和新地点版本纳入来源。");
            string backup = Path.GetFullPath("../../美术/主项目集成-2026-11-13/" + batch + "/scene-backups/" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            string BackupName(string scenePath) => Path.GetFileName(Path.GetDirectoryName(scenePath)) + "_" + Path.GetFileName(scenePath);
            Directory.CreateDirectory(backup);
            foreach (string path in paths) File.Copy(path, Path.Combine(backup, BackupName(path)));
            string returnTo = open.path;
            var attempted = new List<string>();
            var receipt = new List<string>();
            try
            {
                WinterRegionalCityForest.Begin(p);
                foreach (string path in paths)
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var roots = scene.GetRootGameObjects();
                    var boot = roots.SelectMany(r => r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                    if (boot.world != p.world || boot.places != p.places || boot.expectedTerrainRevision != doc.terrainSource.revision ||
                        boot.expectedCurveHash != doc.terrainSource.curveHash || boot.expectedStationHash != doc.terrainSource.stationHash ||
                        (boot.expectedPlaceFingerprint != previousPlaces && boot.expectedPlaceFingerprint != current))
                        throw new InvalidDataException(path + " 的现役世界或地点来源不匹配，已停止。");
                    var root = roots.Single(r => r.name == "白雪长途世界").transform;
                    if (Vector3.Distance(root.position, p.world.mapSource.RootOffset) > .002f ||
                        Quaternion.Angle(root.rotation, Quaternion.identity) > .01f || Vector3.Distance(root.lossyScale, Vector3.one) > .001f)
                        throw new InvalidDataException(path + " 的地图根与权威坐标不同。");
                    // Search the whole scene so a misplaced or duplicate instance cannot silently survive.
                    var required = p.places.bindings.Select(b => b.appearance.prefab).ToHashSet();
                    var found = new Dictionary<GameObject, Transform>();
                    foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
                    {
                        if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue;
                        var prefab = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                        if (!prefab || !required.Contains(prefab)) continue;
                        if (found.ContainsKey(prefab)) throw new InvalidDataException(path + " 的地点外观重复：" + prefab.name);
                        found.Add(prefab, t);
                    }
                    int added = 0;
                    foreach (var b in p.places.bindings)
                    {
                        var a = b.appearance;
                        if (!found.TryGetValue(a.prefab, out var at))
                        {
                            if (!additions.Contains(a)) throw new InvalidDataException(path + " 遗失既有地点：" + b.placeId);
                            var go = (GameObject)PrefabUtility.InstantiatePrefab(a.prefab, root);
                            at = go.transform; at.localPosition = a.position; at.localRotation = Quaternion.Euler(a.rotation);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(at); added++;
                        }
                        if (at.parent != root || Vector3.Distance(at.localPosition, a.position) > .002f ||
                            Quaternion.Angle(at.localRotation, Quaternion.Euler(a.rotation)) > .01f ||
                            Vector3.Distance(at.localScale, a.prefab.transform.localScale) > .001f)
                            throw new InvalidDataException(path + " 既有地点与源坐标不符：" + b.placeId + "；未覆盖手工摆放。");
                    }
                    int removed = WinterRegionalCityForest.Apply(root, additions, path);
                    if (added != 0 || removed != 0 || boot.expectedPlaceFingerprint != current)
                    {
                        boot.expectedPlaceFingerprint = current;
                        EditorUtility.SetDirty(boot); EditorSceneManager.MarkSceneDirty(scene);
                        attempted.Add(path);
                        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存失败：" + path);
                    }
                    receipt.Add($"{path}：新增 {added} 座，清退 {removed} 株，地点指纹 {current}");
                }
                File.WriteAllLines(Path.Combine(backup, "applied.txt"), receipt);
            }
            catch
            {
                // Local derivative forest files are isolated from the input files. Restore all saved
                // scenes of this attempt before returning the editor to the user's original scene.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                foreach (string path in attempted)
                {
                    File.Copy(Path.Combine(backup, BackupName(path)), path, true);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                }
                throw;
            }
            finally
            {
                try { WinterRegionalCityForest.End(); }
                finally { EditorSceneManager.OpenScene(returnTo, OpenSceneMode.Single); }
            }
            Debug.Log(string.Join("\n", receipt) + "\n更新前原件：" + backup);
        }

        static PcgSiteAppearance RegisteredAppearance(PcgPlaceSource places, PcgPlaceDocument doc, string path)
        {
            var a = AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(path);
            if (!a || !a.prefab || doc?.places == null || doc.terrainSource == null || places.bindings == null)
                throw new InvalidDataException("请先建立并登记聚落：" + path);
            var binding = places.bindings.Single(b => b.appearance == a);
            var record = doc.places.Single(r => r.id == binding.placeId);
            string guid = AssetDatabase.AssetPathToGUID(path);
            bool Matches(float[] values, Vector3 expected, bool angles = false)
            {
                if (values == null || values.Length != 3 || values.Any(v => float.IsNaN(v) || float.IsInfinity(v))) return false;
                var actual = new Vector3(values[0], values[1], values[2]);
                return angles ? Quaternion.Angle(Quaternion.Euler(actual), Quaternion.Euler(expected)) <= .01f : Vector3.Distance(actual, expected) <= .002f;
            }
            if (record.appearance?.path != path || record.appearance.guid != guid || binding.appearanceGuid != guid ||
                binding.prefabGuid != AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(a.prefab)) || record.centerCell != a.centerCell ||
                !Matches(record.appearancePosition, a.position) || !Matches(record.appearanceRotation, a.rotation, true) ||
                a.reservedCells == null || !a.reservedCells.Contains(a.centerCell) || record.footprint?.reservedCells != a.reservedCells.Length)
                throw new InvalidDataException("地点源记录与预制体/位置/占地不同源：" + binding.placeId);
            return a;
        }
    }
}
