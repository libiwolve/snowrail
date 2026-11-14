using System;
using System.Collections.Generic;
using System.IO;
using Snowrail.Train;
using Snowrail.Train.Prototype;
using UnityEngine;

namespace Snowrail.Train.Verification
{
    /// <summary>
    /// 粮运支线「实际三车运行」的只读运动核：沿冻结 curve-10 / graph-04 推进三节车，
    /// 覆盖直行、负向入支线、车尾离岔后解锁且历史位置不变、以及在 12 m 装粮台停靠。
    /// 不改 TrainConvoy / TrainRailTrack；只输出位置、指标与回执，场景与渲染由 Runner 负责。
    /// </summary>
    public static class GrainBranchRunProbe
    {
        public struct Config
        {
            public string trunkPath;
            public string branchPath;
            public float junctionS;
            public float step;
            public float platformOffsetM;
        }

        public struct CaseResult
        {
            public string name;
            public bool pass;
            public float maxStepJumpM;
            public float minCarGapM;
            public float lockAtS;
            public float unlockAtS;
            public bool historyPreserved;
            public float stopErrorM;
            public List<Vector3> lastPositions;
            public List<KeyValuePair<string, List<Vector3>>> checkpoints;
        }

        public struct Result
        {
            public float trunkLength, branchLength, junctionS;
            public CaseResult straight, branch, stop;
        }

        public static Result Run(Config cfg)
        {
            var trunk = Load(cfg.trunkPath);
            var branch = Load(cfg.branchPath);
            var res = new Result
            {
                trunkLength = trunk.Length,
                branchLength = branch.Length,
                junctionS = cfg.junctionS
            };
            res.straight = Drive(trunk, branch, cfg, "straight", false, false);
            res.branch = Drive(trunk, branch, cfg, "branch", true, false);
            res.stop = Drive(trunk, branch, cfg, "stop", true, true);
            return res;
        }

        static CaseResult Drive(TrainRailSpline trunk, TrainRailSpline branch, Config cfg, string name,
            bool routeBranch, bool stopAtPlatform)
        {
            var proto = new BranchSwitchPrototype2(trunk, branch, cfg.junctionS);
            var state = new BranchSwitchPrototype2.CarState[BranchSwitchPrototype2.CarCount];
            float startS = cfg.junctionS + 70f;
            for (int i = 0; i < state.Length; i++) state[i].arc = startS + i * BranchSwitchPrototype2.CarSpacing;

            bool route = routeBranch;
            var pos = new List<Vector3>(3);
            float stopTargetHeadS = cfg.junctionS - (branch.Length - cfg.platformOffsetM);

            float maxJump = 0f, minGap = float.MaxValue;
            float lockAt = float.NaN, unlockAt = float.NaN;
            Vector3 prev0 = proto.PositionAtArc(state[0].arc);
            bool wasLocked = false;
            bool historyOk = true;
            int guard = 0;
            var lastPos = new List<Vector3>();
            var cps = new List<KeyValuePair<string, List<Vector3>>>();
            var marks = new List<KeyValuePair<string, float>> {
                new KeyValuePair<string,float>("approach", cfg.junctionS + 30f),
                new KeyValuePair<string,float>("at-switch", cfg.junctionS + 1f),
                new KeyValuePair<string,float>("on-branch", cfg.junctionS - 25f)
            };
            if (stopAtPlatform) marks.Add(new KeyValuePair<string,float>("stop", stopTargetHeadS));

            while (guard++ < 60000)
            {
                bool locked = proto.Locked(state[0].arc, -1);
                if (locked && float.IsNaN(lockAt)) lockAt = state[0].arc;
                if (wasLocked && !locked && float.IsNaN(unlockAt)) unlockAt = state[0].arc;
                wasLocked = locked;

                if (stopAtPlatform && state[0].arc <= stopTargetHeadS) break;
                if (!stopAtPlatform)
                {
                    float endS = routeBranch ? stopTargetHeadS - 40f : cfg.junctionS - 60f;
                    if (state[0].arc <= endS) break;
                }

                proto.Step(ref state, ref route, -1, cfg.step, pos);
                for (int m = marks.Count - 1; m >= 0; m--)
                {
                    if (state[0].arc <= marks[m].Value)
                    {
                        cps.Add(new KeyValuePair<string, List<Vector3>>(marks[m].Key, new List<Vector3>(pos)));
                        marks.RemoveAt(m);
                    }
                }

                if (pos.Count >= 1)
                {
                    float d = Vector3.Distance(pos[0], prev0);
                    maxJump = Mathf.Max(maxJump, Mathf.Abs(d - cfg.step));
                    prev0 = pos[0];
                }
                for (int i = 1; i < pos.Count; i++)
                    minGap = Mathf.Min(minGap, Vector3.Distance(pos[i], pos[i - 1]));
                lastPos = new List<Vector3>(pos);
            }

            if (!float.IsNaN(unlockAt) && lastPos.Count > 0)
            {
                var before = new List<Vector3>(lastPos);
                bool flip = !route;
                proto.Step(ref state, ref flip, -1, cfg.step, pos);
                for (int i = 0; i < before.Count && i < pos.Count; i++)
                    if ((before[i] - pos[i]).sqrMagnitude > 1e-6f) historyOk = false;
            }

            float stopErr = 0f;
            if (stopAtPlatform && lastPos.Count > 0)
            {
                Vector3 target = proto.PositionAtArc(stopTargetHeadS);
                stopErr = Vector3.Distance(lastPos[0], target);
            }

            return new CaseResult
            {
                name = name,
                pass = maxJump < 0.02f && minGap > BranchSwitchPrototype2.CarSpacing - 0.05f && stopErr < 0.05f,
                maxStepJumpM = maxJump,
                minCarGapM = minGap,
                lockAtS = lockAt,
                unlockAtS = unlockAt,
                historyPreserved = historyOk,
                stopErrorM = stopErr,
                lastPositions = lastPos,
                checkpoints = cps
            };
        }

        public static TrainRailSpline Load(string relativePath)
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), relativePath);
            string text = File.ReadAllText(full);
            var doc = JsonUtility.FromJson<CurveDoc>(text);
            var p = doc.curve != null && doc.curve.p != null && doc.curve.p.Count > 0
                ? doc.curve.p : doc.curves[0].p;
            var pts = new List<Vector3>(p.Count / 3);
            for (int i = 0; i + 2 < p.Count; i += 3) pts.Add(new Vector3(p[i], p[i + 1], p[i + 2]));
            return new TrainRailSpline(pts, 0.5f, 1f, 0f, 0f, 0);
        }

        [Serializable] class CurveDoc { public List<Curve> curves; public Curve curve; }
        [Serializable] class Curve { public List<float> p; }
    }
}
