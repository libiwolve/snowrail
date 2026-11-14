using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Exercises actual terrain streaming with a remote ground observer and continuous map zoom.</summary>
    [InitializeOnLoad]
    public static class PcgWorldObserverValidation
    {
        const string Key = "PcgWorldObserverValidation";
        const string Folder = "Library/P1ObserverEvidence";
        static Camera mapCamera, groundCamera;
        static RenderTexture mapTarget, groundTarget;
        static MapStreamController stream;
        static Vector3[] positions;
        static int stage, frames, peakChunks;
        static long peakBytes;
        static double deadline, zoomStart;
        static bool capturedMiddle;
        static PcgWorldObserverValidation() { if (SessionState.GetBool(Key, false)) Attach(); }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use the independent validation project.");
            Directory.CreateDirectory(Folder);
            EditorSceneManager.OpenScene(PcgWorldTerrainReview.ScenePath);
            var profile = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
            var map = profile.world.LoadMapData();
            int columns = Mathf.CeilToInt(map.Cols / (float)profile.chunkCells);
            foreach (int site in new[] { 76851, 460694 })
            {
                var cell = map.Cells[site];
                SessionState.SetVector3(Key + site, new Vector3(cell.X, PcgWorldTerrainGeometry.Surface(cell), cell.Z) + profile.world.mapSource.RootOffset);
                int chunk = site / map.Cols / profile.chunkCells * columns + site % map.Cols / profile.chunkCells;
                SessionState.SetInt(Key + "chunk" + site, chunk);
            }
            SessionState.SetBool(Key, true); SessionState.SetFloat(Key + "start", (float)EditorApplication.timeSinceStartup);
            Attach(); EditorApplication.isPlaying = true;
        }

        static void Attach() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
        static void Tick()
        {
            if (!SessionState.GetBool(Key, false)) return;
            try
            {
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + "start", 0) > 240)
                    throw new Exception("Observer validation timed out");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                if (!stream) stream = Object.FindObjectOfType<MapStreamController>();
                if (!stream) return;
                if (stage == 0) Initialize();
                CheckBudgetAndFallback();
                var local = stream.chunks[SessionState.GetInt(Key + "chunk460694", -1)];
                if (stage == 1)
                {
                    if (local.Resident && local.WantsNear && !stream.Loading)
                    {
                        Capture(groundCamera, groundTarget, "ground-before.png");
                        stage = 2; zoomStart = EditorApplication.timeSinceStartup;
                    }
                    else if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Remote ground camera did not acquire near terrain");
                }
                else if (stage == 2)
                {
                    double elapsed = EditorApplication.timeSinceStartup - zoomStart;
                    float t = Mathf.Clamp01((float)elapsed / 24);
                    // Logarithmic out-and-back sweep crosses every detail threshold, with another observer held near ground.
                    mapCamera.orthographicSize = Mathf.Exp(Mathf.Lerp(Mathf.Log(40), Mathf.Log(1100), Mathf.Sin(t * Mathf.PI)));
                    if (!local.WantsNear || !local.Resident) throw new Exception("Map zoom downgraded remote ground detail");
                    if (!capturedMiddle && t >= .5f)
                    {
                        Capture(mapCamera, mapTarget, "map-far-ground-still-near.png");
                        Capture(groundCamera, groundTarget, "ground-during-far-map.png"); capturedMiddle = true;
                    }
                    if (t >= 1)
                    {
                        Capture(mapCamera, mapTarget, "map-near.png");
                        mapCamera.orthographicSize = 1100; groundCamera.enabled = false;
                        stream.detail.detailFoci = new[] { groundCamera.transform };
                        stage = 3; deadline = EditorApplication.timeSinceStartup + 5;
                    }
                }
                else if (stage == 3)
                {
                    if (!local.Resident || !local.WantsNear) throw new Exception("Explicit detail focus failed after camera disabled");
                    if (EditorApplication.timeSinceStartup > deadline)
                    {
                        stream.detail.detailFoci = new Transform[0]; stage = 4;
                        deadline = EditorApplication.timeSinceStartup + 25;
                    }
                }
                else if (stage == 4)
                {
                    if (stream.ResidentCount == 0 && !stream.Loading)
                    {
                        if (frames < 100 || !capturedMiddle) throw new Exception("Insufficient rendered zoom evidence");
                        for (int i = 0; i < stream.chunks.Length; i++)
                        {
                            if (stream.chunks[i].transform.position != positions[i]) throw new Exception("Zoom moved a world chunk");
                            if (!File.Exists(Path.Combine(Application.streamingAssetsPath, "WildernessChunks", stream.chunks[i].relativeFile)))
                                throw new Exception("Streaming deleted persistent cache");
                        }
                        File.WriteAllText(Folder + "/verified.txt", $"PASS: remote ground camera requests near detail while map continuously zooms 40->1100->40; explicit focus preserves detail after camera is disabled; all near meshes released after focus removal.\nRenderedTicks={frames}\nLoads={stream.Loads}\nReleases={stream.Releases}\nPeakChunks={peakChunks}\nPeakBytes={peakBytes}\nUploadPeakMs={stream.PeakUploadStepMilliseconds:F3}\nPASS: visible terrain has fallback; configured residency respected; chunk positions unchanged; local files preserved.\nTerrain-only Editor test, not final P1 Player, train or forest acceptance. Visual quality still requires image review.\n");
                        Finish(0); return;
                    }
                    if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Near meshes did not release after observers withdrew");
                }
                mapCamera.Render(); if (groundCamera.enabled) groundCamera.Render(); frames++;
            }
            catch (Exception error) { File.WriteAllText(Folder + "/verified.txt", "FAIL\n" + error); Finish(1); }
        }

        static void Initialize()
        {
            mapCamera = Camera.main;
            mapTarget = Target(1280, 720); mapCamera.targetTexture = mapTarget;
            var west = SessionState.GetVector3(Key + "76851", Vector3.zero);
            mapCamera.transform.position = west + new Vector3(0, 110, -80); mapCamera.transform.LookAt(west); mapCamera.orthographicSize = 40;
            groundCamera = new GameObject("Independent environment observer").AddComponent<Camera>();
            groundTarget = Target(640, 360); groundCamera.targetTexture = groundTarget;
            groundCamera.nearClipPlane = .1f; groundCamera.farClipPlane = 300; groundCamera.fieldOfView = 60;
            groundCamera.clearFlags = CameraClearFlags.SolidColor; groundCamera.backgroundColor = mapCamera.backgroundColor;
            var east = SessionState.GetVector3(Key + "460694", Vector3.zero);
            groundCamera.transform.position = east + new Vector3(0, 4, -8);
            groundCamera.transform.LookAt(east + new Vector3(0, 1, 25));
            stream.detail.observers = new[] { mapCamera, groundCamera }; stream.detail.detailFoci = new Transform[0];
            positions = stream.chunks.Select(c => c.transform.position).ToArray();
            stage = 1; deadline = EditorApplication.timeSinceStartup + 60;
        }

        static void CheckBudgetAndFallback()
        {
            if (stream.Errors != 0) throw new Exception("Streaming reported " + stream.Errors + " errors");
            peakChunks = Math.Max(peakChunks, stream.ResidentCount); peakBytes = Math.Max(peakBytes, stream.ResidentBytes);
            if (stream.ResidentCount > stream.profile.maxResidentChunks || stream.ResidentBytes > stream.profile.maxMeshMiB * 1024L * 1024L)
                throw new Exception("Multi-observer residency exceeded budget");
            foreach (var chunk in stream.chunks)
                if (chunk.WantsNear && !chunk.Resident && !chunk.overview.enabled) throw new Exception("Visible terrain missing both near mesh and fallback");
        }

        static RenderTexture Target(int width, int height) { var rt = new RenderTexture(width, height, 24); rt.Create(); return rt; }
        static void Capture(Camera camera, RenderTexture target, string name)
        {
            var previous = RenderTexture.active; var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.Render(); RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); texture.Apply();
                File.WriteAllBytes(Folder + "/" + name, texture.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; Object.DestroyImmediate(texture); }
        }
        static void Finish(int code)
        {
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick;
            if (mapCamera) mapCamera.targetTexture = null;
            if (groundCamera) groundCamera.targetTexture = null;
            foreach (var rt in new[] { mapTarget, groundTarget }) if (rt) { rt.Release(); Object.DestroyImmediate(rt); }
            EditorApplication.isPlaying = false; EditorApplication.Exit(code);
        }
    }
}
