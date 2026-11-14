using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static partial class TerraceTownReview
    {
        public const string Root = "Assets/Art/TerraceTown9445";
        public const string ScenePath = "Assets/Scenes/SandboxMap.unity";
        public const string SettingsPath = "Assets/Settings/PcgSettings/PcgSettings.asset";
        // Command line output is explicit because the test project lives outside the repository.
        public static string ReviewOutput
        {
            get { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-terraceOutput"); return i >= 0 ? a[i + 1] : Path.GetFullPath(Path.Combine(Application.dataPath, "../../../美术/坡地城镇-v02")); }
        }
        static Transform MapRoot() => Object.FindObjectsOfType<Transform>().Single(t => t.name == "[PCG]");
        public static void Survey()
        {
            Directory.CreateDirectory(ReviewOutput);
            EditorSceneManager.OpenScene(ScenePath);
            var root = MapRoot();
            Capture(root, new Vector3(37.239f, 16, 46.5f), 19, "01-site-before.png", 20);
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/RiverbendTown/RiverbendTown.prefab"));
            var lines = source.GetComponentsInChildren<MeshRenderer>().Select(r => r.name + " | center " + r.bounds.center.ToString("F3") + " | size " + r.bounds.size.ToString("F3"));
            File.WriteAllLines(Path.Combine(ReviewOutput, "module-survey.txt"), lines);
            Object.DestroyImmediate(source);
            Debug.Log("TERRACE_SURVEY_DONE");
        }
        public static void Capture(Transform map, Vector3 localTarget, float size, string filename, float yaw = 20)
        {
            Directory.CreateDirectory(ReviewOutput);
            var go = new GameObject("Temporary settlement review camera"); var camera = go.AddComponent<Camera>();
            camera.scene = map.gameObject.scene;
            camera.orthographic = true; camera.orthographicSize = size; camera.nearClipPlane = .1f; camera.farClipPlane = 1200;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.18f, .22f, .26f);
            var point = map.TransformPoint(localTarget);
            camera.transform.position = point + Quaternion.Euler(0, yaw, 0) * new Vector3(16, 27, -22).normalized * (size * 3 + 50);
            camera.transform.LookAt(point);
            var rt = new RenderTexture(1600, 1100, 24); rt.Create(); var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
                var texture = new Texture2D(1600, 1100, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, 1600, 1100), 0, 0); texture.Apply();
                File.WriteAllBytes(Path.Combine(ReviewOutput, filename), texture.EncodeToPNG()); Object.DestroyImmediate(texture);
            }
            finally { camera.targetTexture = null; RenderTexture.active = previous; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go); }
        }
    }
}
