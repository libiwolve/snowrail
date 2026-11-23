using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/新增村镇与大矿场")]
    public sealed class AtlasSettlementExpansionProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [HideInInspector] public int artRevision=1;
        [Min(0)] public int villages=3,towns=1;
        public bool majorMine=true;
        [Min(60)] public float settlementSpacing=75;
        [Tooltip("大矿场可离既有铁路线更远；访问点不代表已经修出运输支线。")] [Min(20)] public float mineRailDistance=90;
        [Tooltip("矿场允许开凿整地的干坡高差；水面仍不可占用。")] [Min(0)] public float mineRelief=7.5f;
        [Min(0)] public float minimumSuitability=.40f;
        [Min(1)] public float maximumRailDistance=45;
        [Min(0)] public float maximumRelief=3;
        public CompactSiteProfile mine;
        public void Validate(){
            if(!enabledLayer)return;
            if(villages<0||towns<0||settlementSpacing<60||mineRailDistance<20||mineRelief<0||minimumSuitability<0||maximumRailDistance<8||maximumRelief<0||majorMine&&!mine)
                throw new InvalidOperationException("新增聚落规则不完整。");
            if(mine)mine.Validate();
        }
    }
}
