using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasTunnelContext
    {
        public string format="snowrail.tunnel-context";public int schemaVersion=1;public string worldId,areaId;
        public AtlasRailTunnel[] tunnels;
        public static AtlasTunnelContext Capture(RegionAtlasWorld world,PcgExplorationContext area){
            var ids=area.Area.Cells.Select(c=>c.CellId).ToHashSet();
            return new AtlasTunnelContext{worldId=world.Plan.worldId,areaId=area.Area.AreaId,tunnels=(world.Plan.tunnels??Array.Empty<AtlasRailTunnel>()).Where(t=>t.footprint.Any(ids.Contains)).Select(t=>JsonUtility.FromJson<AtlasRailTunnel>(JsonUtility.ToJson(t))).ToArray()};
        }
    }
}
