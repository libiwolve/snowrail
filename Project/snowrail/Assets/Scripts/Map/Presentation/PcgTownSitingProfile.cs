using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName = "Snowrail/沙盘表现/城镇站旁落位")]
    public sealed class PcgTownSitingProfile : ScriptableObject
    {
        [Tooltip("站房中心到轨道的候选横向距离；平台在站房朝轨道的一侧。")]
        public Vector2 stationSetback = new Vector2(2.5f, 4);
        [Min(.1f)] public float setbackStep = .5f;
        [Tooltip("允许沿站区方向调整整镇的位置；最终站台仍需单独匹配站区长度和标高。")]
        [Min(0)] public float alongRange = 12;
        [Min(.1f)] public float alongStep = 3;
        [Min(1)] public float maximumSiteOffset = 45;

        public void Validate()
        {
            foreach (float value in new[] { stationSetback.x, stationSetback.y, setbackStep, alongRange, alongStep, maximumSiteOffset })
                if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidOperationException("城镇落位配置包含无效数值。");
            if (stationSetback.x <= 0 || stationSetback.y < stationSetback.x || setbackStep < .1f || alongRange < 0 || alongStep < .1f || maximumSiteOffset <= 0)
                throw new InvalidOperationException("城镇落位候选范围无效。");
            if ((stationSetback.y - stationSetback.x) / setbackStep > 50 || alongRange / alongStep > 50)
                throw new InvalidOperationException("城镇落位候选过密，请增大采样间隔。");
        }
    }
}
