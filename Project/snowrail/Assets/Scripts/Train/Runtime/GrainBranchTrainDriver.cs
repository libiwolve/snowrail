using System;
using System.Collections.Generic;
using Snowrail.Train;
using Snowrail.Train.Prototype;
using UnityEngine;

namespace Snowrail.Train.Runtime
{
    /// <summary>
    /// 粮运支线的可 Play 三车驱动：每帧按固定子步推进，沿两条冻结曲线摆放三节车。
    /// 只负责“车怎么走”，不改 TrainConvoy / TrainRailTrack，也不依赖编辑器脚本。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GrainBranchTrainDriver : MonoBehaviour
    {
        public const int CarCountRequired = 3;
        public const float CarLengthM = 4f;
        public const float CarSpacingM = 4.2f;

        [SerializeField] GrainBranchRoute route;
        [Tooltip("必须正好 3 节；车体是各自 Transform 的子节点，Transform 落轨顶")] [SerializeField] Transform[] cars = new Transform[0];
        [SerializeField] bool routeToBranch = true;
        [SerializeField] bool runOnStart = true;

        BranchSwitchPrototype2 proto;
        BranchSwitchPrototype2.CarState[] state;
        bool routing;
        bool ready;
        float carry;
        float stopTargetHeadS;
        float branchLength;

        public bool Ready { get { return ready; } }
        public bool Arrived { get; private set; }
        public float HeadS { get { return ready ? state[0].arc : float.NaN; } }
        public bool Locked { get { return ready && proto.Locked(state[0].arc, -1); } }
        public bool RouteToBranch { get { return routing; } }
        public int CarCount { get { return ready ? state.Length : 0; } }
        public GrainBranchRoute Route { get { return route; } }

        public void SetCars(Transform[] carTransforms) { cars = carTransforms; }
        public void SetRoute(GrainBranchRoute value) { route = value; }

        /// <summary>岔区里拒绝改线：返回是否被接受。</summary>
        public bool RequestRoute(bool toBranch)
        {
            // 承诺点之后路径已锁存，改选只能影响下一趟；当前这趟拒绝，避免"路径不变、目的地变了"。
            // 车头越过承诺点（J+CommitLead）后原型已锁存路径：此时接受请求只会"路径不变、目的地变了"。
            if (ready && (Locked || !proto.BeforeCommit(state[0].arc, -1) || state[0].arc <= proto.JunctionS + BranchSwitchPrototype2.CommitLead)) return false;
            routing = toBranch;
            // 改线必须同时改目的地，否则会在旧终点停（§352 指出的缺陷）。
            if (ready) stopTargetHeadS = StopFor(routing);
            return true;
        }

        /// <summary>本趟还能改线的最后车头弧长（承诺点，含尾车 20 m 余量）。</summary>
        public float LastSwitchHeadS { get { return route.junctionS + BranchSwitchPrototype2.CommitLead; } }

        void Start() { if (runOnStart) Build(); }

        /// <summary>外部显式启动（Prefab 默认 runOnStart=false，避免与干线列车同时跑两套）。</summary>
        public bool BeginRun() { return ready || Build(); }

        public bool Build()
        {
            if (route == null || route.trunk == null || route.branch == null)
            {
                Debug.LogError("[GrainBranch] 缺少 GrainBranchRoute 或曲线 TextAsset。");
                return false;
            }
            if (cars == null || cars.Length != CarCountRequired)
            {
                Debug.LogError("[GrainBranch] 车节数必须正好 " + CarCountRequired + "，实际 " + (cars == null ? 0 : cars.Length));
                return false;
            }
            for (int i = 0; i < cars.Length; i++)
                if (cars[i] == null) { Debug.LogError("[GrainBranch] 第 " + i + " 节车为空。"); return false; }

            if (!HashOk(route.trunk, route.trunkSha256, "干线") || !HashOk(route.branch, route.branchSha256, "支线")) return false;

            var trunk = Parse(route.trunk.text, "trunk", true);
            var branch = Parse(route.branch.text, "branch", false);
            if (trunk == null || branch == null) return false;
            if (!(route.step > 0f) || !(route.cruiseSpeedMps > 0f) || float.IsNaN(route.junctionS))
            {
                Debug.LogError("[GrainBranch] step / cruiseSpeed / junctionS 非法。");
                return false;
            }

            branchLength = branch.Length;
            proto = new BranchSwitchPrototype2(trunk, branch, route.junctionS);
            state = new BranchSwitchPrototype2.CarState[CarCountRequired];
            float start = route.junctionS + route.startAheadM;
            for (int i = 0; i < state.Length; i++) state[i].arc = start + i * CarSpacingM;

            routing = routeToBranch;
            stopTargetHeadS = StopFor(routing);
            Arrived = false;
            carry = 0f;
            ready = true;
            Place();
            return true;
        }

        /// <summary>两条路线各自的停车投影：直行 = 岔心 + straightRunM；入支线 = 装粮台中心。</summary>
        /// <summary>
        /// 两条路线各自的停车位置（返回的是干线弧长 s，车按 s 递减前进）。
        /// 支线存点顺序是“盆地(0)→岔心(L)”，距岔心 d 米处 branchArc=L-d，对应 s=J-d；
        /// 头车停车点由 route.headStopBranchArc 给出（装粮台投影 + 三车中心对齐）⇒ d=L-headStopBranchArc。
        /// </summary>
        float StopFor(bool toBranch)
        {
            if (!toBranch) return route.junctionS - route.straightRunM;
            return route.junctionS - (BranchLength - route.headStopBranchArc);
        }

        public float JunctionS { get { return route != null ? route.junctionS : float.NaN; } }
        public float BranchLength { get { return branchLength; } }
        public float StopTargetHeadS { get { return stopTargetHeadS; } }
        public float BranchArcOf(int car)
        {
            if (!ready || car < 0 || car >= state.Length) return float.NaN;
            return BranchLength - (route.junctionS - state[car].arc);
        }
        public bool CarOnBranch(int car)
        {
            return ready && car >= 0 && car < state.Length && state[car].onBranch;
        }
        public float CarArc(int car) { return ready && car >= 0 && car < state.Length ? state[car].arc : float.NaN; }
        public Vector3 BogieOf(int car, bool front)
        {
            if (!ready || car < 0 || car >= state.Length) return Vector3.zero;
            return proto.PositionAtArc(state[car].arc + (front ? -BranchSwitchPrototype2.BogieHalf : BranchSwitchPrototype2.BogieHalf));
        }
        public Vector3 PositionOf(int car)
        {
            if (!ready || car < 0 || car >= state.Length) return Vector3.zero;
            return proto.PositionAtArc(state[car].arc);
        }

        void Update()
        {
            // 低帧不丢时：累计完整 deltaTime，由 carry 细分成固定子步；不裁总时长
            float dt = Time.deltaTime;
            if (dt > 0f) Advance(dt);
        }

        /// <summary>按给定时间推进。Play 里由 Update 调；测试/验收也可以直接调。</summary>
        public bool Advance(float dt)
        {
            if (!ready || Arrived || dt <= 0f || float.IsNaN(dt)) return false;

            carry += route.cruiseSpeedMps * dt;
            int guard = 0;
            while (carry >= route.step && guard++ < 4000)
            {
                if (state[0].arc <= stopTargetHeadS) break;
                proto.Step(ref state, ref routing, -1, route.step, scratch);
                carry -= route.step;
            }
            Place();
            if (state[0].arc <= stopTargetHeadS) Arrived = true;
            return true;
        }

        readonly List<Vector3> scratch = new List<Vector3>();

        void Place()
        {
            for (int i = 0; i < cars.Length && i < state.Length; i++)
            {
                var car = cars[i];
                if (car == null) continue;
                Vector3 front = proto.PositionAtArc(state[i].arc - BranchSwitchPrototype2.BogieHalf);
                Vector3 rear = proto.PositionAtArc(state[i].arc + BranchSwitchPrototype2.BogieHalf);
                car.position = (front + rear) * 0.5f;
                Vector3 dir = front - rear;
                if (dir.sqrMagnitude > 1e-6f) car.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        static bool HashOk(TextAsset asset, string expect, string label)
        {
            if (string.IsNullOrEmpty(expect)) return true;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                string got = BitConverter.ToString(sha.ComputeHash(asset.bytes)).Replace("-", "");
                if (!string.Equals(got, expect.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogError("[GrainBranch] " + label + "曲线 SHA 不符：期望 " + expect + " 实际 " + got);
                    return false;
                }
            }
            return true;
        }

        [Serializable] class CurveList { public List<CurveItem> curves; }
        [Serializable] class CurveItem { public string pathId; public List<float> p; }
        [Serializable] class CurveDoc { public CurveItem curve; }

        /// <summary>干线是 root.curves[]（取最长一条，通常 pathId 以 trunk 开头），支线是 root.curve。</summary>
        static TrainRailSpline Parse(string json, string label, bool listRoot)
        {
            List<float> flat = null;
            try
            {
                if (listRoot)
                {
                    var doc = JsonUtility.FromJson<CurveList>(json);
                    if (doc != null && doc.curves != null && doc.curves.Count > 0)
                    {
                        CurveItem best = null;
                        for (int i = 0; i < doc.curves.Count; i++)
                        {
                            var c = doc.curves[i];
                            if (c == null || c.p == null) continue;
                            if (best == null || c.p.Count > best.p.Count) best = c;
                        }
                        if (best != null) flat = best.p;
                    }
                }
                if (flat == null)
                {
                    var doc = JsonUtility.FromJson<CurveDoc>(json);
                    if (doc != null && doc.curve != null) flat = doc.curve.p;
                }
            }
            catch (Exception e) { Debug.LogError("[GrainBranch] " + label + " JSON: " + e.Message); }

            if (flat == null || flat.Count < 6 || flat.Count % 3 != 0)
            {
                Debug.LogError("[GrainBranch] " + label + " 曲线解析失败：点数 " + (flat == null ? 0 : flat.Count) + "（需 3 的倍数且 ≥6）");
                return null;
            }
            for (int i = 0; i < flat.Count; i++)
                if (float.IsNaN(flat[i]) || float.IsInfinity(flat[i]))
                {
                    Debug.LogError("[GrainBranch] " + label + " 曲线含 NaN/Inf（索引 " + i + "）");
                    return null;
                }
            int n = flat.Count / 3;
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++) pts[i] = new Vector3(flat[i * 3], flat[i * 3 + 1], flat[i * 3 + 2]);
            return new TrainRailSpline(pts, 0.5f, 1f, 0f, 0f, 0);
        }
    }
}
