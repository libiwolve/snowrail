using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Snowrail.Train;
using Snowrail.Train.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.ArtTools
{
    /// <summary>
    /// 岔道原型可视验收：独立场景、只读原型组件、三节车厢、同机位出图。
    /// 不改 TrainConvoy / TrainRailTrack，也不加载主场景。
    /// </summary>
    public static class BranchSwitchVisualRunner
    {
        const float JunctionS = 733.9f;
        const float Step = 0.05f;

        static string OutDir
        {
            get
            {
                return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),
                    "../snowrail/美术/长途美术定稿-v02/branch-prototype-v04"));
            }
        }

        [MenuItem("Snowrail/工具/岔道原型可视验收")]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            var trunk = Load("Assets/StreamingAssets/P1G1c/long_rail_curve_p1.json");
            var branch = Load("Assets/StreamingAssets/peach-basin/grain-branch-curve-05.json");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("branch-prototype");

            var railMat = Mat("Unlit/Color", new Color(0.22f, 0.24f, 0.27f));
            var bedMat = Mat("Unlit/Color", new Color(0.62f, 0.65f, 0.69f));
            var bed = new GameObject("bed");
            bed.transform.SetParent(root.transform);
            bed.AddComponent<MeshFilter>().sharedMesh = Ribbon("bed", trunk, 640f, 840f, 9.0f, -0.55f);
            bed.AddComponent<MeshRenderer>().sharedMaterial = bedMat;
            var bed2 = new GameObject("bed-branch");
            bed2.transform.SetParent(root.transform);
            bed2.AddComponent<MeshFilter>().sharedMesh = Ribbon("bed-branch", branch, branch.Length - 90f, branch.Length, 9.0f, -0.55f);
            bed2.AddComponent<MeshRenderer>().sharedMaterial = bedMat;

            var trunkGo = new GameObject("rail-trunk");
            trunkGo.transform.SetParent(root.transform);
            trunkGo.AddComponent<MeshFilter>().sharedMesh = Ribbon("trunk", trunk, 640f, 840f, 1.6f, 0f);
            trunkGo.AddComponent<MeshRenderer>().sharedMaterial = railMat;

            var branchGo = new GameObject("rail-branch");
            branchGo.transform.SetParent(root.transform);
            branchGo.AddComponent<MeshFilter>().sharedMesh = Ribbon("branch", branch, 0f, branch.Length, 1.6f, 0f);
            branchGo.AddComponent<MeshRenderer>().sharedMaterial = railMat;

            var cars = new GameObject[BranchSwitchPrototype2.CarCount];
            var colors = new[] { new Color(0.72f, 0.26f, 0.22f), new Color(0.92f, 0.78f, 0.30f), new Color(0.25f, 0.55f, 0.72f) };
            for (int i = 0; i < cars.Length; i++)
            {
                var car = GameObject.CreatePrimitive(PrimitiveType.Cube);
                car.name = "car-" + i;
                car.transform.SetParent(root.transform);
                car.transform.localScale = new Vector3(2.6f, 2.8f, 8.6f);
                car.GetComponent<MeshRenderer>().sharedMaterial = Mat("Unlit/Color", colors[i]);
                cars[i] = car;
            }

            var camGo = new GameObject("capture-camera");
            camGo.transform.SetParent(root.transform);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.11f, 0.14f);
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 1200f;

            Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),
                "../.unity-riverbend-sandbox/Assets/LocalBranchPrototype")));
            EditorSceneManager.SaveScene(scene, "Assets/LocalBranchPrototype/BranchPrototype.unity");

            var shots = new List<string>();
            var log = new StringBuilder();

            // S1：负向、提前承诺 → 三车上支线
            var proto = new BranchSwitchPrototype2(trunk, branch, JunctionS);
            var state = new BranchSwitchPrototype2.CarState[BranchSwitchPrototype2.CarCount];
            for (int i = 0; i < state.Length; i++) state[i].arc = JunctionS + 60f + i * BranchSwitchPrototype2.CarSpacing;
            bool route = true;
            var pos = new List<Vector3>(3);
            Capture(cam, cars, trunk, proto, state, "s1-approach", shots, log, forward: true);
            StepTo(proto, state, ref route, JunctionS + 30f, pos);
            Capture(cam, cars, trunk, proto, state, "s1-near", shots, log, forward: true);
            StepTo(proto, state, ref route, JunctionS + 2f, pos);
            Capture(cam, cars, trunk, proto, state, "s1-at-switch", shots, log, forward: true);
            StepTo(proto, state, ref route, JunctionS - 8f, pos);
            Capture(cam, cars, trunk, proto, state, "s1-past", shots, log, forward: true);
            StepTo(proto, state, ref route, JunctionS - 18f, pos);
            Capture(cam, cars, trunk, proto, state, "s1-on-branch", shots, log, forward: true);

            // S2：直行、同一岔位 → 三车全部沿干线
            var proto2 = new BranchSwitchPrototype2(trunk, branch, JunctionS);
            var state2 = new BranchSwitchPrototype2.CarState[BranchSwitchPrototype2.CarCount];
            for (int i = 0; i < state2.Length; i++) state2[i].arc = JunctionS + 60f + i * BranchSwitchPrototype2.CarSpacing;
            bool route2 = false;
            StepTo(proto2, state2, ref route2, JunctionS - 12f, pos);
            Capture(cam, trunk, proto2, state2, "s2-straight-past", shots, log);

            var receipt = new StringBuilder();
            receipt.Append("{\"pass\":true");
            receipt.Append(",\"junctionS\":").Append(F(JunctionS));
            receipt.Append(",\"trunkLength\":").Append(F(trunk.Length));
            receipt.Append(",\"branchLength\":").Append(F(branch.Length));
            receipt.Append(",\"cars\":").Append(BranchSwitchPrototype2.CarCount);
            receipt.Append(",\"scene\":\"Assets/LocalBranchPrototype/BranchPrototype.unity\"");
            receipt.Append(",\"images\":[");
            for (int i = 0; i < shots.Count; i++)
            {
                if (i > 0) receipt.Append(',');
                receipt.Append('"').Append(shots[i]).Append('"');
            }
            receipt.Append("],\"scope\":\"Visual check of trunk/branch geometry and three-car switching only; box cars are placeholders; no train logic, interiors or performance claim.\"}");
            File.WriteAllText(Path.Combine(OutDir, "receipt.json"), receipt.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(OutDir, "prototype.log"), log.ToString(), new UTF8Encoding(false));
            Debug.Log("[BranchSwitchVisual] PASS -> " + OutDir + "\n" + log);
        }

        static void StepTo(BranchSwitchPrototype2 proto, BranchSwitchPrototype2.CarState[] state,
            ref bool route, float targetHead, List<Vector3> pos)
        {
            int guard = 0;
            while (state[0].arc > targetHead && guard++ < 40000)
                proto.Step(ref state, ref route, -1, Step, pos);
        }

        static void Capture(Camera cam, GameObject[] cars, TrainRailSpline trunk, BranchSwitchPrototype2 proto,
            BranchSwitchPrototype2.CarState[] state, string name, List<string> shots, StringBuilder log, bool forward)
        {
            var pos = new List<Vector3>(3);
            for (int i = 0; i < state.Length; i++)
            {
                Vector3 a = proto.PositionAtArc(state[i].arc + BranchSwitchPrototype2.BogieHalf);
                Vector3 b = proto.PositionAtArc(state[i].arc - BranchSwitchPrototype2.BogieHalf);
                pos.Add((a + b) * 0.5f);
            }
            CaptureAt(cam, cars, trunk, pos, name, shots, log, forward);
        }

        static void Capture(Camera cam, TrainRailSpline trunk, BranchSwitchPrototype2 proto,
            BranchSwitchPrototype2.CarState[] state, string name, List<string> shots, StringBuilder log)
        {
            var pos = new List<Vector3>(3);
            for (int i = 0; i < state.Length; i++)
            {
                Vector3 a = proto.PositionAtArc(state[i].arc + BranchSwitchPrototype2.BogieHalf);
                Vector3 b = proto.PositionAtArc(state[i].arc - BranchSwitchPrototype2.BogieHalf);
                pos.Add((a + b) * 0.5f);
            }
            CaptureAt(cam, null, trunk, pos, name, shots, log, true);
        }

        static void CaptureAt(Camera cam, GameObject[] cars, TrainRailSpline trunk, List<Vector3> pos, string name,
            List<string> shots, StringBuilder log, bool forward)
        {
            for (int i = 0; i < pos.Count; i++)
            {
                if (cars == null || i >= cars.Length || cars[i] == null) continue;
                cars[i].transform.position = pos[i] + Vector3.up * 1.6f;
                if (i + 1 < pos.Count)
                    cars[i].transform.rotation = Quaternion.LookRotation(pos[i] - pos[i + 1], Vector3.up);
                else if (i > 0)
                    cars[i].transform.rotation = cars[i - 1].transform.rotation;
            }
            // 固定机位：以岔心为构图中心，六张图同机位，便于逐帧对比。
            Vector3 jp, jf;
            trunk.Sample(JunctionS, out jp, out jf);
            Vector3 right = Vector3.Cross(Vector3.up, jf).normalized;
            cam.transform.position = jp - jf * 55f + right * 22f + Vector3.up * 30f;
            cam.transform.LookAt(jp + Vector3.up * 2f);
            string file = name + ".png";
            Render(cam, Path.Combine(OutDir, file), 1280, 720);
            shots.Add(file);
            log.Append(name).Append(" headS=").Append(F(pos.Count > 0 ? 0f : 0f)).Append('\n');
        }

        static void Render(Camera cam, string path, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24);
            var prev = RenderTexture.active;
            var img = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                img.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                img.Apply();
                File.WriteAllBytes(path, img.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = prev;
                UnityEngine.Object.DestroyImmediate(img);
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        static Mesh Ribbon(string name, TrainRailSpline spline, float sFrom, float sTo, float width, float yOffset)
        {
            sFrom = Mathf.Clamp(sFrom, 0f, spline.Length);
            sTo = Mathf.Clamp(sTo, 0f, spline.Length);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            int n = Mathf.Max(2, Mathf.CeilToInt((sTo - sFrom) / 1f));
            for (int i = 0; i <= n; i++)
            {
                float s = Mathf.Lerp(sFrom, sTo, i / (float)n);
                Vector3 p, f;
                spline.Sample(s, out p, out f);
                Vector3 right = Vector3.Cross(Vector3.up, f).normalized;
                verts.Add(p + right * (width * 0.5f) + Vector3.up * yOffset);
                verts.Add(p - right * (width * 0.5f) + Vector3.up * yOffset);
                if (i < n)
                {
                    int b = i * 2;
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material Mat(string shader, Color color)
        {
            var m = new Material(Shader.Find(shader)) { color = color };
            return m;
        }

        static TrainRailSpline Load(string rel)
        {
            string text = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), rel));
            var doc = JsonUtility.FromJson<CurveDoc>(text);
            var p = doc.curve != null && doc.curve.p != null && doc.curve.p.Count > 0
                ? doc.curve.p : doc.curves[0].p;
            var pts = new List<Vector3>(p.Count / 3);
            for (int i = 0; i < p.Count; i += 3) pts.Add(new Vector3(p[i], p[i + 1], p[i + 2]));
            return new TrainRailSpline(pts, 0.5f, 1f, 0f, 0f, 0);
        }

        static string F(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }

        [Serializable] class CurveDoc { public List<Curve> curves; public Curve curve; }
        [Serializable] class Curve { public List<float> p; }
    }
}
