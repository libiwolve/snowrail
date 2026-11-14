using System;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/水岸废弃船只")]
    public sealed class PcgFishingRemainsProfile : ScriptableObject
    {
        public bool enabled=true;
        [Tooltip("只放在现有敞水湖面，不改变冻结、鱼资源或港口状态。")]
        public GameObject prefab;
        public PcgSiteAppearance fishingSettlement;
        public string terrainRevision;
        public int waterCell=-1;
        [Tooltip("地图局部坐标；高度为现有湖面加 waterlineOffset。")]
        public Vector3 position;
        public Vector3 rotation=new Vector3(-3,0,8);
        public float waterlineOffset=-.08f;
        [Min(1)] public float maximumSettlementDistance=120;
        [Min(1)] public float maximumShoreDistance=22;
        [Min(1)] public float fishEvidenceRadius=100;
        [Min(0)] public float waterMargin=.25f;

        public void Validate()
        {
            if(!prefab||!fishingSettlement||string.IsNullOrEmpty(terrainRevision)||waterCell<0||
                maximumSettlementDistance<=0||maximumShoreDistance<=0||fishEvidenceRadius<=0||waterMargin<0||
                !Finite(position)||!Finite(rotation)||float.IsNaN(waterlineOffset)||float.IsInfinity(waterlineOffset))
                throw new InvalidOperationException("废船需有效源模型、渔业聚落、同源水格和明确摆放参数。");
        }
        static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsNaN(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.x)&&!float.IsInfinity(v.y)&&!float.IsInfinity(v.z);
    }
}
