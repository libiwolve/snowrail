using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/高低铁路跨线桥")]
    public sealed class AtlasOverpassProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("现有轨面之间扣除桥底后的最小净高；不抬升轨道。")] [Min(.9f)] public float minimumClearance=.9f;
        [Range(.08f,.2f)] public float deckDepth=.12f;
        [Range(3,7)] public float halfSpan=4.5f;
        [Range(25,80)] public float minimumAngle=30;
        public Material steel,concrete;
        public void Validate(){
            if(!enabledLayer)return;
            if(!steel||!concrete||minimumClearance<.9f||deckDepth<.08f||deckDepth>.2f||halfSpan<3||halfSpan>7||minimumAngle<25||minimumAngle>80)
                throw new InvalidOperationException("跨线桥缺少配置或净空参数越界。");
        }
    }
    [Serializable] public sealed class AtlasOverpass
    {
        public string id;
        public int regionIndex,upperLine,lowerLine;
        public Vector3 upperCenter,lowerCenter;
        public Vector3[] upperPath;
        public float clearance,deckDepth;
    }
}
