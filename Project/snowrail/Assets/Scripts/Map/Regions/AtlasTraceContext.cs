using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasTraceContext
    {
        public string format="snowrail.trace-context";public int schemaVersion=1;
        public string worldId,areaId;
        public string status="AuthoredScenarioFromTerrainConditions";
        public string[] unsupported={"loot","enemies","survivors","quests","historicalSimulation","radiation"};
        public AtlasTrace[] traces;
        public static AtlasTraceContext Capture(RegionAtlasWorld world,PcgExplorationContext area)
        {
            world.Initialize();area.Validate();
            if(area.Area.TerrainRevision!=world.Plan.worldId)throw new ArgumentException("痕迹与探险区域不是同一个世界。");
            var ids=area.Area.Places.Select(p=>p.PlaceId).ToHashSet();
            var result=new AtlasTraceContext{worldId=world.Plan.worldId,areaId=area.Area.AreaId,
                traces=world.Plan.traces.Where(t=>ids.Contains(world.Plan.worldId+"/"+t.id)).ToArray()};
            // Exported records are independent of the saved authority.
            return JsonUtility.FromJson<AtlasTraceContext>(JsonUtility.ToJson(result));
        }
    }
}
