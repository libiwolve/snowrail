using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgWorldForestValidation
    {
        const string Folder = "Library/P1ForestEvidence";
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            try
            {
                var forest = PcgWorldForest.EnsureProfile();
                var presentation = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var map = presentation.world.LoadMapData();
                int total = 0, populated = 0, bestCol = 0, bestRow = 0;
                var variants = new int[3]; var largest = new List<PcgForestTree>();
                for (int row = 0; row < map.Rows; row += presentation.chunkCells)
                for (int col = 0; col < map.Cols; col += presentation.chunkCells)
                {
                    var trees = PcgForestScatter.Candidates(map, presentation.world.settings.biome, forest, col, row, presentation.chunkCells, presentation.chunkCells);
                    if (trees.Count > 0) populated++;
                    foreach (var tree in trees)
                    {
                        var cell = map.Cells[tree.cellId];
                        if (cell.HasWater || cell.WaterDist <= forest.bankClearCells || tree.position.y != cell.Height ||
                            Vector2.Distance(new Vector2(cell.X, cell.Z), new Vector2(tree.position.x, tree.position.z)) > map.CellW * .4f + .0001f)
                            throw new Exception("Ecology candidate is on water or outside its source cell surface");
                        variants[tree.variant]++;
                    }
                    total += trees.Count;
                    if (trees.Count > largest.Count) { largest = trees; bestCol = col; bestRow = row; }
                }
                if (largest.Count == 0) throw new Exception("Prepared P1 ecology produced no forest");
                int half = presentation.chunkCells / 2;
                var split = PcgForestScatter.Candidates(map, presentation.world.settings.biome, forest, bestCol + half, bestRow, half, presentation.chunkCells);
                split.AddRange(PcgForestScatter.Candidates(map, presentation.world.settings.biome, forest, bestCol, bestRow, half, presentation.chunkCells));
                if (!Ordered(largest).SequenceEqual(Ordered(split))) throw new Exception("Tree placement changed with chunk order/partition");
                CheckFootprintRadius();
                string rail;
                try { presentation.world.LoadFinalRail(map); rail = "Curve accepted; station and physical integration remain separate."; }
                catch (InvalidDataException error) { rail = "NOT READY: " + error.Message; }
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var near = PcgWorldForest.Detail(largest, forest, "ForestEcologyStudy");
                long payload = MapMeshWriter.Write(near, Folder + "/ecology-study.bytes");
                var far = PcgWorldForest.Overview(largest, "ForestEcologyStudyOverview");
                foreach (var tree in largest)
                    if (!far.bounds.Contains(tree.position) || !far.bounds.Contains(tree.position + Vector3.up * tree.height))
                        throw new Exception("Proxy bounds omit a tree");
                var ground = PcgWorldTerrainGeometry.Detail(map, presentation, bestCol, bestRow, "ForestStudyGround");
                Render(near, far, ground, forest, largest);
                string report = $"PASS: deterministic P1 ecology candidates, source surface, water exclusion, crown footprint clearance, mesh roundtrip and proxy bounds.\nCandidates={total}\nPopulatedChunks={populated}\nLargestCandidateChunk={largest.Count}\nLargestChunkColRow={bestCol},{bestRow}\nVariants={string.Join(",", variants)}\nLargestNearPayload={payload}\nRail={rail}\nImages are ecological candidates only; final rail/settlement filtering is required before formal scene integration.\n";
                File.WriteAllText(Folder + "/verified.txt", report);
                EditorApplication.Exit(0);
            }
            catch (Exception error) { File.WriteAllText(Folder + "/verified.txt", "FAIL\n" + error); EditorApplication.Exit(1); }
        }

        static IEnumerable<PcgForestTree> Ordered(IEnumerable<PcgForestTree> trees) => trees.OrderBy(t => t.cellId).ThenBy(t => t.position.x).ThenBy(t => t.position.z);

        static void CheckFootprintRadius()
        {
            var cells = new[]
            {
                new MapCellDto { i = 0, x = 0, nb = new[] { 1 } },
                new MapCellDto { i = 1, x = 1.7320508f, nb = new[] { 0, 2 } },
                new MapCellDto { i = 2, x = 3.4641016f, nb = new[] { 1 } }
            };
            var map = new MapData(new MapDataDto { cols = 3, rows = 1, cellW = 1.7320508f, cells = cells });
            var settlements = new SettlementLayer.SettlementDto
            {
                level = new[] { 1, 0, 0 }, centers = new[] { new SettlementLayer.CenterDto { i = 0, lv = 1 } }
            };
            var layout = new PcgWorldLayout(map, settlements, new RailLayer.RailDto());
            var settings = ScriptableObject.CreateInstance<PcgClearanceSettings>(); settings.siteEdgeMargin = 0;
            try
            {
                var mask = new PcgPlacementMask(map, layout, settings);
                if (mask.Blocks(1.2f, 0) || !mask.Blocks(1.2f, 0, false, .4f) || mask.Blocks(3.46f, 0, false, .4f))
                    throw new Exception("Settlement footprint did not account for crown radius independently of trunk position");
                var shifted = new PcgPlacementMask(map, layout, settings, new[] { new[] { new Vector3(0, 0, 10), new Vector3(4, 0, 10) } });
                if (!shifted.Blocks(3.46f, 10, false, .4f) || shifted.Blocks(3.46f, 0, false, .4f))
                    throw new Exception("Final curve clearance did not follow its supplied geometry");
            }
            finally { Object.DestroyImmediate(settings); }
        }

        static void Render(Mesh near, Mesh far, Mesh ground, PcgForestProfile profile, List<PcgForestTree> trees)
        {
            GameObject Add(Mesh mesh, Material material)
            {
                var go = new GameObject(mesh.name); go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material; return go;
            }
            Add(ground, profile.nearMaterial); var model = Add(near, profile.nearMaterial); var proxy = Add(far, profile.overviewMaterial); proxy.SetActive(false);
            var light = new GameObject("Sun").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(35, -35, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.65f, .72f, .78f);
            var camera = new GameObject("Ecology study camera").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 32;
            camera.nearClipPlane = .1f; camera.farClipPlane = 500; camera.backgroundColor = new Color(.67f, .75f, .8f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            var center = near.bounds.center; camera.transform.position = center + new Vector3(0, 55, -45); camera.transform.LookAt(center);
            Capture(camera, "forest-near.png"); model.SetActive(false); proxy.SetActive(true); Capture(camera, "forest-proxy.png");
        }

        static void Capture(Camera camera, string name)
        {
            var target = RenderTexture.GetTemporary(1280, 720, 24); var active = RenderTexture.active;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply(); File.WriteAllBytes(Folder + "/" + name, image.EncodeToPNG());
            }
            finally { camera.targetTexture = null; RenderTexture.active = active; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(image); }
        }
    }
}
