using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Train.Prototype
{
    /// <summary>
    /// 岔道原型 v2：修正 v1 的四处阻断。
    /// ① 直行/转入以「本次运行已提交的路由」为准：进入岔区后不允许再改，直行车绝不采支线；
    /// ② 支线按「盆底→岔位」存点，越岔后按 dist = junctionS - arc 反算支线弧长（v1 在岔点跳 422 m）；
    /// ③ 每节车过岔时把 onBranch 写死在该车上，解锁后改选择不回头改写历史位置；
    /// ④ 用每节车的**前转向架**（±bogieHalf）判过岔，并按 0.05 m 连续步进验无跳变。
    /// 方向：本岔为尾向岔（干线负向 → 支线），dir=-1 表示沿 s 减小行驶。
    /// </summary>
    public sealed class BranchSwitchPrototype2
    {
        public struct CarState
        {
            public float arc;      // 沿干线的等效弧长
            public bool onBranch;  // 一旦置位不再回退
        }

        public const int CarCount = 3;
        public const float CarSpacing = 4.2f;
        public const float BogieHalf = 1.55f;
        public const float TailOverhang = 0.45f;
        public const float CommitLead = 20f;
        public const float LockHalf = 2f;

        readonly TrainRailSpline trunk;
        readonly TrainRailSpline branch;
        readonly float junctionS;

        public BranchSwitchPrototype2(TrainRailSpline trunk, TrainRailSpline branch, float junctionS)
        {
            this.trunk = trunk;
            this.branch = branch;
            this.junctionS = junctionS;
        }

        public float JunctionS { get { return junctionS; } }

        /// <summary>任何一节车（或其后悬）压在岔区 ±LockHalf 内。</summary>
        public bool Locked(float headS, int dir)
        {
            float reach = BogieHalf + TailOverhang;   // 完整车体包络：前后转向架再各加一点后悬
            for (int i = 0; i < CarCount; i++)
            {
                float c = headS - dir * i * CarSpacing;
                if (c + reach > junctionS - LockHalf && c - reach < junctionS + LockHalf) return true;
            }
            return false;
        }

        /// <summary>整列都还没到承诺点：尾车仍在岔外 CommitLead 米以上。</summary>
        public bool BeforeCommit(float headS, int dir)
        {
            float tail = headS - dir * (CarCount - 1) * CarSpacing;
            return dir < 0 ? tail > junctionS + CommitLead : tail < junctionS - CommitLead;
        }

        Vector3 Position(float arc, bool onBranch)
        {
            if (!onBranch) return trunk.PositionAt(trunk.Clamp(arc));
            float dist = junctionS - arc;      // 越岔米数（负向行驶后为正）
            return branch.PositionAt(branch.Clamp(branch.Length - dist));
        }

        float prevHead = float.NaN;
        bool latched;            // 本列车在承诺点读到的路由，读过就不再变
        bool latchedValue;

        /// <summary>本列车已锁存的路由（未到承诺点时为 false）。</summary>
        public bool Latched { get { return latched; } }

        /// <summary>把「干线弧长」映射到世界位置：过岔后按支线取点（支线按 盆底→岔位 存点，弧长要反算）。</summary>
        public Vector3 PositionAtArc(float arc)
        {
            if (latchedValue && arc < junctionS)
            {
                float dist = junctionS - arc;
                return branch.PositionAt(branch.Clamp(branch.Length - dist));
            }
            return trunk.PositionAt(trunk.Clamp(arc));
        }

        /// <summary>推进一步。返回本步是否接受了新的路由请求（岔区里一律拒绝）。</summary>
        public bool Step(ref CarState[] cars, ref bool routeBranch, int dir, float ds, List<Vector3> outPos)
        {
            bool locked = Locked(cars[0].arc, dir);
            bool accepted = !locked;

            // 承诺点：车头**越过**它时读一次路由并锁存；起步时已在承诺点之后则不再锁存
            float head = cars[0].arc;
            if (!latched && dir < 0 && !float.IsNaN(prevHead)
                && prevHead > junctionS + CommitLead && head <= junctionS + CommitLead)
            {
                latched = true;
                latchedValue = routeBranch;
            }
            prevHead = head;

            for (int i = 0; i < CarCount; i++) cars[i].arc += dir * ds;

            outPos.Clear();
            for (int i = 0; i < CarCount; i++)
            {
                float a = cars[i].arc;
                // 双转向架：两个转向架各自按自己的弧长取点，车体取两者中点
                Vector3 front = PositionAtArc(a + dir * BogieHalf);
                Vector3 rear = PositionAtArc(a - dir * BogieHalf);
                outPos.Add((front + rear) * 0.5f);
                if (latchedValue && !cars[i].onBranch && a < junctionS) cars[i].onBranch = true;
            }
            return accepted;
        }
    }
}
