using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/薄木托板")]
    public sealed class PcgSandtableBaseProfile : ScriptableObject
    {
        public bool show=true;
        [Tooltip("地图外缘露出的木板宽度。不会扩大逻辑地图或可探索区域。")]
        [Min(0)] public float border=18;
        [Min(.1f)] public float thickness=12;
        [Min(0)] public float lowerStep=3;
        public Material topMaterial,edgeMaterial;
        public void Validate()
        {
            if(!topMaterial||!edgeMaterial||!float.IsFinite(border)||border<0||!float.IsFinite(thickness)||thickness<.1f||
                !float.IsFinite(lowerStep)||lowerStep<0||lowerStep>border)
                throw new InvalidOperationException("薄木托板需要有效尺寸和两种材质；下沿收边不能超过边框宽度。");
        }
    }
}
