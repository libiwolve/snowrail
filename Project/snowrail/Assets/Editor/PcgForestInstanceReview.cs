using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgForestInstanceReview
    {
        public static void Run()
        {
            string output = Environment.GetEnvironmentVariable("P1_FOREST_INSTANCE_REVIEW");
            try
            {
                if (!Application.isBatchMode || string.IsNullOrEmpty(output) ||
                    !Application.dataPath.Replace('\\', '/').Contains("/.unity-riverbend-sandbox/"))
                    throw new Exception("Independent instance review required");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var profile = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgTemplateForestJourney.Folder + "/Presentation.asset").vegetation;
                var set = AssetDatabase.LoadAssetAtPath<MapForestInstanceSet>(PcgTemplateForestJourney.Folder + "/Forest/ForestModels.asset");
                var file = "Assets/StreamingAssets/WildernessChunks/P1TemplateForest/Forest0126.bytes";
                var full = MapForestFile.Read(file, 48L * 1048576, set.revision);
                var trees = full.trees.Where(t => t.palette == profile.palette.Pick(5, .5f)).Take(100).ToArray();
                if (trees.Length < 10) throw new Exception("Review sample missing larch trees");
                var data = new MapForestFile { revision = set.revision, trees = trees };
                var batches = new MapForestBatches(data, set);
                var combined = PcgWorldForest.Detail(trees, profile, "Instance parity comparison");
                var root = new GameObject("Same forest records"); root.layer = 29;
                root.AddComponent<MeshFilter>().sharedMesh = combined;
                var renderer = root.AddComponent<MeshRenderer>(); renderer.sharedMaterial = profile.nearMaterial;
                var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional;
                sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(35, -35, 0);
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.65f, .72f, .78f);
                var camera = new GameObject("Parity camera").AddComponent<Camera>(); camera.enabled = false;
                camera.cullingMask = 1 << 29; camera.orthographic = true; camera.aspect = 16f / 9;
                camera.orthographicSize = Mathf.Max(8, combined.bounds.extents.magnitude * .7f);
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.67f, .75f, .80f);
                camera.nearClipPlane = .1f; camera.farClipPlane = 1000;
                var offset = new Vector3(12, 37, -45);
                camera.transform.SetPositionAndRotation(combined.bounds.center + offset, Quaternion.LookRotation(-offset));
                var rt = new RenderTexture(1280, 720, 24); rt.Create(); camera.targetTexture = rt;
                Texture2D Capture(string name)
                {
                    camera.Render(); var prior = RenderTexture.active; RenderTexture.active = rt;
                    var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply(); RenderTexture.active = prior;
                    File.WriteAllBytes(Path.Combine(output, name + ".png"), image.EncodeToPNG()); return image;
                }
                var meshImage = Capture("combined"); renderer.enabled = false;
                var background = Capture("background");
                int callbacks = 0;
                void Draw(ScriptableRenderContext context, Camera view)
                {
                    if (view != camera) return;
                    callbacks++; batches.Draw(camera, root.transform);
                }
                Texture2D instanceImage;
                RenderPipelineManager.beginCameraRendering += Draw;
                try { instanceImage = Capture("instances"); }
                finally { RenderPipelineManager.beginCameraRendering -= Draw; }
                var a = meshImage.GetPixels32(); var b = instanceImage.GetPixels32(); var bg = background.GetPixels32();
                long difference = 0; int geometryPixels = 0, drawnPixels = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    int diff = Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
                    difference += diff;
                    if (a[i].r != bg[i].r || a[i].g != bg[i].g || a[i].b != bg[i].b) geometryPixels++;
                    if (b[i].r != bg[i].r || b[i].g != bg[i].g || b[i].b != bg[i].b) drawnPixels++;
                }
                double mean = difference / (double)(a.Length * 3);
                if (callbacks != 1 || geometryPixels < 500 || drawnPixels < geometryPixels * .95 || mean > 1)
                    throw new Exception($"Instance raster parity failed: callbacks={callbacks}, meshPixels={geometryPixels}, instancePixels={drawnPixels}, meanError={mean:F5}");
                File.WriteAllText(Path.Combine(output, "passed.txt"),
                    $"Same {trees.Length} actual tree records, same shader/light/camera; combined pixels {geometryPixels}, instanced pixels {drawnPixels}, RGB mean absolute byte error {mean:F6}; camera-specific callback draw verified. Trees include fixed tint. No scene saved.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e); if (!string.IsNullOrEmpty(output)) File.WriteAllText(Path.Combine(output, "failure.txt"), e.ToString());
                EditorApplication.Exit(1);
            }
        }
    }
}
