using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Calls the actual car placement method on frozen diagnostic samples; never accepts a world input.</summary>
    public static class PcgConvoyGeometryAudit
    {
        public static void Run()
        {
            const string folder = "Library/P1ConvoyEvidence";
            Directory.CreateDirectory(folder);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Run in the independent validation project.");
                var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "-curveAuditInput");
                if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Supply the frozen -curveAuditInput diagnostic file.");
                float head = Number(args, "-curveAuditHead", 2529.85f);
                int first = (int)Number(args, "-curveAuditCar", 1);
                if (first < 0 || first > 3) throw new ArgumentException("Audit car must be 0 through 3.");
                byte[] bytes = File.ReadAllBytes(args[index + 1]);
                var file = JsonUtility.FromJson<RailCurveFile>(System.Text.Encoding.UTF8.GetString(bytes));
                var curve = file.curves[0]; var points = new Vector3[curve.p.Length / 3];
                for (int i = 0; i < points.Length; i++) points[i] = new Vector3(curve.p[i * 3], curve.p[i * 3 + 1] + RailCurveContract.RailTopOffset, curve.p[i * 3 + 2]);
                var spline = new TrainRailSpline(points, curve.step, 1, 0, 0, 0);
                if (spline.Points.Length != points.Length) throw new Exception("Diagnostic spline changed the input samples");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var convoy = new GameObject("Actual TrainConvoy placement diagnostic").AddComponent<TrainConvoy>();
                var place = typeof(TrainConvoy).GetMethod("PlaceCar", BindingFlags.NonPublic | BindingFlags.Instance);
                if (place == null) throw new Exception("TrainConvoy car placement entry changed; update the diagnostic");
                var bodies = new BoxCollider[5]; var cars = new Transform[5];
                for (int i = 0; i < cars.Length; i++)
                {
                    cars[i] = new GameObject("Car " + i).transform;
                    var body = GameObject.CreatePrimitive(PrimitiveType.Cube); body.name = "Body"; body.transform.SetParent(cars[i], false);
                    body.transform.localScale = new Vector3(1.05f, 1.4f, 3.6f); body.transform.localPosition = Vector3.up * .88f;
                    bodies[i] = body.GetComponent<BoxCollider>();
                    var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    material.SetColor("_BaseColor", i == first || i == first + 1 ? new Color(.75f, .22f, .15f) : new Color(.35f, .46f, .55f));
                    body.GetComponent<Renderer>().sharedMaterial = material;
                }
                for (int i = 0; i < cars.Length; i++) place.Invoke(convoy, new object[] { cars[i], spline, head - i * 4.2f });
                Physics.SyncTransforms();
                bool overlap = Physics.ComputePenetration(bodies[first], bodies[first].transform.position, bodies[first].transform.rotation,
                    bodies[first + 1], bodies[first + 1].transform.position, bodies[first + 1].transform.rotation, out var direction, out float depth);
                var camera = new GameObject("Audit Camera").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 10;
                camera.backgroundColor = new Color(.76f, .8f, .82f); camera.clearFlags = CameraClearFlags.SolidColor;
                var center = (cars[first].position + cars[first + 1].position) * .5f;
                camera.transform.position = center + new Vector3(0, 30, -20); camera.transform.LookAt(center);
                var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(40, -25, 0);
                RenderSettings.ambientLight = Color.gray;
                var line = new GameObject("Frozen curve samples").AddComponent<LineRenderer>(); line.useWorldSpace = true; line.positionCount = 241;
                line.startWidth = line.endWidth = .12f;
                var rail = new Material(Shader.Find("Universal Render Pipeline/Unlit")); rail.SetColor("_BaseColor", new Color(.2f, .2f, .2f)); line.sharedMaterial = rail;
                for (int i = 0; i < line.positionCount; i++) line.SetPosition(i, spline.PositionAt(head - 30 + i * .25f));
                Capture(camera, folder + "/overlap.png");
                string hash; using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                string status = overlap ? "FAIL ROUTE: Unity reproduced adjacent body overlap." : "NO OVERLAP AT SELECTED POINT: not a whole-route acceptance.";
                File.WriteAllText(folder + "/verified.txt", $"{status}\nUsing actual TrainConvoy.PlaceCar and Physics.ComputePenetration.\nInputSHA256={hash}\nHeadS={head}\nCars={first},{first + 1}\nPenetrationMeters={depth:F6}\nUnitySplineLength={spline.Length:F6}\nDiagnostic only: unsigned curve read explicitly, not admitted to formal world.\n");
                EditorApplication.Exit(0); // Diagnostic ran successfully; route itself is explicitly FAIL.
            }
            catch (Exception error) { File.WriteAllText(folder + "/verified.txt", "AUDIT ERROR\n" + error); EditorApplication.Exit(1); }
        }

        static float Number(string[] args, string flag, float fallback)
        {
            int index = Array.IndexOf(args, flag);
            if (index < 0) return fallback;
            if (index + 1 >= args.Length || !float.TryParse(args[index + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                || float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentException("Invalid " + flag);
            return value;
        }

        static void Capture(Camera camera, string path)
        {
            var target = RenderTexture.GetTemporary(1280, 720, 24); var active = RenderTexture.active;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply(); File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally { camera.targetTexture = null; RenderTexture.active = active; RenderTexture.ReleaseTemporary(target); UnityEngine.Object.DestroyImmediate(image); }
        }
    }
}
