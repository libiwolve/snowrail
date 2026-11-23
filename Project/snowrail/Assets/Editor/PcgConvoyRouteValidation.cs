using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Diagnostic full-route sweep using actual convoy poses and Unity body collision queries.</summary>
    public static class PcgConvoyRouteValidation
    {
        [Serializable] sealed class Report
        {
            public string sourceSHA256, pathId, scope;
            public int samples, pairChecks, collisionSamples, collisionPairs, points, tangentValues;
            public float length, storedLength, headStart, headEnd, sweepStep = .025f;
            public float maximumPenetration, worstHead, maximumAngularSpeed;
            public int worstCarA = -1, worstCarB = -1;
            public bool positiveControl, separatedControl;
        }

        public static void Run()
        {
            const string output = "Library/P1ConvoyRouteEvidence";
            Directory.CreateDirectory(output);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Run in the independent validation project.");
                var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "-curveAuditInput");
                if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Supply a frozen -curveAuditInput.");
                byte[] bytes = File.ReadAllBytes(args[index + 1]);
                var source = JsonUtility.FromJson<RailCurveFile>(System.Text.Encoding.UTF8.GetString(bytes));
                if (source.curves == null || source.curves.Length != 1) throw new InvalidOperationException("This P1 diagnostic expects one explicit route.");
                var curve = source.curves[0];
                if (curve.p == null || curve.p.Length < 6 || curve.p.Length % 3 != 0) throw new InvalidDataException("Malformed final point array.");
                var points = new Vector3[curve.p.Length / 3];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = new Vector3(curve.p[i*3], curve.p[i*3+1] + source.railTopOffset, curve.p[i*3+2]);
                    if (!Finite(points[i].x) || !Finite(points[i].y) || !Finite(points[i].z)) throw new InvalidDataException("Nonfinite geometry.");
                }
                var spline = new TrainRailSpline(points, curve.step, 1, 0, 0, 0);
                if (!spline.IsUsable || spline.Count != points.Length) throw new InvalidOperationException("Diagnostic spline changed the input samples.");
                var config = AssetDatabase.LoadAssetAtPath<TrainCarSet>(PcgP1WorldAssets.Folder + "/P1TrainCars.asset");
                if (!config || config.carCount < 2) throw new InvalidOperationException("Missing actual P1 train configuration.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var root = new GameObject("Full-route actual convoy diagnostic");
                var convoy = root.AddComponent<TrainConvoy>(); convoy.enabled = false;
                convoy.bogieHalf = config.bogieHalf; convoy.followSlope = true;
                var place = typeof(TrainConvoy).GetMethod("PlaceCar", BindingFlags.NonPublic | BindingFlags.Instance);
                if (place == null) throw new InvalidOperationException("Actual placement method changed.");
                var bodies = new BoxCollider[config.carCount];
                var previous = new Quaternion[config.carCount];
                for (int i = 0; i < bodies.Length; i++)
                {
                    var car = new GameObject("Car " + i); car.transform.SetParent(root.transform, false);
                    bodies[i] = car.AddComponent<BoxCollider>();
                    bodies[i].size = new Vector3(config.width, config.height, config.length);
                    bodies[i].center = Vector3.up * (config.floorClearance + config.height*.5f);
                }
                var report = new Report { pathId = curve.pathId, length = spline.Length, storedLength = curve.length,
                    points = points.Length, tangentValues = curve.t == null ? 0 : curve.t.Length,
                    headStart = (config.carCount-1)*config.carSpacing + config.bogieHalf,
                    headEnd = spline.Length-config.bogieHalf,
                    scope = "Actual TrainConvoy.PlaceCar and active Unity BoxColliders; frozen diagnostic only. Does not accept provenance, stations, terrain, wheels or rendered real-time travel." };
                using (var sha = SHA256.Create()) report.sourceSHA256 = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                // Prove these exact collider/query settings detect overlap and reject separation.
                Physics.SyncTransforms();
                report.positiveControl = Penetration(bodies[0], bodies[1], out float controlDepth) && controlDepth > .01f;
                bodies[1].transform.position = Vector3.right * (config.width + 1);
                Physics.SyncTransforms(); report.separatedControl = !Penetration(bodies[0], bodies[1], out _);
                if (!report.positiveControl || !report.separatedControl) throw new InvalidOperationException("Collision query controls failed.");
                if (report.headEnd <= report.headStart) throw new InvalidOperationException("Route is shorter than the configured convoy.");
                int steps = Mathf.CeilToInt((report.headEnd-report.headStart)/report.sweepStep);
                var invoke = new object[3]; invoke[1] = spline;
                float previousHead = report.headStart;
                var hits = new System.Text.StringBuilder("headS,carA,carB,penetration\n");
                for (int sample = 0; sample <= steps; sample++)
                {
                    // Integer steps avoid accumulated float drift over 100k poses.
                    float head = Mathf.Min(report.headEnd, report.headStart + sample*report.sweepStep);
                    for (int car = 0; car < bodies.Length; car++)
                    {
                        invoke[0] = bodies[car].transform; invoke[2] = head-car*config.carSpacing; place.Invoke(convoy, invoke);
                        var rotation = bodies[car].transform.rotation;
                        if (sample > 0 && head > previousHead)
                            report.maximumAngularSpeed = Mathf.Max(report.maximumAngularSpeed, Quaternion.Angle(previous[car], rotation)*8/(head-previousHead));
                        previous[car] = rotation;
                    }
                    Physics.SyncTransforms(); bool collided = false;
                    for (int a = 0; a < bodies.Length; a++) for (int b = a+1; b < bodies.Length; b++)
                    {
                        report.pairChecks++;
                        if (!Penetration(bodies[a], bodies[b], out float depth) || depth <= .001f) continue;
                        collided = true; report.collisionPairs++;
                        hits.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0:F6},{1},{2},{3:F6}\n", head, a, b, depth);
                        if (depth > report.maximumPenetration)
                        { report.maximumPenetration = depth; report.worstHead = head; report.worstCarA = a; report.worstCarB = b; }
                    }
                    if (collided) report.collisionSamples++;
                    report.samples++; previousHead = head;
                }
                File.WriteAllText(output+"/report.json", JsonUtility.ToJson(report, true));
                File.WriteAllText(output+"/collisions.csv", hits.ToString());
                string status = report.collisionPairs == 0 ? "PASS GEOMETRY DIAGNOSTIC" : "FAIL ROUTE: actual Unity body overlaps";
                File.WriteAllText(output+"/verified.txt", status+"\n"+report.scope+"\n"+JsonUtility.ToJson(report,true));
                UnityEngine.Object.DestroyImmediate(root);
                EditorApplication.Exit(report.collisionPairs == 0 ? 0 : 2);
            }
            catch (Exception error) { File.WriteAllText(output+"/verified.txt", "AUDIT ERROR\n"+error); EditorApplication.Exit(1); }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Penetration(BoxCollider a, BoxCollider b, out float depth) => Physics.ComputePenetration(
            a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out depth);
    }
}
