using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class MapStreamBoundsReview
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly MethodInfo Refresh = typeof(MapDetailController).GetMethod("Refresh", Private);
        static readonly MethodInfo Capture = typeof(MapStreamController).GetMethod("CaptureViews", Private);
        static readonly MethodInfo Priority = typeof(MapStreamController).GetMethod("Priority", Private);
        static string Output => Path.GetFullPath("../../美术/主项目集成-2026-11-13/stream-bounds");
        static void Read(MapDetailController detail, Dictionary<MapStreamChunk, Bounds> bounds)
            => Refresh.Invoke(detail, new object[] { bounds });

        [MenuItem("Snowrail/开发诊断/核对同步地块范围复用")]
        static void Run()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty || SceneManager.sceneCount != 1 ||
                scene.path != "Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的主沙盘编辑状态运行。");
            Directory.CreateDirectory(Output);
            string path = scene.path;
            byte[] savedScene = File.ReadAllBytes(path);
            var layers = Object.FindObjectsOfType<MapStreamController>();
            if (layers.Length != 6 || layers.Sum(s => s.chunks.Length) != 1686)
                throw new InvalidOperationException("预期当前六层、1686 个分块。");
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var map = new GameObject("Bounds review map").AddComponent<Camera>();
            var window = new GameObject("Bounds review window").AddComponent<Camera>();
            var focus = new GameObject("Bounds review focus").transform;
            map.orthographic = true; map.aspect = window.aspect = 16f / 9f;
            map.farClipPlane = window.farClipPlane = 5000;
            var bounds = new Dictionary<MapStreamChunk, Bounds>();
            var timings = new List<string> { "round,liveBoundsMs,reusedBoundsMs" };
            int comparisons = 0, fallbacks = 0;
            try
            {
                for (int variant = 0; variant < 12; variant++)
                {
                    focus.position = new Vector3(200 + variant * 130, 10, 200 + variant * 35);
                    map.orthographicSize = variant % 3 == 0 ? 630 : variant % 3 == 1 ? 65 : 24;
                    map.transform.position = focus.position + new Vector3(0, 1, -1).normalized * map.orthographicSize * 2.6f;
                    map.transform.LookAt(focus);
                    window.transform.position = focus.position + new Vector3(0, 2.6f, 0);
                    window.transform.rotation = Quaternion.Euler(0, variant * 57, 0);
                    window.enabled = variant % 4 != 0;
                    var projection = window.projectionMatrix; projection.m02 += .17f;
                    window.projectionMatrix = projection;
                    foreach (var layer in layers)
                    {
                        var detail = layer.detail;
                        var oldCameras = detail.observers; var oldFoci = detail.detailFoci; var oldPatches = detail.patches;
                        try
                        {
                            detail.observers = new[] { map, window };
                            detail.detailFoci = variant % 3 == 0 ? Array.Empty<Transform>() : new[] { focus };
                            if (variant % 2 == 0) detail.patches = oldPatches.Where((p, i) => i % 2 == 0).Concat(new MapDetailPatch[] { null }).ToArray();
                            detail.Refresh(); Capture.Invoke(layer, null);
                            var expected = layer.chunks.Select(c => Priority.Invoke(layer, new object[] { c, c.WorldBounds })).ToArray();
                            var visible = oldPatches.Select(p => p.IsVisible).ToArray();
                            var near = oldPatches.Select(p => p.IsNear).ToArray();
                            Read(detail, bounds);
                            if (bounds.Count != detail.patches.Count(p => p)) throw new Exception("Incomplete or stale refresh snapshot.");
                            for (int i = 0; i < layer.chunks.Length; i++)
                            {
                                var chunk = layer.chunks[i];
                                if (!bounds.TryGetValue(chunk, out var b)) { b = chunk.WorldBounds; fallbacks++; }
                                if (!b.Equals(chunk.WorldBounds)) throw new Exception("Bounds differ: " + chunk.name);
                                var actual = Priority.Invoke(layer, new object[] { chunk, b });
                                if (!actual.Equals(expected[i])) throw new Exception("Priority differs: " + chunk.name);
                                comparisons++;
                            }
                            if (oldPatches.Where((p, i) => p.IsVisible != visible[i] || p.IsNear != near[i]).Any())
                                throw new Exception("Visibility or detail demand differs.");
                        }
                        finally { detail.observers = oldCameras; detail.detailFoci = oldFoci; detail.patches = oldPatches; }
                    }
                }

                // Same editor frame: parent motion, rotation, nonuniform scale, local
                // bound edits, removed patches and a missing profile must not reuse old data.
                var parent = new GameObject("Dynamic bounds parent").transform;
                var child = new GameObject("Dynamic bounds child"); child.transform.SetParent(parent, false);
                var chunkTest = child.AddComponent<MapStreamChunk>();
                var patch = child.AddComponent<MapDetailPatch>(); patch.stream = chunkTest;
                patch.farRenderer = child.AddComponent<MeshRenderer>();
                var control = child.AddComponent<MapDetailController>(); control.profile = layers[0].detail.profile;
                control.patches = new[] { patch };
                for (int i = 0; i < 16; i++)
                {
                    parent.position = new Vector3(i, -i, i * 2);
                    parent.rotation = Quaternion.Euler(i * 7, i * 11, i * 3);
                    parent.localScale = new Vector3(1 + i * .1f, 2, .7f);
                    chunkTest.localBounds = new Bounds(new Vector3(i * .3f, 0, 0), new Vector3(3, 4 + i, 5));
                    Read(control, bounds);
                    if (!bounds[chunkTest].Equals(chunkTest.WorldBounds)) throw new Exception("Dynamic bounds stale.");
                }
                control.patches = Array.Empty<MapDetailPatch>(); Read(control, bounds);
                if (bounds.Count != 0) throw new Exception("Removed patch retained.");
                control.patches = new[] { patch }; Read(control, bounds); control.profile = null; Read(control, bounds);
                if (bounds.Count != 0) throw new Exception("Missing profile retained old bounds.");

                // Interleaved local traversal timings. Excludes IO/rendering and is
                // deliberately not reported as player FPS or a full-frame benefit.
                float checksum = 0;
                double Measure(bool reuse)
                {
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    for (int repeat = 0; repeat < 12; repeat++) foreach (var layer in layers)
                    {
                        if (reuse) Read(layer.detail, bounds); else layer.detail.Refresh();
                        foreach (var c in layer.chunks)
                        {
                            var b = reuse && bounds.TryGetValue(c, out var found) ? found : c.WorldBounds;
                            checksum += b.center.x;
                        }
                    }
                    return timer.Elapsed.TotalMilliseconds;
                }
                Measure(false); Measure(true);
                for (int round = 0; round < 6; round++)
                {
                    double live, reused;
                    if (round % 2 == 0) { live = Measure(false); reused = Measure(true); }
                    else { reused = Measure(true); live = Measure(false); }
                    timings.Add(FormattableString.Invariant($"{round},{live:F4},{reused:F4}"));
                }
                File.WriteAllLines(Output + "/traversal.csv", timings);
                File.WriteAllText(Output + "/verified.txt", $"PASS: {comparisons} exact bounds/priority comparisons across six actual layers; {fallbacks} missing-patch fallbacks; 12 dual-camera/focus/zoom/custom-projection cases. Visibility and near demand unchanged.\n" +
                    "16 same-frame transform/local-bound edits, removed patches and missing profile passed. No cross-frame or render-callback cache.\n" +
                    $"Interleaved traversal timings only (12 six-layer passes per arm); excludes IO, rendering and full-frame performance. Checksum={checksum}.\n");
            }
            catch (Exception error) { File.WriteAllText(Output + "/failure.txt", error.ToString()); throw; }
            finally
            {
                EditorSceneManager.CloseScene(scratch, true);
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                if (!savedScene.SequenceEqual(File.ReadAllBytes(path))) throw new Exception("Saved scene changed.");
                File.WriteAllText(Output + "/restored.txt", path + "; dirty=" + SceneManager.GetActiveScene().isDirty + "; saved bytes unchanged");
            }
        }
    }
}
