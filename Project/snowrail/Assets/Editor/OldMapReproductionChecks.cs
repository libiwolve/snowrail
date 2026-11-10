using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.EditorTools;

namespace Snowrail.Validation
{
    /// <summary>Run the same menu used by teammates in a clean, unsaved scene.</summary>
    public static class OldMapReproductionChecks
    {
        public static void Batch()
        {
            string output = Environment.GetEnvironmentVariable("OLD_MAP_PROOF");
            if (!Application.isBatchMode || string.IsNullOrEmpty(output))
                throw new InvalidOperationException("Batch mode and OLD_MAP_PROOF output directory required.");
            try
            {
                Directory.CreateDirectory(output);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var settings = AssetDatabase.LoadAssetAtPath<PcgSettings>("Assets/Settings/PcgSettings/PcgSettings.asset");
                int[] expected = { 9445, 12941, 18974 };
                if (!settings || settings.siteAppearances == null || settings.siteAppearances.Any(s => !s || !s.prefab) ||
                    !settings.siteAppearances.Select(s => s.centerCell).OrderBy(i => i).SequenceEqual(expected))
                    throw new Exception("The three original settlement appearances are not fully restored.");
                var data = MapDataLoader.LoadFromStreamingAssets();
                if (data == null || data.Cols != 304 || data.Rows != 216) throw new Exception("Wrong map input.");
                PcgLayoutPreparation.Apply(data, settings);
                MapPcgTool.Generate();
                var root = GameObject.Find(PcgMapGenerator.RootName);
                if (!root) throw new Exception("Map menu did not generate its root.");
                var transforms = root.GetComponentsInChildren<Transform>(true);
                foreach (int id in expected)
                    if (transforms.Count(t => t.name.StartsWith("[Town" + id + "] ", StringComparison.Ordinal)) != 1)
                        throw new Exception("Missing or duplicate generated town " + id);
                var meshes = root.GetComponentsInChildren<MeshFilter>(true);
                if (meshes.Length == 0 || meshes.Any(m => !m.sharedMesh)) throw new Exception("Generated map has missing meshes.");
                if (root.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.sharedMaterials.Any(m => !m)))
                    throw new Exception("Generated map has missing materials.");
                File.WriteAllText(Path.Combine(output, "passed.txt"),
                    "304x216 map generated through MapPcgTool.Generate in a clean checkout. Towns 9445, 12941 and 18974 each instantiated once. " +
                    meshes.Length + " mesh filters; no missing mesh/material references. No gameplay, performance or new long-world claim.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                File.WriteAllText(Path.Combine(output, "failure.txt"), e.ToString());
                EditorApplication.Exit(1);
            }
        }
    }
}
