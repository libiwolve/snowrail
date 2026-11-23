using System;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName = "Snowrail/沙盘表现/站台表现")]
    public sealed class PcgStationPlatformProfile : ScriptableObject
    {
        public TrainCarSet train;
        public Material deckMaterial, supportMaterial;
        [Tooltip("站台面 = 轨顶 + 车底间隙 + 此调整。模型替换后按实际门槛调整。")]
        public float floorAdjustment;
        [Min(.1f)] public float lateralClearance = .3f;
        [Min(.5f)] public float width = 1.1f;
        [Min(.05f)] public float deckThickness = .16f;
        [Range(.1f, 1)] public float sampleStep = .5f;
        [Min(.5f)] public float supportSpacing = 2;
        [Min(.05f)] public float supportWidth = .18f;
        [Min(.5f)] public float maximumSupportHeight = 3;
        [Min(0)] public float reservationMargin = .3f;
        [Min(.5f)] public float accessWidth = .8f;
        [Min(1)] public float maximumAccessLength = 8;
        [Min(.1f)] public float treadDepth = .3f;
        [Min(.05f)] public float maximumStepRise = .16f;

        public float InnerOffset => train.width * .5f + lateralClearance;
        public float FloorAboveRail => train.floorClearance + floorAdjustment;

        public void Validate()
        {
            if (!train || !deckMaterial || !supportMaterial) throw new InvalidOperationException("站台缺少实际车厢配置或材质。");
            foreach (float v in new[] { train.length, train.width, train.height, train.carSpacing, train.bogieHalf,
                train.floorClearance, floorAdjustment, lateralClearance, width, deckThickness, sampleStep,
                supportSpacing, supportWidth, maximumSupportHeight, reservationMargin, accessWidth, maximumAccessLength, treadDepth, maximumStepRise })
                if (float.IsNaN(v) || float.IsInfinity(v)) throw new InvalidOperationException("站台配置含非有限值。");
            if (train.carCount < 1 || train.length <= 0 || train.width <= 0 || train.bogieHalf <= 0 ||
                train.carSpacing <= 0 || FloorAboveRail < 0 || lateralClearance < .1f || width < .5f ||
                deckThickness < .05f || sampleStep < .1f || sampleStep > 1 || supportSpacing < .5f ||
                supportWidth < .05f || maximumSupportHeight < .5f || reservationMargin < 0 || accessWidth < .5f ||
                maximumAccessLength < 1 || treadDepth < .1f || maximumStepRise < .05f)
                throw new InvalidOperationException("站台配置尺寸无效。");
        }
    }
}
