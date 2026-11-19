using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    public enum SettlementScale { Unknown, Dwelling, Village, Town, City }
    public enum SettlementLivelihood { Unknown, Forestry, Mining, Fishing, Transport, Geothermal, Mixed, Farming }
    public enum SettlementHeat { Unknown, HouseholdStoves, SharedBoiler, DistrictHeating, Geothermal }
    public enum SettlementPower { Unknown, None, LocalGenerator, PowerStation, Geothermal, Imported }
    public enum SettlementWater { Unknown, Delivered, MeltedSnow, Well, SurfaceWater }
    public enum SettlementDesignStatus { Proposed, Confirmed }
    [Flags] public enum SettlementFood { Unknown=0, Imported=1, Fishing=2, Hunting=4, Greenhouse=8, Fungi=16 }
    public enum SettlementFacility { Station, Platform, Warehouse, Housing, Heating, Power, Workshop, WaterStore, Dock, Greenhouse }

    public static class SettlementLevels
    {
        // One legacy mapping shared by layout validation and information queries; 0 is an empty cell.
        static readonly SettlementScale[] scales={SettlementScale.Unknown,SettlementScale.Village,SettlementScale.Town,
            SettlementScale.City,SettlementScale.City,SettlementScale.City,SettlementScale.Unknown,SettlementScale.Unknown};
        public static bool IsCenterLevel(int level)=>level>0 && level<scales.Length;
        public static SettlementScale ScaleOf(int level)
        {
            if(!IsCenterLevel(level))throw new ArgumentOutOfRangeException(nameof(level),"未定义的聚落等级，必须显式更新映射。");
            return scales[level];
        }
    }

    [Serializable]
    public sealed class SettlementFacilityCount
    {
        public SettlementFacility facility;
        [Min(0)] public int count = 1;
    }

    /// <summary>One design schema for all settlement scales. It does not own map identity or occupancy.</summary>
    [CreateAssetMenu(menuName="Snowrail/聚落/统一设定")]
    public sealed class SettlementDefinition : ScriptableObject
    {
        public SettlementScale scale = SettlementScale.Town;
        public SettlementLivelihood livelihood;
        public SettlementHeat heating;
        public SettlementPower power;
        public SettlementWater water;
        public SettlementFood food;
        public bool waterTransportRequired;
        public SettlementDesignStatus status = SettlementDesignStatus.Proposed;
        [Tooltip("沙盘建筑数量，不等于人口、实际住宅户数或资源产量。")]
        public SettlementFacilityCount[] facilities = new SettlementFacilityCount[0];
        [TextArea] public string notes;

        public int Count(SettlementFacility kind)
        {
            foreach(var entry in facilities) if(entry.facility==kind) return entry.count;
            return 0;
        }
        public void Validate()
        {
            if(scale==SettlementScale.Unknown) throw new InvalidOperationException(name+"：请明确聚落规模。");
            if(facilities==null) throw new InvalidOperationException(name+"：缺少设施清单。");
            var seen=new System.Collections.Generic.HashSet<SettlementFacility>();
            foreach(var f in facilities)
                if(f==null || f.count<0 || !seen.Add(f.facility)) throw new InvalidOperationException(name+"：设施数量无效或重复。");
            if(Count(SettlementFacility.Dock)>0 && !waterTransportRequired)
                throw new InvalidOperationException(name+"：码头需要明确水运需求。");
            if((food&SettlementFood.Greenhouse)!=0 && Count(SettlementFacility.Greenhouse)<1)
                throw new InvalidOperationException(name+"：温室食物来源需要温室设施。");
            if(scale==SettlementScale.Town && (Count(SettlementFacility.Station)<1 || Count(SettlementFacility.Warehouse)<1 ||
                Count(SettlementFacility.Housing)<1 || heating==SettlementHeat.Unknown || power==SettlementPower.Unknown ||
                water==SettlementWater.Unknown || food==SettlementFood.Unknown))
                throw new InvalidOperationException(name+"：城镇需要车站、仓储、住宅及明确的供暖/供电/水/食物来源。");
            if((heating==SettlementHeat.SharedBoiler || heating==SettlementHeat.DistrictHeating) && Count(SettlementFacility.Heating)<1)
                throw new InvalidOperationException(name+"：集中供暖缺少设施。");
            if((power==SettlementPower.LocalGenerator || power==SettlementPower.PowerStation) && Count(SettlementFacility.Power)<1)
                throw new InvalidOperationException(name+"：本地供电缺少设施。");
        }
    }
}
