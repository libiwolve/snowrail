using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgTreeTemplateReview
    {
        const string Study = "Assets/LocalSandboxCache/WinterTreeTemplates02";
        const string Check = "Assets/LocalSandboxCache/TreeTemplateRebakeCheck";
        static string Output => Environment.GetEnvironmentVariable("P1_TREE_REVIEW");

        public static void VerifySavedKit()
        {
            try
            {
                if (!Application.isBatchMode || string.IsNullOrEmpty(Output) ||
                    !Application.dataPath.Replace('\\', '/').Contains("/.unity-riverbend-sandbox/"))
                    throw new InvalidOperationException("Independent tree review required.");
                var world = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Study + "/Presentation.asset");
                if (!world || !world.vegetation || !world.vegetation.palette) throw new Exception("Saved kit missing");
                foreach (var template in world.vegetation.palette.templates) template.Validate();
                PcgForestMaterialContract.Validate(world.vegetation, world.groundForestOverviewMaterial, true);
                if (ShaderUtil.ShaderHasError(world.vegetation.nearMaterial.shader)) throw new Exception("Near shader error");
                File.WriteAllText(Path.Combine(Output, "kit-verified.txt"),
                    "Current code compiled; saved template references and near/far material contract validated after removing rejected coverage experiment.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!string.IsNullOrEmpty(Output)) File.WriteAllText(Path.Combine(Output, "kit-failure.txt"), e.ToString());
                EditorApplication.Exit(1);
            }
        }

        public static void Run()
        {
            try
            {
                if (!Application.isBatchMode || string.IsNullOrEmpty(Output) || Directory.Exists(Check) ||
                    !Application.dataPath.Replace('\\', '/').Contains("/.unity-riverbend-sandbox/"))
                    throw new InvalidOperationException("New independent tree review required.");
                EditorSceneManager.OpenScene(Study + "/SnowBiomes.unity");
                var source = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Study + "/Presentation.asset");
                CaptureLowViews(source);
                var protectedPaths = AssetDatabase.GetDependencies(Study + "/Presentation.asset", true)
                    .Concat(new[] { Study + "/SnowBiomes.unity" }).Where(File.Exists).Distinct().ToArray();
                var before = protectedPaths.ToDictionary(p => p, PcgGenerationFingerprint.HashFile);

                Directory.CreateDirectory(Check); AssetDatabase.Refresh();
                var world = Object.Instantiate(source);
                var forest = Object.Instantiate(source.vegetation); world.vegetation = forest;
                var palette = Object.Instantiate(forest.palette); forest.palette = palette;
                palette.templates = (PcgBiomeTreeTemplate[])palette.templates.Clone();
                int index = Array.FindIndex(palette.templates, t => t.biome == 5);
                if (index < 0) throw new Exception("Larch template missing");
                var template = Object.Instantiate(palette.templates[index]);
                template.prefabs = (GameObject[])template.prefabs.Clone(); palette.templates[index] = template;
                string sourcePrefab = AssetDatabase.GetAssetPath(template.prefabs[0]);
                string editedPrefab = Check + "/EditedLarch.prefab";
                if (!AssetDatabase.CopyAsset(sourcePrefab, editedPrefab)) throw new IOException("Copy prefab failed");
                var content = PrefabUtility.LoadPrefabContents(editedPrefab);
                try
                {
                    content.transform.localScale *= 1.15f;
                    PrefabUtility.SaveAsPrefabAsset(content, editedPrefab);
                }
                finally { PrefabUtility.UnloadPrefabContents(content); }
                template.prefabs[0] = AssetDatabase.LoadAssetAtPath<GameObject>(editedPrefab);
                AssetDatabase.CreateAsset(template, Check + "/EditedLarchTemplate.asset");
                AssetDatabase.CreateAsset(palette, Check + "/SourcePalette.asset");
                AssetDatabase.CreateAsset(forest, Check + "/Forest.asset");
                AssetDatabase.CreateAsset(world, Check + "/Presentation.asset");
                AssetDatabase.SaveAssets();
                string editedHash = PcgGenerationFingerprint.HashFile(editedPrefab);
                var oldMesh = source.vegetation.palette.entries.Single(e => e.biome == 5).models[0];
                var oldVertices = oldMesh.vertices;
                var oldPalette = forest.palette;
                File.WriteAllText(Path.Combine(Output, "progress.txt"), "Rebaking edited copy; source prefabs and scenes protected");
                PcgBiomeTemplateBaker.Rebuild(world, Check + "/Rebaked");
                if (forest.palette == oldPalette || forest.palette.templates[index] != template ||
                    template.prefabs[0] != AssetDatabase.LoadAssetAtPath<GameObject>(editedPrefab))
                    throw new Exception("Edited template was not consumed");
                var newVertices = forest.palette.entries.Single(e => e.biome == 5).models[0].vertices;
                if (oldVertices.Length != newVertices.Length || oldVertices.Where((v, i) =>
                    Vector3.Distance(v * 1.15f, newVertices[i]) > .00001f).Any())
                    throw new Exception("Edited prefab root scale was not baked");
                if (editedHash != PcgGenerationFingerprint.HashFile(editedPrefab) ||
                    before.Any(pair => PcgGenerationFingerprint.HashFile(pair.Key) != pair.Value))
                    throw new Exception("Source assets changed during rebuild");
                PcgForestMaterialContract.Validate(forest, forest.overviewMaterial, true);
                // Repeat candidate construction: identity, placement and tint must survive a fresh call.
                var map = source.world.LoadMapData(); var f = source.vegetation;
                var first = PcgForestScatter.Candidates(map, source.world.settings.biome, f, 0, 0, map.Cols, map.Rows);
                var second = PcgForestScatter.Candidates(map, source.world.settings.biome, f, 0, 0, map.Cols, map.Rows);
                if (first.Count == 0 || first.Count != second.Count || first.Where((t, i) =>
                    t.cellId != second[i].cellId || t.position != second[i].position ||
                    t.height != second[i].height || t.variant != second[i].variant ||
                    t.palette != second[i].palette || t.colorJitter != second[i].colorJitter).Any())
                    throw new Exception("Tree candidates changed across repeated generation");
                File.WriteAllText(Path.Combine(Output, "passed.txt"),
                    "Edited larch Prefab (root scale x1.15) consumed by new meshes and paired atlas; " +
                    before.Count + " source files unchanged; edited prefab unchanged by rebuild; " + first.Count +
                    " candidates repeat with identical identity/position/height/variant/palette/tint. " +
                    "Saved sample low-angle near/far captures; no source scene saved or full journey driving claim.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!string.IsNullOrEmpty(Output)) File.WriteAllText(Path.Combine(Output, "failure.txt"), e.ToString());
                EditorApplication.Exit(1);
            }
        }

        static void CaptureLowViews(PcgWorldPresentation world)
        {
            var scene = EditorSceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            var camera = roots.Select(r => r.GetComponent<Camera>()).Single(c => c);
            var map = world.world.LoadMapData(); var forest = world.vegetation;
            var surface = new MapProtectedSurface(map, world.sharedSurface);
            var candidates = PcgForestScatter.Filter(map,
                PcgForestScatter.Candidates(map, world.world.settings.biome, forest, 0, 0, map.Cols, map.Rows), forest);
            int size = world.chunkCells, cols = Mathf.CeilToInt(map.Cols / (float)size);
            int Chunk(PcgForestTree t) => t.cellId / map.Cols / size * cols + t.cellId % map.Cols / size;
            var manifest = new List<string>();
            for (int i = 0; i < world.world.settings.biome.rules.Length; i++)
            {
                var rule = world.world.settings.biome.rules[i];
                manifest.Add("ruleIndex=" + i + ", ruleName=" + rule.name + ", priority=" + rule.priority);
            }
            File.WriteAllLines(Path.Combine(Output, "rule-map.txt"), manifest);
            foreach (int biome in new[] { 4, 5, 6 })
            {
                var group = candidates.Where(t => map.Cells[t.cellId].Biome == biome)
                    .GroupBy(Chunk).OrderByDescending(g => g.Count()).First().ToList();
                var middle = group.Aggregate(Vector3.zero, (p, t) => p + t.position) / group.Count;
                var target = group.OrderBy(t => (t.position - middle).sqrMagnitude).First().position;
                if (!surface.TrySample(target.x, target.z, out float height)) throw new Exception("Target outside ground");
                target.y = height + 2;
                var eye = target + new Vector3(0, 0, -20);
                if (!surface.TrySample(eye.x, eye.z, out height)) throw new Exception("Camera outside ground");
                eye.y = height + 3;
                var root = roots.Single(r => r.name == world.world.settings.biome.RuleOf(biome).name);
                foreach (var r in roots.Where(r => r.transform.Find("近景树"))) r.SetActive(r == root);
                var near = root.transform.Find("近景树").gameObject;
                var far = root.transform.Find("远景树").gameObject;
                camera.orthographic = true; camera.orthographicSize = 32;
                var overhead = new Vector3(12, 37, -45);
                // Same camera and same tree positions for coverage review.
                camera.transform.SetPositionAndRotation(target + overhead, Quaternion.LookRotation(-overhead));
                near.SetActive(true); far.SetActive(false);
                PcgShoreSurfaceReview.Capture(camera, Path.Combine(Output, "biome-" + biome + "-overview-near.png"));
                near.SetActive(false); far.SetActive(true);
                PcgShoreSurfaceReview.Capture(camera, Path.Combine(Output, "biome-" + biome + "-overview-far.png"));
                camera.orthographic = false; camera.fieldOfView = 55;
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                near.SetActive(true); far.SetActive(false);
                PcgShoreSurfaceReview.Capture(camera, Path.Combine(Output, "biome-" + biome + "-low-near.png"));
                near.SetActive(false); far.SetActive(true);
                PcgShoreSurfaceReview.Capture(camera, Path.Combine(Output, "biome-" + biome + "-low-far.png"));
            }
        }
    }
}
