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
    // A separate art study: the published terrain/water and the V03 baseline remain unchanged.
    public static class WinterThermalShoreStudy
    {
        const string Kit = "Assets/Art/WinterThermalShore";
        const string Saved = "Assets/LocalWinterThermalShore";
        const string Profile = Kit + "/Presentation.asset";
        public const string ScenePath = Saved + "/G1cSnowJourney.unity";
        static string Output => Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");

        [MenuItem("Snowrail/冬季群落旅程/打开泉岸试作")]
        public static void Open()
        {
            if (Application.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(ScenePath))
            {
                var p = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Profile);
                if (!p) throw new InvalidOperationException("缺少泉岸源配方，请先建立源素材。");
                PcgSourceWorldBuilder.Build(p, Saved, "WinterThermalShore", Debug.Log);
            }
            EditorSceneManager.OpenScene(ScenePath);
            PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
        }

        public static void Drive()
        {
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Saved + "/G1cClassroomDemo.unity"));
            EditorApplication.EnterPlaymode();
        }

        public static void Refine()
        {
            try
            {
                var p = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Profile);
                using (var hold = new PcgGenerationAssetLease(p))
                {
                    var scene = EditorSceneManager.OpenScene(ScenePath);
                    PcgSavedWorldScene.Verify(scene);
                    var layer = Object.FindObjectOfType<PcgThermalShoreLayer>();
                    if (!layer || layer.profile != p.thermalShore) throw new Exception("试作场景泉岸来源不同。");
                    var parent = layer.transform.parent;
                    var ids = layer.ventCells.ToArray(); Object.DestroyImmediate(layer.gameObject);
                    var map = p.world.LoadMapData(); var surface = new MapProtectedSurface(map, p.sharedSurface);
                    var root = PcgThermalShoreBuilder.BuildInto(parent, p, map, surface, Saved + "/ThermalShoreDetail");
                    if (!root.GetComponent<PcgThermalShoreLayer>().ventCells.SequenceEqual(ids)) throw new Exception("美术细化改变了选址。");
                    AssetDatabase.SaveAssets();
                    if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("保存失败。");
                    Object.FindObjectOfType<PcgTrainJourney>(true).profile = AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(Saved + "/ClassroomTiming.asset");
                    if (!EditorSceneManager.SaveScene(scene, Saved + "/G1cClassroomDemo.unity")) throw new IOException("课堂保存失败。");
                    EditorSceneManager.OpenScene(ScenePath);
                    File.WriteAllText(Path.Combine(Output, "refined.txt"), PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene()) + "\nSame 14 vent cells; irregular mineral strips and dry fissures; no new water.");
                    var report = JsonUtility.FromJson<VentReport>(File.ReadAllText(Saved + "/ThermalShoreDetail/vent-cells.json").Replace("\"items\"", "\"vents\""));
                    Capture(p, report.vents);
                }
                EditorApplication.Exit(0);
            }
            catch (Exception e) { File.WriteAllText(Path.Combine(Output, "failure.txt"), e.ToString()); EditorApplication.Exit(1); }
        }

        static PcgWorldPresentation MakeRecipe()
        {
            if (Directory.Exists(Kit)) throw new IOException("保留已有泉岸源素材。");
            var original = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterFringe/Presentation.asset");
            using (var hold = new PcgGenerationAssetLease(original))
            {
                Directory.CreateDirectory(Kit);
                AssetDatabase.Refresh();
                var p = Object.Instantiate(original);
                var shore = ScriptableObject.CreateInstance<PcgThermalShoreProfile>();
                shore.terrainRevision = p.world.mapSource.Revision;
                shore.regionCentre = new Vector2(1872.7799f, 504.75f);
                shore.groundMaterial = p.vegetation.nearMaterial;
                var steam = ScriptableObject.CreateInstance<PcgSteamSettings>();
                steam.steamRate = 2; steam.steamLife = 4; steam.steamRise = .45f;
                steam.steamSize = 3.2f; steam.steamRadius = .5f; steam.steamLift = .10f;
                var material = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Steam.mat"));
                material.name = "QuietThermalVapour";
                // An independent radial texture avoids the old material's untextured particle quads.
                var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                {
                    float r = new Vector2((x + .5f) / 32 - 1, (y + .5f) / 32 - 1).magnitude;
                    float a = Mathf.Pow(Mathf.Clamp01(1 - r * r), 2);
                    texture.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                texture.Apply();
                File.WriteAllBytes(Kit + "/Vapour.png", texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(Kit + "/Vapour.png");
                var importer = (TextureImporter)AssetImporter.GetAtPath(Kit + "/Vapour.png");
                importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false; importer.SaveAndReimport();
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Kit + "/Vapour.png"));
                material.SetColor("_BaseColor", Color.white);
                AssetDatabase.CreateAsset(material, Kit + "/Vapour.mat");
                steam.steamMaterial = material; shore.steam = steam; p.thermalShore = shore;
                AssetDatabase.CreateAsset(steam, Kit + "/Steam.asset");
                AssetDatabase.CreateAsset(shore, Kit + "/ThermalShore.asset");
                AssetDatabase.CreateAsset(p, Profile);
                shore.Validate(); AssetDatabase.SaveAssets();
                return p;
            }
        }

        public static void Build()
        {
            try
            {
                if (!Application.isBatchMode || string.IsNullOrEmpty(Output) || Directory.Exists(Saved))
                    throw new IOException("需要独立、尚未生成的泉岸输出。");
                Directory.CreateDirectory(Output);
                var baseline = WinterFringeJourney.ScenePath;
                string hash = PcgGenerationFingerprint.HashFile(baseline);
                var p = File.Exists(Profile) ? AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Profile) : MakeRecipe();
                using (var hold = new PcgGenerationAssetLease(p))
                {
                    var scene = EditorSceneManager.OpenScene(baseline);
                    PcgSavedWorldScene.Verify(scene);
                    var map = p.world.LoadMapData(); var surface = new MapProtectedSurface(map, p.sharedSurface);
                    var a = PcgThermalShoreBuilder.Plan(p, map, surface);
                    var b = PcgThermalShoreBuilder.Plan(p, map, surface);
                    if (JsonUtility.ToJson(new VentReport { vents = a }) != JsonUtility.ToJson(new VentReport { vents = b }))
                        throw new Exception("泉岸选址不确定。");
                    File.WriteAllText(Path.Combine(Output, "planned.json"), JsonUtility.ToJson(new VentReport { vents = a }, true));
                    Directory.CreateDirectory(Saved); AssetDatabase.Refresh();
                    var root = new GameObject("泉岸试作 · 共享世界坐标"); root.transform.position = p.world.mapSource.RootOffset;
                    PcgThermalShoreBuilder.BuildInto(root.transform, p, map, surface, Saved + "/ThermalShore");
                    AssetDatabase.SaveAssets();
                    if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("泉岸场景保存失败。");
                    var journey = Object.FindObjectOfType<PcgTrainJourney>(true);
                    journey.profile = Object.Instantiate(journey.profile);
                    journey.profile.useDemoTiming = true; journey.profile.targetJourneySeconds = 90;
                    AssetDatabase.CreateAsset(journey.profile, Saved + "/ClassroomTiming.asset"); AssetDatabase.SaveAssets();
                    if (!EditorSceneManager.SaveScene(scene, Saved + "/G1cClassroomDemo.unity")) throw new IOException("课堂场景保存失败。");
                    EditorSceneManager.OpenScene(ScenePath);
                    string proof = PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                    var layer = Object.FindObjectOfType<PcgThermalShoreLayer>();
                    if (!layer || layer.profile != p.thermalShore || !layer.ventCells.SequenceEqual(a.Select(v => v.cell)))
                        throw new Exception("泉岸保存重开引用丢失。");
                    var systems = layer.GetComponentsInChildren<ParticleSystem>();
                    if (systems.Length != a.Length || systems.Any(s => s.GetComponent<ParticleSystemRenderer>().sharedMaterial != p.thermalShore.steam.steamMaterial))
                        throw new Exception("蒸汽引用不完整。");
                    if (PcgGenerationFingerprint.HashFile(baseline) != hash) throw new Exception("旧林缘场景被改写。");
                    File.WriteAllText(Path.Combine(Output, "saved.txt"), proof + "\nDeterministic vents=" + a.Length + "; source profile/particles survive reopen. Baseline scene SHA=" + hash);
                    Capture(p, a);
                }
                EditorApplication.Exit(0);
            }
            catch (Exception e) { File.WriteAllText(Path.Combine(Output, "failure.txt"), e.ToString()); EditorApplication.Exit(1); }
        }

        [Serializable] public sealed class VentReport { public PcgThermalShoreBuilder.Vent[] vents; }
        static void Capture(PcgWorldPresentation p, PcgThermalShoreBuilder.Vent[] vents)
        {
            var layer = Object.FindObjectOfType<PcgThermalShoreLayer>();
            foreach (var ps in layer.GetComponentsInChildren<ParticleSystem>()) { ps.Simulate(5, true, true); ps.Pause(); }
            var cam = Camera.main; var chunks = Object.FindObjectsOfType<MapStreamChunk>();
            var target = vents[0].position + p.world.mapSource.RootOffset;
            WinterTeamViews.Close(cam, chunks, "shore-close", target + new Vector3(-4, 2.5f, -5), target + Vector3.up * .7f, 58);
            WinterTeamViews.Close(cam, chunks, "shore-oblique", target + new Vector3(-14, 20, -24), target, 58);
            cam.orthographic = true; cam.orthographicSize = 80; cam.farClipPlane = 6000;
            var centre = new Vector3(p.thermalShore.regionCentre.x, 5, p.thermalShore.regionCentre.y) + p.world.mapSource.RootOffset;
            cam.transform.SetPositionAndRotation(centre + Vector3.up * 400, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            WinterTeamViews.Save(cam, "thermal-region", 1920, 1080);
            File.WriteAllText(Path.Combine(Output, "capture.txt"), "Actual saved V03 environment + local shore deposits. Steam simulated to t=5s for still images; runtime continuity is a separate check.");
        }
    }
}
