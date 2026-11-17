using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Snowrail.Train.Verification;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.ArtTools
{
    /// <summary>
    /// 粮运支线三车运行验收：在**世界场景副本**里放三节车，按冻结 curve-10 / graph-04 推进，
    /// 出四张图并写回执。只读：不改场景、不改 TrainConvoy / TrainRailTrack、不保存任何资产。
    /// </summary>
    public static class GrainBranchRunRunner
    {
        const string ScenePath = "Assets/LocalWinterGrainRailV02/GrainBranchExterior.unity";
        const float JunctionS = 733.9f;
        const float Step = 0.05f;
        const float PlatformOffsetM = 12f;

        static string OutDir
        {
            get
            {
                return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),
                    "../snowrail/美术/长途美术定稿-v02/grain-branch-run-v01"));
            }
        }

        [MenuItem("Snowrail/工具/粮运支线三车运行")]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);

            if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), ScenePath)))
            {
                Debug.LogError("[GrainBranchRun] 场景不存在：" + ScenePath);
                EditorApplication.Exit(3);
                return;
            }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var cfg = new GrainBranchRunProbe.Config
            {
                trunkPath = "Assets/StreamingAssets/P1G1c/long_rail_curve_p1.json",
                branchPath = "../snowrail/美术/长途美术定稿-v02/peach-basin-v01/grain-branch-curve-10.json",
                junctionS = JunctionS,
                step = Step,
                platformOffsetM = PlatformOffsetM
            };
            string curveFile = Path.Combine(Directory.GetCurrentDirectory(), cfg.branchPath);
            string curveHash = Sha256(curveFile);
            const string Expected = "67AF0744890C0311E5EF77BDAE944B2A4DCE9512FCCCCC1524C39498CEB25C27";
            if (!string.Equals(curveHash, Expected, StringComparison.OrdinalIgnoreCase))
                Debug.LogError("[GrainBranchRun] curve 指纹不符：实测 " + curveHash + " / 期望 " + Expected);
            var res = GrainBranchRunProbe.Run(cfg);

            var root = new GameObject("grain-branch-run-cars");
            var cars = new GameObject[3];
            var colors = new[] { new Color(0.72f, 0.26f, 0.22f), new Color(0.92f, 0.78f, 0.30f), new Color(0.25f, 0.55f, 0.72f) };
            for (int i = 0; i < cars.Length; i++)
            {
                var car = GameObject.CreatePrimitive(PrimitiveType.Cube);
                car.name = "run-car-" + i;
                car.transform.SetParent(root.transform);
                car.transform.localScale = new Vector3(2.6f, 2.8f, 8.6f);
                car.GetComponent<MeshRenderer>().sharedMaterial =
                    new Material(Shader.Find("Unlit/Color")) { color = colors[i] };
                cars[i] = car;
            }

            var camGo = new GameObject("run-camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 2000f;

            var shots = new List<string>();
            Capture(cam, cars, res.branch.checkpoints, "branch-approach", "approach", shots);
            Capture(cam, cars, res.branch.checkpoints, "branch-at-switch", "at-switch", shots);
            Capture(cam, cars, res.branch.checkpoints, "branch-on-branch", "on-branch", shots);
            Capture(cam, cars, res.stop.checkpoints, "branch-stop", "stop", shots);

            var sb = new StringBuilder();
            sb.Append('{');
            sb.Append("\"scene\":\"").Append(ScenePath).Append("\",");
            sb.Append("\"curveSha256\":\"").Append(curveHash.ToUpperInvariant()).Append("\",");
            sb.Append("\"trunkLength\":").Append(F(res.trunkLength)).Append(',');
            sb.Append("\"branchLength\":").Append(F(res.branchLength)).Append(',');
            sb.Append("\"junctionS\":").Append(F(res.junctionS)).Append(',');
            sb.Append("\"cars\":3,\"carSpacing\":").Append(F(4.2f)).Append(',');
            sb.Append("\"stepM\":").Append(F(Step)).Append(',');
            sb.Append("\"platformOffsetM\":").Append(F(PlatformOffsetM)).Append(',');
            sb.Append("\"cases\":{");
            AppendCase(sb, "straight", res.straight);
            sb.Append(',');
            AppendCase(sb, "branch", res.branch);
            sb.Append(',');
            AppendCase(sb, "stop", res.stop);
            sb.Append("},");
            sb.Append("\"images\":[");
            for (int i = 0; i < shots.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(shots[i]).Append('"');
            }
            sb.Append("],");
            sb.Append("\"scope\":\"Three-car deterministic run along frozen curve-10 in the world scene copy; cars are box placeholders; no TrainConvoy/TrainRailTrack change, no scene save, no performance claim.\"");
            sb.Append('}');
            File.WriteAllText(Path.Combine(OutDir, "run-receipt.json"), sb.ToString(), new UTF8Encoding(false));
            Debug.Log("[GrainBranchRun] done -> " + OutDir + "\n" + sb);
        }

        static void AppendCase(StringBuilder sb, string key, GrainBranchRunProbe.CaseResult c)
        {
            sb.Append('"').Append(key).Append("\":{");
            sb.Append("\"pass\":").Append(c.pass ? "true" : "false").Append(',');
            sb.Append("\"maxStepJumpM\":").Append(F(c.maxStepJumpM)).Append(',');
            sb.Append("\"minCarGapM\":").Append(F(c.minCarGapM)).Append(',');
            sb.Append("\"lockAtS\":").Append(F(c.lockAtS)).Append(',');
            sb.Append("\"unlockAtS\":").Append(F(c.unlockAtS)).Append(',');
            sb.Append("\"historyPreserved\":").Append(c.historyPreserved ? "true" : "false").Append(',');
            sb.Append("\"stopErrorM\":").Append(F(c.stopErrorM));
            sb.Append('}');
        }

        static void Capture(Camera cam, GameObject[] cars, List<KeyValuePair<string, List<Vector3>>> cps,
            string file, string key, List<string> shots)
        {
            List<Vector3> pos = null;
            for (int i = 0; i < cps.Count; i++) if (cps[i].Key == key) { pos = cps[i].Value; break; }
            if (pos == null)
            {
                Debug.LogWarning("[GrainBranchRun] 缺检查点：" + key);
                return;
            }
            for (int i = 0; i < cars.Length && i < pos.Count; i++)
            {
                cars[i].transform.position = pos[i] + Vector3.up * 1.6f;
                if (i + 1 < pos.Count)
                    cars[i].transform.rotation = Quaternion.LookRotation(pos[i + 1] - pos[i], Vector3.up);
                else if (i > 0)
                    cars[i].transform.rotation = cars[i - 1].transform.rotation;
            }
            Vector3 head = pos[0];
            Vector3 dir = pos.Count > 1 ? (pos[0] - pos[1]).normalized : Vector3.forward;
            cam.transform.position = head - dir * 26f + Vector3.up * 12f + Vector3.Cross(Vector3.up, dir) * 8f;
            cam.transform.LookAt(head + Vector3.up * 1.5f);
            string path = Path.Combine(OutDir, file + ".png");
            Render(cam, path, 1600, 900);
            shots.Add(file + ".png");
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

        static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                var hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("X2"));
                return sb.ToString();
            }
        }

        static string F(float v) { return float.IsNaN(v) ? "null" : v.ToString("R", CultureInfo.InvariantCulture); }
    }
}
