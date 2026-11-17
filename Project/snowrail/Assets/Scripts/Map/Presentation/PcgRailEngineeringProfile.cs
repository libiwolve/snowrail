using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/铁路桥梁承托")]
    public sealed class PcgRailEngineeringProfile : ScriptableObject
    {
        public PcgRailSurfaceProfile railSurface;
        [Min(.1f)] public float deckHalfWidth=.65f;
        [Min(.01f)] public float deckDepth=.18f;
        [Min(.01f)] public float girderDepth=.28f;
        [Min(.01f)] public float girderWidth=.1f;
        [Min(.05f)] public float segmentLength=.25f;
        [Min(.5f)] public float maximumPierSpacing=4;
        [Min(.05f)] public float pierWidth=.3f;
        [Min(.05f)] public float pierDepth=.4f;
        [Min(.01f)] public float surfaceEmbed=.35f;
        [Min(.1f)] public float roadbedTopHalfWidth=.38f;
        [Min(.1f)] public float roadbedFootHalfWidth=.46f;
        [Min(.01f)] public float roadbedEmbed=.1f;
        [Tooltip("枕木嵌入道床的深度；必须保留露出的枕木顶面。")]
        [Min(0)] public float roadbedSleeperSeat=.015f;
        [Header("开底板涵：两侧承台，中间保留通水口")]
        [Min(.01f)] public float culvertSlabDepth=.22f;
        [Min(.01f)] public float culvertMinimumOpening=.35f;
        [Min(.5f)] public float culvertMaximumSpan=6;
        public Color roadbed=new Color(.45f,.48f,.46f);
        public Color deck=new Color(.31f,.33f,.32f);
        public Color girders=new Color(.35f,.24f,.19f);
        public Color supports=new Color(.43f,.47f,.46f);
        public void Validate()
        {
            if(!railSurface)throw new InvalidOperationException("桥梁必须引用同一钢轨/枕木配置。");
            railSurface.Validate();
            foreach(float value in new[]{deckHalfWidth,deckDepth,girderDepth,girderWidth,segmentLength,maximumPierSpacing,pierWidth,pierDepth,surfaceEmbed,roadbedTopHalfWidth,roadbedFootHalfWidth,roadbedEmbed,culvertSlabDepth,culvertMinimumOpening,culvertMaximumSpan})
                if(float.IsNaN(value)||float.IsInfinity(value)||value<=0)throw new InvalidOperationException("桥梁尺寸需为有限正数。");
            if(deckHalfWidth<railSurface.HalfWidth || girderWidth>=deckHalfWidth || segmentLength>1 || pierWidth>deckHalfWidth*2)
                throw new InvalidOperationException("桥面宽度、梁宽或采样间隔不合理。");
            if(roadbedTopHalfWidth<railSurface.HalfWidth || roadbedFootHalfWidth<roadbedTopHalfWidth)
                throw new InvalidOperationException("路基必须承托完整枕木，坡脚不能窄于基顶。");
            if(culvertMaximumSpan<=pierDepth*2)throw new InvalidOperationException("板涵跨度不足以留出通水口。");
            if(float.IsNaN(roadbedSleeperSeat)||float.IsInfinity(roadbedSleeperSeat)||roadbedSleeperSeat<0||roadbedSleeperSeat>=railSurface.sleeperHeight)
                throw new InvalidOperationException("道床不能盖住枕木顶面。");
        }
    }
}
