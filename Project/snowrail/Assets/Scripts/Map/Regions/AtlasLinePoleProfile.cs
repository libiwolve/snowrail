using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/沿轨通信杆")]
    public sealed class AtlasLinePoleProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Range(12,40)] public float spacing=22;
        [Range(1.8f,4)] public float sideOffset=2.1f;
        [Tooltip("稀疏植被的坡地上出现倒杆的比例；无可支撑的安全落点则保持直立。")]
        [Range(0,1)] public float exposedFallChance=.18f;
        public Material insulator;
        public void Validate(){
            if(enabledLayer&&(!insulator||spacing<12||spacing>40||sideOffset<1.8f||sideOffset>4||exposedFallChance<0||exposedFallChance>1))
                throw new InvalidOperationException("通信杆间距、离轨距离或倒杆概率无效");
        }
    }
    [Serializable] public sealed class AtlasLinePole
    {
        public int regionIndex;
        public Vector3 foot,rail,fallenTip;
        public float yaw;public bool fallen;
    }
}
