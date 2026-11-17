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
    public static class WinterBirchJourney
    {
        const string Kit = "Assets/Art/WinterBirch", Saved = "Assets/LocalWinterBirch", Profile = Kit + "/Presentation.asset";
        public const string ScenePath = Saved + "/G1cSnowJourney.unity";
        static string Output => Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [MenuItem("Snowrail/冬季群落旅程/打开细枝白桦版")]
        public static void Open()
        {
            if (Application.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(ScenePath))
            {
                var p = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Profile);
                if (!p) throw new InvalidOperationException("需先建立细枝白桦源素材。");
                PcgSourceWorldBuilder.Build(p, Saved, "WinterBirch", Debug.Log);
            }
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(ScenePath));
        }
        public static void Drive()
        {
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Saved + "/G1cClassroomDemo.unity"));
            EditorApplication.EnterPlaymode();
        }
        public static void RestoreViewAndDrive()
        {
            // The first study capture changed the editor camera before saving. Restore the
            // baseline opening view, leaving the runtime follow component and train untouched.
            EditorSceneManager.OpenScene(WinterThermalShoreStudy.ScenePath);
            var baseline = new CameraState(Camera.main);
            foreach (var path in new[] { ScenePath, Saved + "/G1cClassroomDemo.unity" })
            {
                var scene = EditorSceneManager.OpenScene(path); baseline.Restore(Camera.main);
                foreach (var ps in Object.FindObjectOfType<PcgThermalShoreLayer>().GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Opening view save failed");
                PcgSavedWorldScene.Verify(scene);
            }
            File.WriteAllText(Path.Combine(Output, "opening-view.txt"), "Normal and classroom editor cameras restored to the baseline shore scene. Runtime camera and train components unchanged.");
            Drive();
        }
        static PcgWorldPresentation MakeRecipe()
        {
            if (Directory.Exists(Kit)) throw new IOException("保留已有白桦源素材。");
            var old = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterThermalShore/Presentation.asset");
            using (var hold = new PcgGenerationAssetLease(old))
            {
                Directory.CreateDirectory(Kit); AssetDatabase.Refresh();
                var p = Object.Instantiate(old); var f = Object.Instantiate(p.vegetation); p.vegetation = f;
                var palette = Object.Instantiate(f.palette); palette.templates = (PcgBiomeTreeTemplate[])palette.templates.Clone(); f.palette = palette;
                AssetDatabase.CreateAsset(p, Profile); AssetDatabase.CreateAsset(f, Kit + "/Forest.asset"); AssetDatabase.CreateAsset(palette, Kit + "/TemplateInputs.asset");
                var prefabs = new GameObject[3];
                for (int v = 0; v < 3; v++)
                {
                    var mesh = WinterBirchTwigs.Build(v, f.templateSnow);
                    // Keep the previous conservative footprint; no silent enlargement into tracks or vents.
                    var original = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/WinterJourneySource/Trees/WhiteBirch" + v + ".asset");
                    var bounds = original.bounds; var vertices = mesh.vertices; var now = mesh.bounds;
                    float ratio = Mathf.Min(1, Mathf.Min((bounds.extents.x - Mathf.Abs(bounds.center.x)) / (now.extents.x + Mathf.Abs(now.center.x)),
                        (bounds.extents.z - Mathf.Abs(bounds.center.z)) / (now.extents.z + Mathf.Abs(now.center.z))));
                    for (int i = 0; i < vertices.Length; i++) { vertices[i].x *= ratio; vertices[i].z *= ratio; }
                    mesh.vertices = vertices; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                    if (mesh.vertices.Any(x => x.x < bounds.min.x - .001f || x.x > bounds.max.x + .001f || x.z < bounds.min.z - .001f || x.z > bounds.max.z + .001f))
                        throw new Exception("Birch exceeded old crown envelope");
                    AssetDatabase.CreateAsset(mesh, Kit + "/Birch" + v + ".asset");
                    var go = new GameObject("FineBirch" + v); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = f.nearMaterial;
                    prefabs[v] = PrefabUtility.SaveAsPrefabAsset(go, Kit + "/Birch" + v + ".prefab"); Object.DestroyImmediate(go);
                }
                int changed = 0;
                for (int i = 0; i < palette.templates.Length; i++)
                {
                    var t = palette.templates[i]; if (!t.prefabs.Any(a => a.name.StartsWith("WhiteBirch", StringComparison.Ordinal))) continue;
                    t = Object.Instantiate(t); t.prefabs = (GameObject[])t.prefabs.Clone();
                    for (int v = 0; v < 3; v++) if (t.prefabs[v].name.StartsWith("WhiteBirch", StringComparison.Ordinal)) { t.prefabs[v] = prefabs[v]; changed++; }
                    t.Validate(); AssetDatabase.CreateAsset(t, Kit + "/Biome" + t.biome + ".asset"); palette.templates[i] = t;
                }
                if (changed == 0) throw new Exception("No birch templates replaced");
                EditorUtility.SetDirty(palette); AssetDatabase.SaveAssets();
                using (var retained = new PcgGenerationAssetLease(p)) PcgBiomeTemplateBaker.Rebuild(p, Kit + "/Baked");
                File.WriteAllText(Path.Combine(Output, "source.txt"), "Three actual birch Prefabs; " + changed + " template slots replaced. Old conservative XZ bounds retained. Near and far baked from same Prefabs.");
                return p;
            }
        }
        public static void Build()
        {
            try
            {
                if (!Application.isBatchMode || string.IsNullOrEmpty(Output) || Directory.Exists(Saved)) throw new IOException("需要独立新场景输出。");
                var baseline = WinterThermalShoreStudy.ScenePath; string hash = PcgGenerationFingerprint.HashFile(baseline);
                var p = File.Exists(Profile) ? AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Profile) : MakeRecipe();
                using (var hold = new PcgGenerationAssetLease(p))
                {
                    var scene = EditorSceneManager.OpenScene(baseline); PcgSavedWorldScene.Verify(scene);
                    Capture(p, "before");
                    Directory.CreateDirectory(Saved); AssetDatabase.Refresh();
                    var map = p.world.LoadMapData(); var surface = new MapProtectedSurface(map, p.sharedSurface); var rail = p.world.LoadFinalRail(map);
                    var original = Object.FindObjectsOfType<MapStreamController>(true).Single(s => s.chunks.Any(c => c.forestInstances));
                    var gen = PcgWorldForest.BuildInto(null, map, p, Saved + "/Forest", "WinterBirch/Forest", surface, p.groundForestOverviewMaterial);
                    foreach (var c in original.chunks) Object.DestroyImmediate(c.gameObject);
                    foreach (var c in gen.chunks) c.transform.SetParent(original.transform, false);
                    original.chunks = gen.chunks; original.detail.patches = gen.detail.patches; Object.DestroyImmediate(gen.gameObject);
                    var lm = Object.FindObjectOfType<PcgLandmarkLayer>(); var places = PcgLandmarkPlacement.Plan(map, p, lm.profile, rail);
                    foreach (var place in places)
                    {
                        var go = lm.transform.Find(place.id); if (!go) throw new Exception("Missing landmark " + place.id);
                        go.localPosition = place.position; go.localRotation = Quaternion.Euler(0, place.yaw, 0); PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                    }
                    var layer = Object.FindObjectOfType<PcgThermalShoreLayer>(); var parent = layer.transform.parent; Object.DestroyImmediate(layer.gameObject);
                    PcgThermalShoreBuilder.BuildInto(parent, p, map, surface, Saved + "/ThermalShore");
                    var eng = Object.FindObjectOfType<PcgRailEngineeringLayer>();
                    var crossings = eng.GetComponentsInChildren<MeshFilter>().Where(m => m.name.StartsWith("Crossing", StringComparison.Ordinal)).Select(m => m.sharedMesh).ToArray();
                    if (crossings.Length != 10) throw new Exception("Crossing count changed"); PcgBridgePreview.VerifyForestClearance(map, p, crossings);
                    AssetDatabase.SaveAssets();
                    if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Normal scene save failed");
                    var j = Object.FindObjectOfType<PcgTrainJourney>(true); j.profile = Object.Instantiate(j.profile);
                    j.profile.useDemoTiming = true; j.profile.targetJourneySeconds = 90; AssetDatabase.CreateAsset(j.profile, Saved + "/ClassroomTiming.asset"); AssetDatabase.SaveAssets();
                    if (!EditorSceneManager.SaveScene(scene, Saved + "/G1cClassroomDemo.unity")) throw new IOException("Demo save failed");
                    int trees = original.chunks.Sum(c => c.overview.GetComponent<MeshFilter>().sharedMesh.vertexCount / 4);
                    string proof = PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(ScenePath));
                    if (PcgGenerationFingerprint.HashFile(baseline) != hash) throw new Exception("Old shore scene changed");
                    File.WriteAllText(Path.Combine(Output, "saved.txt"), proof + "\nTrees=" + trees + "; three landmarks, 10 crossings, thermal selection recomputed. Old shore scene unchanged: " + hash);
                    Capture(p, "after");
                }
                EditorApplication.Exit(0);
            }
            catch (Exception e) { File.WriteAllText(Path.Combine(Output, "failure.txt"), e.ToString()); EditorApplication.Exit(1); }
        }
        static void Capture(PcgWorldPresentation p, string prefix)
        {
            var systems = Object.FindObjectOfType<PcgThermalShoreLayer>().GetComponentsInChildren<ParticleSystem>();
            var cam = Camera.main; var state = new CameraState(cam);
            try
            {
                foreach (var ps in systems) { ps.Simulate(5, true, true); ps.Pause(); }
                var chunks = Object.FindObjectsOfType<MapStreamChunk>();
                var target = new Vector3(1913.0502f, 5.25106f, 505.5f) + p.world.mapSource.RootOffset;
                WinterTeamViews.Close(cam, chunks, prefix + "-shore", target + new Vector3(-4, 2.5f, -5), target + Vector3.up * .7f, 58);
                WinterTeamViews.Close(cam, chunks, prefix + "-oblique", target + new Vector3(-14, 20, -24), target, 58);
            }
            finally { state.Restore(cam); foreach (var ps in systems) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        }
        readonly struct CameraState
        {
            readonly Vector3 position; readonly Quaternion rotation; readonly bool orthographic;
            readonly float size, fov, aspect, near, far;
            public CameraState(Camera c)
            {
                position = c.transform.position; rotation = c.transform.rotation; orthographic = c.orthographic;
                size = c.orthographicSize; fov = c.fieldOfView; aspect = c.aspect; near = c.nearClipPlane; far = c.farClipPlane;
            }
            public void Restore(Camera c)
            {
                c.transform.SetPositionAndRotation(position, rotation); c.orthographic = orthographic;
                c.orthographicSize = size; c.fieldOfView = fov; c.aspect = aspect; c.nearClipPlane = near; c.farClipPlane = far;
            }
        }
    }
}
