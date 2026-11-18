using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasRouteDamageContext
    {
        public string format="snowrail.route-damage-context";public int schemaVersion=1;
        public string worldId,areaId,status="AuthoredDamageAtExistingRailClosure";
        public string[] unsupported={"repairGameplay","radiationSimulation","loot","damagePhysics"};
        public AtlasRouteDamage[] damage;
        public static AtlasRouteDamageContext Capture(RegionAtlasWorld world,PcgExplorationContext area){
            world.Initialize();area.Validate();
            if(area.Area.TerrainRevision!=world.Plan.worldId)throw new ArgumentException("断路和探险区域不是同一个世界。");
            var cells=area.Area.Cells.Select(c=>c.CellId).ToHashSet();
            // A blast footprint may also belong to the larger military landmark; retain both relations.
            var result=new AtlasRouteDamageContext{worldId=world.Plan.worldId,areaId=area.Area.AreaId,
                damage=(world.Plan.routeDamage??Array.Empty<AtlasRouteDamage>()).Where(d=>d.footprint.Any(cells.Contains)).ToArray()};
            return JsonUtility.FromJson<AtlasRouteDamageContext>(JsonUtility.ToJson(result));
        }
    }
}
