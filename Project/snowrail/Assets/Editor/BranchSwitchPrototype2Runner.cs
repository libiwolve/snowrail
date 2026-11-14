using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Snowrail.Train;
using Snowrail.Train.Prototype;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools
{
    /// <summary>岔道原型 v2 无场景验收：三车、前转向架过岔、0.05 m 连续步进。</summary>
    public static class BranchSwitchPrototype2Runner
    {
        const float JunctionS = 733.9f;
        const float Step = 0.05f;

        static string OutDir
        {
            get
            {
                return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),
                    "../snowrail/美术/长途美术定稿-v02/branch-prototype-v03"));
            }
        }

        [MenuItem("Snowrail/工具/岔道原型 v2 验收")]
        public static void Run()
        {
            var trunk = Load("Assets/StreamingAssets/P1G1c/long_rail_curve_p1.json");
            var branch = Load("Assets/StreamingAssets/peach-basin/grain-branch-curve-05.json");
            var log = new StringBuilder();
            float j1, j2, j3;
            bool s1 = Scenario(trunk, branch, JunctionS + 60f, true, -1, 70f, "S1_branch", true, out j1, log);
            bool s2 = Scenario(trunk, branch, JunctionS + 12f, true, -1, 40f, "S2_lateReject", false, out j2, log);
            bool s3 = Scenario(trunk, branch, 680f, true, +1, 120f, "S3_eastboundReject", false, out j3, log);
            float lockAt, unlockAt; bool s4, s5;
            LockFlow(trunk, branch, out s4, out s5, out lockAt, out unlockAt, log);
            bool s6; float unlockB;
            LockFlowBranch(trunk, branch, out s6, out unlockB, log);

            bool all = s1 && s2 && s3 && s4 && s5 && s6;
            var r = new StringBuilder();
            r.Append("{\"pass\":").Append(all ? "true" : "false");
            r.Append(",\"junctionS\":").Append(F(JunctionS));
            r.Append(",\"trunkLength\":").Append(F(trunk.Length));
            r.Append(",\"branchLength\":").Append(F(branch.Length));
            r.Append(",\"step\":").Append(F(Step));
            r.Append(",\"cars\":").Append(BranchSwitchPrototype2.CarCount);
            r.Append(",\"bogieHalf\":").Append(F(BranchSwitchPrototype2.BogieHalf));
            r.Append(",\"scenarios\":[");
            r.Append("{\"id\":\"S1_branch\",\"pass\":").Append(s1 ? "true" : "false").Append(",\"maxStepJump\":").Append(F(j1)).Append('}');
            r.Append(",{\"id\":\"S2_lateReject\",\"pass\":").Append(s2 ? "true" : "false").Append(",\"maxStepJump\":").Append(F(j2)).Append('}');
            r.Append(",{\"id\":\"S3_eastboundReject\",\"pass\":").Append(s3 ? "true" : "false").Append(",\"maxStepJump\":").Append(F(j3)).Append('}');
            r.Append(",{\"id\":\"S4_lockReject\",\"pass\":").Append(s4 ? "true" : "false").Append(",\"lockAtS\":").Append(F(lockAt)).Append('}');
            r.Append(",{\"id\":\"S5_unlockRequestNoRewrite\",\"pass\":").Append(s5 ? "true" : "false").Append(",\"unlockAtS\":").Append(F(unlockAt)).Append('}');
            r.Append(",{\"id\":\"S6_branchThenStraight\",\"pass\":").Append(s6 ? "true" : "false").Append(",\"unlockAtS\":").Append(F(unlockB)).Append('}');
            r.Append("]}");

            Directory.CreateDirectory(OutDir);
            File.WriteAllText(Path.Combine(OutDir, "receipt.json"), r.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(OutDir, "prototype.log"), log.ToString(), new UTF8Encoding(false));
            Debug.Log("[BranchSwitch2] " + (all ? "PASS" : "FAIL") + " -> " + OutDir + "\n" + log);
        }

        static bool Scenario(TrainRailSpline trunk, TrainRailSpline branch, float headS, bool request, int dir,
            float distance, string tag, bool expectBranch, out float maxJump, StringBuilder log)
        {
            var proto = new BranchSwitchPrototype2(trunk, branch, JunctionS);
            var cars = new BranchSwitchPrototype2.CarState[BranchSwitchPrototype2.CarCount];
            for (int i = 0; i < cars.Length; i++)
                cars[i].arc = headS - dir * i * BranchSwitchPrototype2.CarSpacing;
            bool route = request;
            var prev = new Vector3[cars.Length];
            for (int i = 0; i < cars.Length; i++) prev[i] = trunk.PositionAt(trunk.Clamp(cars[i].arc));
            var cur = new List<Vector3>(cars.Length);
            maxJump = 0f;
            float travelled = 0f;
            while (travelled < distance)
            {
                proto.Step(ref cars, ref route, dir, Step, cur);
                for (int i = 0; i < cars.Length; i++)
                {
                    maxJump = Mathf.Max(maxJump, Vector3.Distance(prev[i], cur[i]));
                    prev[i] = cur[i];
                }
                travelled += Step;
            }
            bool allBranch = true, noneBranch = true;
            for (int i = 0; i < cars.Length; i++) { allBranch &= cars[i].onBranch; noneBranch &= !cars[i].onBranch; }
            bool ok = maxJump < Step * 4f;
            ok &= expectBranch ? allBranch : noneBranch;
            log.Append(tag).Append(" dir=").Append(dir).Append(" branch=")
               .Append(cars[0].onBranch).Append('/').Append(cars[1].onBranch).Append('/').Append(cars[2].onBranch)
               .Append(" latched=").Append(proto.Latched)
               .Append(" maxStep=").Append(F(maxJump)).Append(" ok=").Append(ok).Append('\n');
            return ok;
        }

        static void LockFlow(TrainRailSpline trunk, TrainRailSpline branch, out bool lockOk, out bool unlockOk,
            out float lockAt, out float unlockAt, StringBuilder log)
        {
            var proto = new BranchSwitchPrototype2(trunk, branch, JunctionS);
            var cars = new BranchSwitchPrototype2.CarState[BranchSwitchPrototype2.CarCount];
            float headS = JunctionS + 60f;
            for (int i = 0; i < cars.Length; i++) cars[i].arc = headS + i * BranchSwitchPrototype2.CarSpacing;
            bool route = false;
            var cur = new List<Vector3>(cars.Length);
            lockOk = false; unlockOk = false; lockAt = 0f; unlockAt = 0f;
            var snap = new Vector3[cars.Length];
            float guard = 0f;
            while (guard < 300f)
            {
                proto.Step(ref cars, ref route, -1, Step, cur);
                guard += Step;

                if (!lockOk && proto.Locked(cars[0].arc, -1))
                {
                    lockAt = cars[0].arc;
                    bool accepted = proto.Step(ref cars, ref route, -1, 0f, cur);
                    lockOk = !accepted;
                    log.Append("S4 lock at ").Append(F(lockAt)).Append(" requestAccepted=").Append(accepted).Append('\n');
                    continue;
                }
                if (lockOk && !unlockOk && !proto.Locked(cars[0].arc, -1) && cars[0].arc < JunctionS - 2f)
                {
                    unlockAt = cars[0].arc;
                    for (int i = 0; i < cars.Length; i++) snap[i] = cur[i];
                    route = true;
                    bool accepted = proto.Step(ref cars, ref route, -1, 0f, cur);
                    bool same = true;
                    for (int i = 0; i < cars.Length; i++) same &= Vector3.Distance(snap[i], cur[i]) < 1e-4f;
                    unlockOk = accepted && same;
                    log.Append("S5 unlock at ").Append(F(unlockAt)).Append(" requestAccepted=").Append(accepted)
                       .Append(" historyUnchanged=").Append(same).Append('\n');
                    break;
                }
            }
        }

        /// <summary>已锁存支线、整列过岔出清后再请求直行：接受，但已过岔的车不回头。</summary>
        static void LockFlowBranch(TrainRailSpline trunk, TrainRailSpline branch, out bool ok, out float unlockAt,
            StringBuilder log)
        {
            var proto = new BranchSwitchPrototype2(trunk, branch, JunctionS);
            var cars = new BranchSwitchPrototype2.CarState[BranchSwitchPrototype2.CarCount];
            float headS = JunctionS + 60f;
            for (int i = 0; i < cars.Length; i++) cars[i].arc = headS + i * BranchSwitchPrototype2.CarSpacing;
            bool route = true;
            var cur = new List<Vector3>(cars.Length);
            var snap = new Vector3[cars.Length];
            ok = false; unlockAt = 0f;
            float guard = 0f;
            while (guard < 300f)
            {
                proto.Step(ref cars, ref route, -1, Step, cur);
                guard += Step;
                if (!proto.Locked(cars[0].arc, -1) && cars[0].arc < JunctionS - 2f)
                {
                    unlockAt = cars[0].arc;
                    for (int i = 0; i < cars.Length; i++) snap[i] = cur[i];
                    bool allBranch = true;
                    for (int i = 0; i < cars.Length; i++) allBranch &= cars[i].onBranch;
                    route = false;
                    bool accepted = proto.Step(ref cars, ref route, -1, 0f, cur);
                    bool same = true;
                    for (int i = 0; i < cars.Length; i++) same &= Vector3.Distance(snap[i], cur[i]) < 1e-4f;
                    ok = accepted && same && allBranch;
                    log.Append("S6 branch-then-straight at ").Append(F(unlockAt))
                       .Append(" requestAccepted=").Append(accepted).Append(" historyUnchanged=").Append(same)
                       .Append(" allOnBranch=").Append(allBranch).Append('\n');
                    break;
                }
            }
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
