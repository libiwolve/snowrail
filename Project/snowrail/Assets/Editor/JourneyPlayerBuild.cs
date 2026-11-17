using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Snowrail.ArtTools
{
    public static class JourneyPlayerBuild
    {
        public static void Build()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Build the evidence player in the independent review project.");
            string output = Path.GetFullPath("Builds/JourneyPlayer/JourneyReview.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { LongJourneyArtReview.ScenePath }, locationPathName = output,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development | BuildOptions.CompressWithLz4
            });
            Directory.CreateDirectory("Library/JourneyPlayer");
            File.WriteAllText("Library/JourneyPlayer/build.txt", result.summary.result + "\nBytes=" + result.summary.totalSize + "\nErrors=" + result.summary.totalErrors + "\nWarnings=" + result.summary.totalWarnings);
            EditorApplication.Exit(result.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
