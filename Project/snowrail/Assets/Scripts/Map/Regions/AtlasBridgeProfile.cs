using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/跨水铁路桥架")]
    public sealed class AtlasBridgeProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("侧梁在列车净空外；不更改轨距或线路。")] [Min(.72f)] public float halfWidth=.84f;
        [Range(.3f,1.5f)] public float sideHeight=.9f;
        [Range(2,5)] public float bayLength=3;
        [Range(.06f,.2f)] public float memberWidth=.11f;
        [Header("跨河桥型层次")]
        [Tooltip("连续跨水足够长时增加高侧桁架；不开顶梁，不改变列车净空。")] public bool longSpanTrusses;
        [Min(4)] public float longSpanMinimum=6;
        [Range(1.2f,3f)] public float longSpanHeight=1.6f;
        [Tooltip("网络断桥保留向河面折落的桁架与残板；仅改变表现，不改变阻断区间。")] public bool collapsedSpanFrames;
        public Material steel,concrete;
        public void Validate(){
            if(!enabledLayer)return;
            if(!steel||!concrete||halfWidth<.72f||halfWidth>1.2f||sideHeight<.3f||sideHeight>1.5f||bayLength<2||bayLength>5||memberWidth<.06f||memberWidth>.2f)
                throw new InvalidOperationException("跨水桥架缺少材质或几何参数超出净空。");
            if(longSpanTrusses&&(longSpanMinimum<4||longSpanHeight<1.2f||longSpanHeight>3))
                throw new InvalidOperationException("跨河桥型层次的连续跨水长度或侧桁架高度无效。");
        }
    }
}
