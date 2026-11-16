using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/荒野住户")]
    public sealed class AtlasHouseholdProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("全图新增上限，每区最多一户；未满足自然条件时允许留空。"),Min(0)]public int maximumNew=4;
        [Min(10)]public float settlementSpacing=90;
        [Tooltip("从实际线路步行可发现的住处距离。另一半住处允许在更深的荒野。")]
        public Vector2 nearRail=new Vector2(20,42),backcountry=new Vector2(52,140);
        [Min(.1f)]public float maximumRelief=1.8f;
        public Material dryingCloth;
        public void Validate(){if(enabledLayer&&(maximumNew<0||maximumNew>16||settlementSpacing<10||nearRail.x<=0||nearRail.y<=nearRail.x||backcountry.x<=nearRail.y||backcountry.y<=backcountry.x||maximumRelief<=0||!dryingCloth))throw new InvalidOperationException("荒野住户数量、距离或晾衣材质配置无效。");}
    }
}
