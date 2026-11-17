using System;
using System.IO;
using System.Linq;
using UnityEditor;

namespace Snowrail.ArtTools
{
    /// <summary>Loads only already sited rural appearances; publishing their authoritative
    /// place records is a prerequisite, never an implicit side effect of scene integration.</summary>
    public static class WinterRuralScenes
    {
        const string Templates = "Assets/Art/WinterRuralTemplates";
        const string PreviousPlaces = "A3AF2B982B10DD5EDDC948DE896E034BD5617CF988A2B89E4FD48EC37F3D96DA";

        [MenuItem("Snowrail/聚落/增量接入农村批次（既有八场景）")]
        public static void Apply()
        {
            if (!Directory.Exists(Templates)) throw new DirectoryNotFoundException("尚未生成农村模板。");
            var appearances = Directory.GetDirectories(Templates)
                .Where(folder => !WinterRemoteRuralBatch.Keys.Contains(Path.GetFileName(folder)))
                .Select(folder => folder.Replace('\\', '/') + "/Site/Appearance.asset")
                .Where(File.Exists).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            if (appearances.Length < 1 || appearances.Length > 6)
                throw new InvalidOperationException("农村批次需要已完成选址的 1–6 处 Appearance；不会为凑数生成地点。");
            WinterRegionalCityScenes.ApplySites(
                new[] { "Assets/LocalWinterFoodWorldV01", "Assets/LocalWinterFoodRebuildV01" },
                appearances, PreviousPlaces, "rural-settlements");
        }
    }
}
