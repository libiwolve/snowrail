using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/鱼货收购与集散")]
    public sealed class AtlasFishTradeProfile : ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("没有合适的新增集散镇时，允许在剩余自然候选里补一座；找不到不生成。")] public bool allowAdditionalDepotTown=true;
        [Tooltip("附近须有另一处仍可供给的生产聚落；距离仅表示潜在往来。"), Min(1)] public float partnerReach=200;
        [Tooltip("本站到所关联铁路线的最大水平距离。"), Min(1)] public float stationReach=32;
        [Tooltip("手拖货橇可绕行的最长地面距离。"), Min(1)] public float haulLength=52;
        public GameObject villageBuyer,townDepot;

        public void Validate(){
            if(enabledLayer&&(!villageBuyer||!townDepot||partnerReach<=0||stationReach<=0||haulLength<=0))
                throw new InvalidOperationException("鱼货贸易缺少收购棚、集散台或距离配置。");
        }
        public CompactSiteModule Module(AtlasSite site){
            if(string.IsNullOrEmpty(site.fishTradeRole))return null;
            return new CompactSiteModule{prefab=site.fishTradeRole==AtlasFishTrade.Buyer?villageBuyer:townDepot,
                offset=site.tradeOffset,yaw=site.tradeYaw};
        }
    }
}
