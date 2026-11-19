using System;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName = "Snowrail/沙盘表现/钢轨与枕木")]
    public sealed class PcgRailSurfaceProfile : ScriptableObject
    {
        public TrainCarSet train;
        public Material material;
        public MapDetailProfile detail;
        public MapStreamingProfile budget;
        [Min(.01f)] public float railWidth = .0525f;
        [Min(.01f)] public float railHeight = .04f;
        [Min(.1f)] public float sleeperWidth = .616f;
        [Min(.01f)] public float sleeperDepth = .098f;
        [Min(.01f)] public float sleeperHeight = .04f;
        [Min(.1f)] public float sleeperSpacing = .45f;
        [Range(8, 128)] public float chunkLength = 64;
        public Color steel = new Color(.31f, .36f, .39f);
        public Color sleepers = new Color(.30f, .27f, .24f);

        public float HalfWidth => Mathf.Max(sleeperWidth, train.gauge + railWidth) * .5f;

        public void Validate()
        {
            if (!train || !material || !detail || !budget) throw new InvalidOperationException("铁路表面缺少列车、材质或加载配置。");
            foreach (float value in new[] { train.gauge, railWidth, railHeight, sleeperWidth, sleeperDepth, sleeperHeight, sleeperSpacing, chunkLength })
                if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0) throw new InvalidOperationException("铁路表面尺寸必须为有限正数。");
            if (railWidth >= train.gauge || sleeperWidth < train.gauge + railWidth || sleeperDepth >= sleeperSpacing || chunkLength < 8 || chunkLength > 128)
                throw new InvalidOperationException("轨距、枕木覆盖范围或分块长度不合理。");
        }
    }
}
