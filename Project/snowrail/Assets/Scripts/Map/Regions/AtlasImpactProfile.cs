using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/旧核打击遗址")]
    public sealed class AtlasImpactProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Min(8)] public float radius=13;
        [Min(2)] public float depth=8;
        [Min(1)] public float rimHeight=2;
        [Min(1)] public float maximumRelief=7;
        public Vector2 spurExtension=new Vector2(45,100);
        public Material ash,concrete,rust;
        [Tooltip("破损围网外观；旧配置为空时沿用原三股直线铁丝。")]
        public AtlasRuinFenceProfile ruinFence;
        [Tooltip("井口外观模板；旧配置为空时保留原简易残迹。")]
        public GameObject siloExterior;
        [Min(1)] public float siloFoundationRadius=2.6f;
        public void Validate(){if(enabledLayer&&(!ash||!concrete||!rust||radius<8||depth<2||maximumRelief<1||spurExtension.x<radius+22||spurExtension.y<spurExtension.x))throw new InvalidOperationException("弹坑配置/材质或支线长度无效。");if(ruinFence)ruinFence.Validate();}
    }
    [Serializable] public sealed class AtlasImpact
    {
        public string id,history="AuthoredNuclearStrikeOnMilitarySite",radiationStatus="NotSimulated";
        public int regionIndex,natureCell,legIndex,centerCell;
        public Vector3 position,railEnd,stopPosition,basePosition;
        public float radius,depth,yaw;
        public int[] footprint;public float[] heights;
        public string sourceSiteId;
    }
}
