using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasSanctuaryContext
    {
        public string format="snowrail.sanctuary-context",worldId,areaId;
        public int schemaVersion=1;
        public AtlasSanctuary[] sanctuaries;
        public string[] unsupported={"cropYield","trade","survivors","heatSimulation","seasonalSunlight","footpathNavigation"};
        public static AtlasSanctuaryContext Capture(RegionAtlasWorld world,PcgExplorationContext area){
            world.Initialize();area.Validate();if(area.Area.TerrainRevision!=world.Plan.worldId)throw new ArgumentException("桃花源与局部地图版本不匹配。");
            var ids=area.Area.Places.Select(p=>p.PlaceId).ToHashSet();
            var result=new AtlasSanctuaryContext{worldId=world.Plan.worldId,areaId=area.Area.AreaId,
                sanctuaries=(world.Plan.sanctuaries??Array.Empty<AtlasSanctuary>()).Where(s=>ids.Contains(world.Plan.worldId+"/"+s.id)).ToArray()};
            return JsonUtility.FromJson<AtlasSanctuaryContext>(JsonUtility.ToJson(result));
        }
    }
}
