using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/铁路雪地净空")]
    public sealed class AtlasRailEarthworkProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("与铁路路基半宽一致，额外计入每个六边格的半径。")]
        [Range(.64f,1)] public float bedHalfWidth=.68f;
        [Tooltip("格子地面低于穿过它的最低轨道高度的距离。只切低，不填高。")]
        [Range(.05f,.5f)] public float clearance=.18f;
        public void Validate(){
            if(enabledLayer&&(bedHalfWidth<.64f||bedHalfWidth>1||clearance<.05f||clearance>.5f))
                throw new InvalidOperationException("铁路雪地净空参数超出路基边界。");
        }
    }
}
