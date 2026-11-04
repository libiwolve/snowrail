// =============================================================================
//  EventTableSlotPulse.cs —— 虚线槽位的呼吸闪烁
//  归属：UI（表现层）。挂在槽位节点上，由 EventTableRenderer 在生成槽位时 AddComponent。
//
//  ★ 用**绝对时间**（Time.unscaledTime）算相位，不是自己累加：
//    这样视图重建后同一时刻的颜色是一致的，不会出现"重画一下闪一下"。
//  ★ 填了牌（含引擎已收下的）就停。
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    internal sealed class EventTableSlotPulse : MonoBehaviour
    {
        private Image _image;
        private bool _filled;
        private float _baseAlpha = 1f;

        public void Configure(Image image, bool filled)
        {
            _image = image;
            _filled = filled;
            if (_image != null)
            {
                _baseAlpha = _image.color.a;
                if (_filled) _image.color = KeepAlpha(_image.color, _baseAlpha);
            }
        }

        private void Update()
        {
            if (_image == null || _filled) return;

            float alpha = Mathf.Lerp(0.25f, 0.75f, Mathf.PingPong(Time.unscaledTime * 1.2f, 1f));
            _image.color = KeepAlpha(_image.color, alpha);
        }

        private static Color KeepAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
