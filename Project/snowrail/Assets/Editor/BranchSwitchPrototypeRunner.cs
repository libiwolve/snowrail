using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Snowrail.Train;
using Snowrail.Train.Prototype;

namespace Snowrail.ArtTools
{
    /// <summary>
    /// 批量入口：在"独立原型"里跑选岔状态机，不加载任何场景、不碰 TrainConvoy / TrainRailTrack。
    /// 产出 receipt.json 到 snowrail/美术/长途美术定稿-v02/branch-prototype-v01/。
    /// 用法：
    ///   Unity.exe -batchmode -projectPath .unity-riverbend-sandbox \
    ///     -executeMethod Snowrail.ArtTools.BranchSwitchPrototypeRunner.Run -quit -logFile log.txt
    /// </summary>
    public static class BranchSwitchPrototypeRunner
    {
        const string TrunkRel = "P1G1c/long_rail_curve_p1.json";
        const string BranchRel = "peach-basin/grain-branch-curve-03.json";
        const float BranchAtS = 733.90f;
        const float Step = 0.25f;

        public static void Run()
        {
            var sb = new StringBuilder();
            bool pass = true;
            try
            {
                string proj = Directory.GetParent(Application.dataPath).FullName;
                string streaming = Path.Combine(Application.dataPath, "StreamingAssets");

                string branchSrc = Path.Combine(proj,
                    "../snowrail/美术/长途美术定稿-v02/peach-basin-v01/grain-branch-curve-03.json");
                string branchDstDir = Path.Combine(streaming, "peach-basin");
                string branchDst = Path.Combine(branchDstDir, "grain-branch-curve-03.json");
                if (!File.Exists(branchDst))
                {
                    Directory.CreateDirectory(branchDstDir);
                    File.Copy(branchSrc, branchDst);
                }

                var trunkP = ReadPoints(Path.Combine(streaming, TrunkRel));
                var branchP = ReadPoints(branchDst);
                sb.AppendLine(string.Format("trunk points {0}, branch points {1}", trunkP.Count, branchP.Count));

                var trunk = new TrainRailSpline(trunkP, 0.5f, 1f, 0f, 0f, 0);
                var branch = new TrainRailSpline(branchP, 0.5f, 1f, 0f, 0f, 0);
                sb.AppendLine(string.Format("trunk length {0:F2}, branch length {1:F2}", trunk.Length, branch.Length));

                var proto = new BranchSwitchPrototype(trunk, branch, BranchAtS, 3, 4.2f, 1.55f);
                sb.AppendLine(string.Format("branchAtS {0:F2}, commitPoint {1:F2}, release {2:F2}",
                    proto.BranchAtS, proto.CommitPointS, proto.ReleaseM));

                // S1 直行：推到岔前 40 m，三节车都该在干线上
                proto.Advance(BranchAtS - 40f);
                bool s1 = true;
                for (int i = 0; i < proto.Cars; i++) s1 &= !proto.CarOnBranch(i);
                sb.AppendLine(Mark("S1 straight approach", s1));
                pass &= s1;

                // S2 承诺点前改线：应被接受
                string why;
                bool s2 = proto.TrySetRoute(BranchSwitchPrototype.Route.Branch, out why);
                sb.AppendLine(Mark("S2 request branch at commit-10m", s2) + " reason=" + why);
                pass &= s2;

                // S3 岔区内改回直行：应被拒绝
                proto.Advance(42f);   // head = branchAtS + 2
                bool rejected = !proto.TrySetRoute(BranchSwitchPrototype.Route.Straight, out why);
                sb.AppendLine(Mark("S3 reroute inside switch rejected", rejected) + " reason=" + why);
                pass &= rejected;

                // S4 三车连续跨边：车头已在支线，后车按各自弧长逐个切换
                var trace = new List<string>();
                bool monotone = true;
                Vector3 prevHead = Vector3.zero;
                bool first = true;
                int switched = 0;
                for (int k = 0; k < 240; k++)
                {
                    var p = proto.CarPosition(0, out var f);
                    if (!first)
                    {
                        float d = Vector3.Distance(p, prevHead);
                        if (d > Step * 3f) monotone = false;
                    }
                    prevHead = p; first = false;
                    for (int i = 0; i < proto.Cars; i++)
                        if (proto.CarOnBranch(i)) switched = Mathf.Max(switched, i + 1);
                    proto.Advance(Step);
                }
                sb.AppendLine(Mark("S4 head on branch after switch", proto.CarOnBranch(0)));
                sb.AppendLine(Mark("S4 no position jump > 3*step", monotone));
                sb.AppendLine(Mark("S4 all three cars crossed", switched == 3) + " switched=" + switched);
                trace.AddRange(proto.Dump());
                pass &= proto.CarOnBranch(0) && monotone && switched == 3;

                // S5 尾部出清后解锁
                proto.Advance(40f);
                bool s5 = !proto.IsLocked;
                sb.AppendLine(Mark("S5 lock released after tail clear", s5) + " headS=" + proto.HeadS.ToString("F2"));
                pass &= s5;

                // S6 直行分支对照：新建实例，不选支线，车头应始终在干线
                var p2 = new BranchSwitchPrototype(trunk, branch, BranchAtS, 3, 4.2f, 1.55f);
                p2.Advance(BranchAtS + 60f);
                bool s6 = !p2.CarOnBranch(0);
                sb.AppendLine(Mark("S6 straight run stays on trunk", s6));
                pass &= s6;

                sb.AppendLine("TRACE");
                foreach (var row in trace) sb.AppendLine("  " + row);

                WriteReceipt(pass, sb.ToString(), trunk, branch, proto);
                Debug.Log("[branch-prototype] " + (pass ? "PASS" : "FAIL"));
                EditorApplication.Exit(pass ? 0 : 1);
            }
            catch (Exception e)
            {
                sb.AppendLine("EXCEPTION " + e);
                WriteReceipt(false, sb.ToString(), null, null, null);
                Debug.LogException(e);
                EditorApplication.Exit(2);
            }
        }

