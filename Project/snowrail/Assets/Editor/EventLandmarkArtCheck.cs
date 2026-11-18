// Independent event-landmark import check. Does not open/save a shared scene or change event logic.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class EventLandmarkArtCheck
    {
        [Serializable] public class MaterialSpec
        {
            public string name;
            public float[] color;
            public float metallic;
            public float roughness;
            public string texture;
            public float[] emissionColor;
        }
        [Serializable] public class ModelSpec
        {
            public string name;
            public float width;
            public float height;
            public float depth;
            public float maxWidth;
            public float maxDepth;
        }
        [Serializable] public class AssetSpec
        {
            public MaterialSpec[] materials;
            public ModelSpec[] models;
        }
        [Serializable] public class ModelResult
        {
            public string name;
            public bool passed;
            public string error;
            public Vector3 size;
            public Vector3 min;
            public Vector3 max;
            public int rendererCount;
            public int missingMaterialSlots;
            public string prefab;
        }
        [Serializable] public class Report
        {
            public bool passed;
            public bool sharedSceneSaved;
            public bool eventLogicChanged;
            public List<ModelResult> models = new List<ModelResult>();
        }

        private const string Root = "Assets/Art/EventLandmarks";
        private static float ToSrgb(float value)
        {
            return value <= .0031308f ? value * 12.92f : 1.055f * Mathf.Pow(value, 1f / 2.4f) - .055f;
        }
        private static Color ColorFromGltf(float[] values)
        {
            if (values == null || values.Length < 3) return Color.white;
            return new Color(ToSrgb(values[0]), ToSrgb(values[1]), ToSrgb(values[2]), values.Length > 3 ? values[3] : 1f);
        }

        public static void Run()
        {
            var report = new Report { sharedSceneSaved = false, eventLogicChanged = false };
            try
            {
                string jsonPath = Path.Combine(Application.dataPath, "Art/EventLandmarks/unity-assets.json");
                var spec = JsonUtility.FromJson<AssetSpec>(File.ReadAllText(jsonPath));
                if (spec == null || spec.models == null || spec.models.Length != 6)
                    throw new Exception("Expected exactly six event-landmark definitions");
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new Exception("URP Lit shader is unavailable");
                var materials = new Dictionary<string, Material>();
                foreach (var item in spec.materials)
                {
                    string safeName = item.name.Replace('/', '／');
                    string path = Root + "/Materials/" + safeName + ".mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null)
                    {
                        mat = new Material(shader);
                        AssetDatabase.CreateAsset(mat, path);
                    }
                    mat.name = item.name;
                    mat.shader = shader;
                    mat.SetColor("_BaseColor", ColorFromGltf(item.color));
                    mat.SetColor("_Color", ColorFromGltf(item.color));
                    mat.SetFloat("_Metallic", item.metallic);
                    mat.SetFloat("_Smoothness", 1f - item.roughness);
                    if (!string.IsNullOrEmpty(item.texture))
                    {
                        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + item.texture);
                        if (texture == null) throw new Exception("Missing texture: " + item.texture);
                        mat.SetTexture("_BaseMap", texture);
                        mat.SetTexture("_MainTex", texture);
                    }
                    if (item.emissionColor != null && item.emissionColor.Length >= 3 &&
                        (item.emissionColor[0] + item.emissionColor[1] + item.emissionColor[2]) > .001f)
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", ColorFromGltf(item.emissionColor) * 1.7f);
                    }
                    else
                    {
                        mat.DisableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", Color.black);
                    }
                    EditorUtility.SetDirty(mat);
                    materials[item.name] = mat;
                }
                AssetDatabase.SaveAssets();

                foreach (var model in spec.models)
                {
                    string path = Root + "/Models/" + model.name + ".fbx";
                    var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (importer == null) throw new Exception("FBX importer missing: " + path);
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    importer.materialLocation = ModelImporterMaterialLocation.External;
                    importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
                    foreach (var pair in materials)
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.importAnimation = false;
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }

                foreach (var model in spec.models)
                {
                    var result = new ModelResult { name = model.name, prefab = Root + "/Prefabs/" + model.name + ".prefab" };
                    report.models.Add(result);
                    GameObject instance = null;
                    try
                    {
                        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/" + model.name + ".fbx");
                        if (asset == null) throw new Exception("Imported model is null");
                        instance = PrefabUtility.InstantiatePrefab(asset) as GameObject;
                        instance.name = "Poi_" + model.name;
                        instance.transform.position = Vector3.zero;
                        var renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
                        result.rendererCount = renderers.Length;
                        if (renderers.Length == 0) throw new Exception("No MeshRenderer");
                        bool hasBounds = false;
                        Bounds bounds = new Bounds();
                        foreach (var renderer in renderers)
                        {
                            if (renderer.sharedMaterials.Length == 0) throw new Exception("Empty material array: " + renderer.name);
                            foreach (var mat in renderer.sharedMaterials)
                            {
                                if (mat == null) result.missingMaterialSlots++;
                                else if (!materials.ContainsKey(mat.name)) throw new Exception("Unmapped material: " + mat.name);
                            }
                            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                            else bounds.Encapsulate(renderer.bounds);
                        }
                        result.size = bounds.size;
                        result.min = bounds.min;
                        result.max = bounds.max;
                        if (result.missingMaterialSlots != 0) throw new Exception("Null material slots: " + result.missingMaterialSlots);
                        if (Mathf.Abs(bounds.size.x - model.width) > .012f ||
                            Mathf.Abs(bounds.size.y - model.height) > .012f ||
                            Mathf.Abs(bounds.size.z - model.depth) > .012f)
                            throw new Exception("Axis/scale mismatch: " + bounds.size.ToString("F4"));
                        if (bounds.size.x > model.maxWidth + .005f || bounds.size.z > model.maxDepth + .005f)
                            throw new Exception("Exceeds reserved normal-node footprint");
                        if (bounds.min.y < -.07f || bounds.min.y > -.03f)
                            throw new Exception("Ground/base mismatch, min.y=" + bounds.min.y.ToString("F4"));
                        PrefabUtility.SaveAsPrefabAsset(instance, result.prefab);
                        result.passed = true;
                    }
                    catch (Exception exc)
                    {
                        result.error = exc.Message;
                        Debug.LogError("[地标资源] " + model.name + ": " + exc);
                    }
                    finally
                    {
                        if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
                    }
                }
            }
            catch (Exception exc)
            {
                Debug.LogError("[地标资源] " + exc);
            }
            report.passed = report.models.Count == 6;
            foreach (var item in report.models) report.passed &= item.passed;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            string directory = Environment.GetEnvironmentVariable("SNOWRAIL_VALIDATION_OUT");
            if (string.IsNullOrEmpty(directory))
                directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../landmark_validation"));
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "unity-import-report.json"), JsonUtility.ToJson(report, true));
            Debug.Log("[地标资源] " + (report.passed ? "PASS" : "FAIL") + "，六类独立 prefab；未保存共享场景，未修改事件逻辑。");
            EditorApplication.Exit(report.passed ? 0 : 2);
        }
    }
}
