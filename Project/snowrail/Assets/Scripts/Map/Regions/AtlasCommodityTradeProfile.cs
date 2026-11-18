using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/资源收购点")]
    public sealed class AtlasCommodityTradeProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        public string commodity="wood",livelihood="forestry";
        [Min(0)] public int maximumSites=2;
        [Min(1)] public float stationReach=36,haulLength=60,partnerReach=200;
        public GameObject collectionYard;
        public void Validate(){
            if(enabledLayer&&(!collectionYard||string.IsNullOrWhiteSpace(commodity)||string.IsNullOrWhiteSpace(livelihood)||maximumSites<0||stationReach<=0||haulLength<=0||partnerReach<=0))
                throw new InvalidOperationException("资源收购点缺少商品、生计、模型或有效距离配置。");
        }
        public CompactSiteModule Module(AtlasCommodityTrade t){
            if(t.commodity!=commodity)throw new InvalidOperationException("保存的收购点商品与外观配置不符。");
            return new CompactSiteModule{prefab=collectionYard,offset=t.offset,yaw=t.yaw};
        }
    }
    [Serializable] public sealed class AtlasCommodityTrade
    {
        public string commodity,role,partnerSiteId;
        public int[] sourceCells,haulCells;
        public Vector3 offset;public float yaw;
    }
}
