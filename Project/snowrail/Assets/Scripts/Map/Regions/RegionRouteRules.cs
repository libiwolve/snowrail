using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/线路阻断与支线规则")]
    public sealed class RegionRouteRules : ScriptableObject
    {
        [Tooltip("需要断轨的宏区编号，从0开始；两条远征线不能同时阻断。")]
        public int[] blockedNorthBlocks={2},blockedSouthBlocks={0};
        [Range(.65f,.95f)] public float breakFraction=.85f;
        [Min(6)] public float gapLength=14;
        [Min(4)] public float stopBeforeGap=8;
        [Min(16)] public float retreatClearance=24;
        public void Validate(){if(blockedNorthBlocks==null||blockedSouthBlocks==null||breakFraction<.65f||breakFraction>.95f||gapLength<6||stopBeforeGap<4||retreatClearance<16)
            throw new InvalidOperationException("线路阻断配置缺失或越界。");
            foreach(int i in blockedNorthBlocks)if(Array.IndexOf(blockedSouthBlocks,i)>=0)throw new InvalidOperationException("同一宏区必须至少保留一条远征通路。");}
    }
    public enum AtlasRouteEnd { Through, BrokenTrack, Terminus }
}
