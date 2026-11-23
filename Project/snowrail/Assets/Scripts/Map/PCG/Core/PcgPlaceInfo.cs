using System;
using System.Collections.Generic;
using System.Linq;

namespace Snowrail.Map.PCG
{
    /// <summary>Immutable exterior-place snapshot; an approved data intake does not confirm its proposed design.</summary>
    public sealed class PcgPlaceInfo
    {
        public string PlaceId { get; }
        public string Kind { get; }
        public SettlementScale Scale { get; }
        public SettlementDesignStatus Status { get; }
        public int CenterCell { get; }
        public string Revision { get; }
        public string SourceHash { get; }
        public string AppearanceGuid { get; }
        public bool RouteConnected { get; }
        public string Livelihood { get; }
        public string Heat { get; }
        public string Water { get; }
        public string Power { get; }
        /// <summary>Confirmed authored natural resource; distinct from the proposed heating equipment and regional climate.</summary>
        public PcgLocalGeothermalInfo Geothermal { get; }
        public IReadOnlyList<string> Food { get; }
        public IReadOnlyList<int> ReservedCells { get; }
        internal PcgSiteAppearance Appearance { get; }
        internal PcgPlaceInfo(PcgPlaceDocument.Place p,PcgSiteAppearance a,SettlementScale scale,SettlementDesignStatus status,string revision,string hash,PcgLocalGeothermalSource geothermal=null)
        {
            PlaceId=p.id;Kind=p.kind;Scale=scale;Status=status;CenterCell=p.centerCell;Revision=revision;SourceHash=hash;
            AppearanceGuid=p.appearance.guid;RouteConnected=p.route.connected;Appearance=a;
            Livelihood=p.proposed.livelihood;Heat=p.proposed.heat;Water=p.proposed.water;Power=p.proposed.power;
            Geothermal=geothermal?new PcgLocalGeothermalInfo(geothermal,a):null;
            Food=Array.AsReadOnly((p.proposed.food??new string[0]).ToArray());
            ReservedCells=Array.AsReadOnly(a.reservedCells.OrderBy(i=>i).ToArray());
        }
    }
}
