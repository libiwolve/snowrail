using System;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    public enum SettlementHouseCondition { Maintained, Shuttered, Weathered }

    [Serializable]
    public sealed class SettlementHouseAppearance
    {
        public string moduleName;
        public SettlementHouseCondition condition;
        [Tooltip("该建筑首次制作居住痕迹前的独立外观备份；不含位置和人口语义。")]
        public GameObject original;
        public GameObject generated;
    }

    [CreateAssetMenu(menuName="Snowrail/沙盘表现/聚落居住与废弃外观")]
    public sealed class PcgSettlementHabitationProfile:ScriptableObject
    {
        public bool enabled=true;
        [Tooltip("维护中的多层住宅只保留少数低层暖窗；不是人口计数。")]
        [Range(1,32)] public int maintainedWindowLimit=4;
        public PcgSiteAppearance site;
        [Tooltip("维护状态只控制沙盘外观，不代表NPC数量、辐射安全或能否下车。")]
        public SettlementHouseAppearance[] houses=new SettlementHouseAppearance[0];
        public Material coldGlass, shutterWood, exposedRoof;
        [Tooltip("旧站房使用调色板贴图；这里提供保留墙色、关闭暖窗的独立材质。")]
        public Material legacyHouseMaterial;
        [HideInInspector] public string appliedSignature;
        public void Validate()
        {
            if(!site||!site.prefab||!coldGlass||!shutterWood||!exposedRoof||!legacyHouseMaterial||houses==null||houses.Length==0)
                throw new InvalidOperationException(name+": 居住外观来源、材质或住宅清单缺失。");
            var names=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach(var house in houses)
                if(house==null||string.IsNullOrWhiteSpace(house.moduleName)||!names.Add(house.moduleName)||!house.original||!house.generated)
                    throw new InvalidOperationException(name+": 住宅外观记录不完整或重名。");
        }
    }
}
