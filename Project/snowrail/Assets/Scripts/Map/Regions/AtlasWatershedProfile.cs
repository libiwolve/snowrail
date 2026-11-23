using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/连续山系与流域地形")]
    public sealed class AtlasWatershedProfile:ScriptableObject
    {
        [Tooltip("生成跨加载地区的连续山系，水路仍由地形汇流决定。")]
        [Range(2,5)] public int rangeCount=3;
        [Range(-45,45)] public float bearing=12;
        [Min(1)] public float ridgeHeight=42;
        [Range(.025f,.15f)] public float ridgeWidth=.05f;
        [Range(0,.12f)] public float meander=.065f;
        [Tooltip("沿山系方向的大尺度高差，使谷地具备连续下游。")]
        [Min(0)] public float valleyGradient=16;
        [Min(0)] public float lowlandRelief=2.8f,detailRelief=2;
        [Tooltip("宽浅地形凹陷的数量；不直接生成湖泊，积水仍须满足汇水与蓄水预算。")]
        [Range(0,4)] public int depressionCount=1;
        [Range(.03f,.2f)] public float depressionRadius=.085f;
        [Min(0)] public float depressionDepth=8;
        public void Validate(){
            if(rangeCount<2||rangeCount>5||Mathf.Abs(bearing)>45||ridgeHeight<=0||ridgeWidth<.025f||ridgeWidth>.15f||
                meander<0||meander>.12f||valleyGradient<0||lowlandRelief<0||detailRelief<0||depressionCount<0||depressionCount>4||
                depressionRadius<.03f||depressionRadius>.2f||depressionDepth<0)
                throw new InvalidOperationException("连续山系配置不完整或超出可用范围。");
        }
    }

    public enum AtlasTerrainMode { LegacyNoise, WatershedRanges }
}