        static string Mark(string name, bool ok)
        {
            return string.Format("{0} {1}", ok ? "PASS" : "FAIL", name);
        }

        static List<Vector3> ReadPoints(string path)
        {
            string text = File.ReadAllText(path);
            int i = text.IndexOf("\"p\"", StringComparison.Ordinal);
            if (i < 0) throw new InvalidDataException("no \"p\" in " + path);
            int lb = text.IndexOf('[', i);
            int rb = text.IndexOf(']', lb);
            string[] parts = text.Substring(lb + 1, rb - lb - 1).Split(',');
            var pts = new List<Vector3>(parts.Length / 3);
            for (int k = 0; k + 2 < parts.Length; k += 3)
            {
                float x = float.Parse(parts[k].Trim(), CultureInfo.InvariantCulture);
                float y = float.Parse(parts[k + 1].Trim(), CultureInfo.InvariantCulture);
                float z = float.Parse(parts[k + 2].Trim(), CultureInfo.InvariantCulture);
                pts.Add(new Vector3(x, y, z));
            }
            return pts;
        }

        static void WriteReceipt(bool pass, string log, TrainRailSpline trunk, TrainRailSpline branch, BranchSwitchPrototype proto)
        {
            string proj = Directory.GetParent(Application.dataPath).FullName;
            string outDir = Path.GetFullPath(Path.Combine(proj,
                "../snowrail/美术/长途美术定稿-v02/branch-prototype-v02"));
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "prototype.log"), log, new UTF8Encoding(false));

            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"id\": \"branch-prototype-v02\",\n");
            sb.Append("  \"status\": \"Proposed\",\n");
            sb.Append(string.Format(CultureInfo.InvariantCulture, "  \"pass\": {0},\n", pass ? "true" : "false"));
            sb.Append(string.Format(CultureInfo.InvariantCulture, "  \"trunkLength\": {0:F2},\n", trunk != null ? trunk.Length : 0f));
            sb.Append(string.Format(CultureInfo.InvariantCulture, "  \"branchLength\": {0:F2},\n", branch != null ? branch.Length : 0f));
            sb.Append(string.Format(CultureInfo.InvariantCulture, "  \"branchAtS\": {0:F2},\n", proto != null ? proto.BranchAtS : 0f));
            sb.Append(string.Format(CultureInfo.InvariantCulture, "  \"releaseM\": {0:F2},\n", proto != null ? proto.ReleaseM : 0f));
            sb.Append("  \"scenarios\": [\"S1 straight approach\",\"S2 commit before switch\",\"S3 reroute inside switch rejected\",\"S4 three cars cross without jump\",\"S5 lock released after tail clear\",\"S6 straight run stays on trunk\"],\n");
            sb.Append("  \"scope\": \"Route/switch state machine and car placement only; no scene, no TrainConvoy/TrainRailTrack change, no rendering claim.\"\n");
            sb.Append("}\n");
            File.WriteAllText(Path.Combine(outDir, "receipt.json"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
