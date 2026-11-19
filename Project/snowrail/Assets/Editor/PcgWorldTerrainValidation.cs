using System;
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
    [InitializeOnLoad]
    public static class PcgWorldTerrainValidation
    {
        const string Key = "PcgWorldTerrainValidation";
        const string Folder = "Library/P1TerrainEvidence";
        static int stage, visited, peakChunks;
        static long peakBytes;
        static double deadline;
        static Transform focus;
        static RenderTexture runtimeTarget;
        static PcgWorldTerrainValidation() { if (SessionState.GetBool(Key, false)) Attach(); }

        public static void Run()
        {
            EditorSceneManager.OpenScene(PcgWorldTerrainReview.ScenePath);
            var profile = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
            var map = profile.world.LoadMapData();
            int columns = Mathf.CeilToInt(map.Cols / (float)profile.chunkCells);
            var shore = map.Cells.Where(c => c.IsLake && c.Neighbours.Any(n => !map.Cells[n].HasWater))
                .OrderBy(c => Mathf.Abs(c.X - map.Cols * map.CellW * .5f) + Mathf.Abs(c.Z - map.Rows * .75f)).First();
            var targets = new[] { map.Cells[76851], map.Cells.OrderByDescending(c => c.Height).First(), shore, map.Cells[460694] };
            for (int i = 0; i < targets.Length; i++)
            {
                var cell = targets[i];
                int chunk = (cell.Index / map.Cols / profile.chunkCells) * columns + cell.Index % map.Cols / profile.chunkCells;
                SessionState.SetInt(Key + i, chunk);
                SessionState.SetVector3(Key + "position" + i, new Vector3(cell.X, PcgWorldTerrainGeometry.Surface(cell), cell.Z) + profile.world.mapSource.RootOffset);
                var payload = MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath, "WildernessChunks/P1TerrainLocal/Terrain" + chunk.ToString("D4") + ".bytes"));
                var expected = new Vector3(cell.X, PcgWorldTerrainGeometry.Surface(cell), cell.Z);
                if (!payload.vertices.Any(v => Vector3.Distance(v, expected) < .0001f))
                    throw new Exception("Authoritative cell center differs from its detail terrain");
            }
            var stream = Object.FindObjectOfType<MapStreamController>();
            if (stream.chunks.Length != columns * Mathf.CeilToInt(map.Rows / (float)profile.chunkCells)) throw new Exception("Missing terrain chunks");
            if (stream.chunks.Any(c => c.meshBytes > stream.profile.maxMeshMiB * 1024L * 1024L)) throw new Exception("A terrain chunk cannot fit its budget");
            var elevations = new System.Collections.Generic.Dictionary<Vector2Int, float>();
            foreach (var filter in stream.GetComponentsInChildren<MeshFilter>())
            foreach (var vertex in filter.sharedMesh.vertices)
            {
                var key = new Vector2Int(Mathf.RoundToInt(vertex.x * 100), Mathf.RoundToInt(vertex.z * 100));
                if (elevations.TryGetValue(key, out float height) && Mathf.Abs(height - vertex.y) > .001f)
                    throw new Exception("Adjacent overview samples disagree at " + key);
                elevations[key] = vertex.y;
            }
            Directory.CreateDirectory(Folder);
            SessionState.SetBool(Key, true); SessionState.SetFloat(Key + "start", (float)EditorApplication.timeSinceStartup);
            Attach(); EditorApplication.isPlaying = true;
        }

        static void Attach() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
        static void Tick()
        {
            if (!SessionState.GetBool(Key, false)) return;
            try
            {
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + "start", 0) > 180) throw new Exception("P1 terrain validation timed out");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                var stream = Object.FindObjectOfType<MapStreamController>(); if (!stream) return;
                if (stream.Errors > 0) throw new Exception("Terrain streaming errors: " + stream.Errors);
                peakChunks = Math.Max(peakChunks, stream.ResidentCount); peakBytes = Math.Max(peakBytes, stream.ResidentBytes);
                if (stream.ResidentCount > stream.profile.maxResidentChunks || stream.ResidentBytes > stream.profile.maxMeshMiB * 1024L * 1024L)
                    throw new Exception("Terrain residency exceeded configured budget");
                foreach (var chunk in stream.chunks)
                    if (chunk.WantsNear && !chunk.Resident && !chunk.overview.enabled) throw new Exception("Missing terrain fallback while loading");
                var camera = Camera.main;
                if (stage == 0)
                {
                    runtimeTarget = new RenderTexture(1280, 720, 24); runtimeTarget.Create(); camera.targetTexture = runtimeTarget;
                    Capture(camera, "overview.png");
                    focus = new GameObject("Terrain test observer").transform;
                    stream.detail.detailFoci = new[] { focus };
                    stage = 1; Position(camera); deadline = EditorApplication.timeSinceStartup + 35;
                }
                else if (stage == 1)
                {
                    var target = stream.chunks[SessionState.GetInt(Key + visited, -1)];
                    if (target.Resident && !stream.Loading)
                    {
                        Capture(camera, "near-" + visited + ".png");
                        visited++;
                        if (visited < 4) { Position(camera); deadline = EditorApplication.timeSinceStartup + 35; }
                        else
                        {
                            stream.detail.detailFoci = new Transform[0]; camera.orthographicSize = 1100;
                            stage = 2; deadline = EditorApplication.timeSinceStartup + 15;
                        }
                    }
                    else if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Terrain target did not finish loading");
                }
                else if (stage == 2)
                {
                    if (stream.ResidentCount == 0 && !stream.Loading)
                    {
                        if (stream.chunks.Any(c => !File.Exists(Path.Combine(Application.streamingAssetsPath, "WildernessChunks", c.relativeFile))))
                            throw new Exception("Streaming removed persistent cache files");
                        File.WriteAllText(Folder + "/verified.txt", $"PASS: four terrain viewpoints; overview fallback, residency budget and release; local cache preserved.\nVisits={visited}\nLoads={stream.Loads}\nReleases={stream.Releases}\nPeakChunks={peakChunks}\nPeakBytes={peakBytes}\nUploadPeakMs={stream.PeakUploadStepMilliseconds:F3}\nTerrain only; seam quality requires image inspection; not P1 train/performance acceptance.\n");
                        Finish(0);
                    }
                    else if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Terrain did not release after zooming out");
                }
                if (runtimeTarget && EditorApplication.isPlaying) camera.Render();
            }
            catch (Exception error) { File.WriteAllText(Folder + "/verified.txt", "FAIL\n" + error); Finish(1); }
        }

        static void Position(Camera camera)
        {
            focus.position = SessionState.GetVector3(Key + "position" + visited, Vector3.zero);
            camera.orthographicSize = 55;
            camera.transform.position = focus.position + new Vector3(0, 110, -80); camera.transform.LookAt(focus.position);
        }
        static void Capture(Camera camera, string name)
        {
            var target = RenderTexture.GetTemporary(1280, 720, 24); var previous = camera.targetTexture; var active = RenderTexture.active;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
                File.WriteAllBytes(Folder + "/" + name, image.EncodeToPNG());
            }
            finally { camera.targetTexture = previous; RenderTexture.active = active; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(image); }
        }
        static void Finish(int code)
        {
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick; EditorApplication.isPlaying = false;
            if (runtimeTarget) { if (Camera.main) Camera.main.targetTexture = null; runtimeTarget.Release(); Object.DestroyImmediate(runtimeTarget); }
            EditorApplication.Exit(code);
        }
    }
}
