using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/断路现场外观")]
    public sealed class AtlasRouteDamageProfile : ScriptableObject
    {
        [Tooltip("只关闭新残骸表现，不恢复通车，也不移除断路数据。")]
        public bool showRemains=true;
        [Range(4,32)] public int rubbleCount=16;
        [Range(.2f,1.2f)] public float rubbleSize=.65f;
        public Material concrete,rust,charredWood;
        public void Validate(){
            if(!concrete||!rust||!charredWood||rubbleCount<4||rubbleCount>32||rubbleSize<.2f||rubbleSize>1.2f)
                throw new InvalidOperationException("断路现场缺少材质或参数越界。");
        }
    }
    public enum AtlasRouteDamageKind { EmbankmentFailure, MilitaryBlast }
    [Serializable] public sealed class AtlasRouteDamage
    {
        public string id,relatedImpactId;
        public AtlasRouteDamageKind kind;
        public int legIndex,choice,regionIndex,natureCell,centerCell;
        public Vector3 position,stopPosition;
        public float yaw,radius;
        public int[] footprint;
        public string Summary=>kind==AtlasRouteDamageKind.MilitaryBlast?"军事遗址附近的轨道被爆炸撕裂":"路基塌陷，护坡和枕木落入断口";
    }
}
