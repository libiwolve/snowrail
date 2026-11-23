// =============================================================================
//  EventTableSlotPulse.cs —— 槽位虚线框的呼吸闪烁
//  归属：UI（表现层）。挂在槽位节点上，由 EventTableRenderer 在生成槽位时 AddComponent。
//
//  ★ 用**绝对时间**（Time.unscaledTime）算相位，不是自己累加：
//    这样视图重建后同一时刻的颜色是一致的，不会出现"重画一下闪一下"。
//  ★ 填了牌（含引擎已收下的）就停。
//  ★ 目标是 Graphic（不是 Image）：槽位画的是 DashedRectGraphic。
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    internal sealed class EventTableSlotPulse : MonoBehaviour
    {
        private Graphic _target;
        private bool _filled;

        public void Configure(Graphic target, bool filled)
        {
            _target = target;
            _filled = filled;
        }

        private void Update()
        {
            if (_target == null || _filled) return;

            float alpha = Mathf.Lerp(0.25f, 0.85f, Mathf.PingPong(Time.unscaledTime * 1.2f, 1f));

            Color c = _target.color;
            c.a = alpha;
            _target.color = c;
        }
    }
}
