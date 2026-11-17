using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Measures actual logical-world residency independently of visual mesh budgets.</summary>
    public static class PcgWorldMemoryReview
    {
        [Serializable] sealed class Snapshot
        {
            public string stage;
            public int cells;
            public long managedLiveBytes, unityAllocatedBytes, workingSetBytes, privateBytes;
            public double loadMilliseconds;
        }
        [Serializable] sealed class Report
        {
            public string mapRevision, scope;
            public Snapshot baseline, raw, prepared;
            public long rawManagedDelta, preparedManagedDelta;
        }
        public static void Run()
        {
            const string folder = "Library/P1WorldMemoryEvidence";
            Directory.CreateDirectory(folder);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Use the independent validation project.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var profile = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var world = profile.world;
                var report = new Report { mapRevision = world.mapSource.Revision,
                    scope = "Independent Editor, empty scene, post-full-GC logical map snapshots. No terrain/forest meshes or train. OS private/working-set are process totals, not exclusive map costs. No ten-region performance claim." };
                report.baseline = Take("baseline", 0, 0);
                report.raw = Measure(world.mapSource.Load, "raw archive");
                // The raw MapData has left its measurement scope before the prepared world is loaded.
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                report.prepared = Measure(world.LoadMapData, "prepared shared world");
                report.rawManagedDelta = report.raw.managedLiveBytes - report.baseline.managedLiveBytes;
                report.preparedManagedDelta = report.prepared.managedLiveBytes - report.baseline.managedLiveBytes;
                if (report.raw.cells != 840000 || report.prepared.cells != 840000) throw new Exception("Unexpected P1 logical world size");
                File.WriteAllText(folder + "/report.json", JsonUtility.ToJson(report, true));
                File.WriteAllText(folder + "/verified.txt", "PASS: raw and prepared P1 measured in separate live scopes, 840000 cells each.\nSee report.json for post-GC managed residency and process-wide totals. This is not Player or final-world performance acceptance.\n");
                EditorApplication.Exit(0);
            }
            catch (Exception error) { File.WriteAllText(folder + "/verified.txt", "FAIL\n" + error); EditorApplication.Exit(1); }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static Snapshot Measure(Func<MapData> load, string label)
        {
            var timer = Stopwatch.StartNew(); var map = load(); timer.Stop();
            var result = Take(label, map.Cells.Length, timer.Elapsed.TotalMilliseconds);
            GC.KeepAlive(map); return result;
        }
        static Snapshot Take(string label, int cells, double milliseconds)
        {
            long managed = GC.GetTotalMemory(true);
            using (var process = Process.GetCurrentProcess())
            {
                process.Refresh(); return new Snapshot { stage = label, cells = cells, loadMilliseconds = milliseconds,
                    managedLiveBytes = managed, unityAllocatedBytes = Profiler.GetTotalAllocatedMemoryLong(),
                    workingSetBytes = process.WorkingSet64, privateBytes = process.PrivateMemorySize64 };
            }
        }
    }
}
