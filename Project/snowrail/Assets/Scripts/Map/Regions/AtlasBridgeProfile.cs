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
        public Material steel,concrete;
        public void Validate(){
            if(!enabledLayer)return;
            if(!steel||!concrete||halfWidth<.72f||halfWidth>1.2f||sideHeight<.3f||sideHeight>1.5f||bayLength<2||bayLength>5||memberWidth<.06f||memberWidth>.2f)
                throw new InvalidOperationException("跨水桥架缺少材质或几何参数超出净空。");
        }
    }
}
