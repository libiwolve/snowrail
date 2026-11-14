using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Train.Prototype
{
    /// <summary>
    /// 独立的「一条干线 + 一条支线」选岔原型：只做路由状态与三节车跨越，不碰 TrainConvoy / TrainRailTrack。
    ///
    /// 口径（2026-11-12 与 Codex 对齐）：
    /// - 车头沿「已走过的路径」计弧长 headS；支线在 trunk 的 branchAtS 处离开。
    /// - 每节车各自用 headS - i*spacing 定位；只有自己的弧长越过 branchAtS 才换到支线，
    ///   后车继续走旧边（不整车同时切、不在岔尖重投影）。
    /// - 承诺点在岔前 switchLeadM 米；进入 [branchAtS - lead, branchAtS + releaseM] 后锁死，
    ///   任何改线请求都被拒绝。releaseM = 2*spacing + bogieHalf（9.95 m，车头越过岔心的释放阈值）。
    /// </summary>
    public sealed class BranchSwitchPrototype
    {
        public enum Route { Straight, Branch }

        readonly TrainRailSpline trunk;
        readonly TrainRailSpline branch;
        readonly float branchAtS;
        readonly float spacing;
        readonly float bogieHalf;
        readonly int cars;

        public float SwitchLeadM = 8f;
        public float ReleaseM = 9.95f;

        public Route Committed { get; private set; }
        public float HeadS { get; private set; }
        public int Cars { get { return cars; } }

        public BranchSwitchPrototype(TrainRailSpline trunk, TrainRailSpline branch, float branchAtS,
            int cars = 3, float carSpacing = 4.2f, float bogieHalf = 1.55f)
        {
            this.trunk = trunk;
            this.branch = branch;
            this.branchAtS = branchAtS;
            this.cars = Mathf.Max(1, cars);
            spacing = carSpacing;
            this.bogieHalf = bogieHalf;
            ReleaseM = 2f * spacing + bogieHalf;
            Committed = Route.Straight;
        }

        public float BranchAtS { get { return branchAtS; } }
        public float CommitPointS { get { return branchAtS - SwitchLeadM; } }

        /// <summary>车头还在岔前承诺点以内才允许改线；岔区内一律拒绝。</summary>
        public bool IsLocked
        {
            get { return HeadS >= CommitPointS && HeadS <= branchAtS + ReleaseM; }
        }

        public bool TrySetRoute(Route route, out string reason)
        {
            if (IsLocked)
            {
                reason = string.Format("岔区锁定：headS={0:F2} 在 [{1:F2},{2:F2}] 内", HeadS, CommitPointS, branchAtS + ReleaseM);
                return false;
            }
            Committed = route;
            reason = "accepted";
            return true;
        }

        public float Advance(float metres)
        {
            if (metres <= 0f) return HeadS;
            HeadS += metres;
            float limit = branchAtS + (Committed == Route.Branch ? branch.Length : trunk.Length - branchAtS);
            if (HeadS > limit) HeadS = limit;
            return HeadS;
        }

        /// <summary>第 i 节车（0 = 车头）当前是否在支线上。</summary>
        public bool CarOnBranch(int i)
        {
            return Committed == Route.Branch && CarArc(i) > branchAtS;
        }

        public float CarArc(int i)
        {
            return HeadS - i * spacing;
        }

        public Vector3 CarPosition(int i, out Vector3 forward)
        {
            float s = CarArc(i);
            if (s <= branchAtS)
            {
                trunk.Sample(trunk.Clamp(s), out var p, out forward);
                return p;
            }
            // 支线曲线按"盆底 → 岔位"的顺序存点（curve.p 起点=站点端），
            // 因此越过岔位 d 米对应支线弧长 L-d，而不是 d；否则车会被瞬移到站点端。
            float sb = branch.Clamp(branch.Length - (s - branchAtS));
            branch.Sample(sb, out var pb, out forward);
            return pb;
        }

        /// <summary>逐节汇报：弧长、是否支线、位置。给回执用。</summary>
        public List<string> Dump()
        {
            var rows = new List<string>();
            for (int i = 0; i < cars; i++)
            {
                var p = CarPosition(i, out var f);
                rows.Add(string.Format("car{0} arc={1:F2} branch={2} pos=({3:F2},{4:F2},{5:F2}) fwd=({6:F2},{7:F2})",
                    i, CarArc(i), CarOnBranch(i), p.x, p.y, p.z, f.x, f.z));
            }
            return rows;
        }
    }
}
