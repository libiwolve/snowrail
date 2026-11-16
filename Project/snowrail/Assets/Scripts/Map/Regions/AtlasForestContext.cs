using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasForestCellContext
    {
        public int cellId;
        public float naturalForestWeight,patchMultiplier;
        public bool sandboxTree;
    }
    // Optional companion to the existing exploration context; keeps the v1 base-weight meaning intact.
    [Serializable] public sealed class AtlasForestContext
    {
        public string format="snowrail.forest-context";
        public int schemaVersion=1;
        public string worldId,areaId;
        public AtlasForestCellContext[] cells;
        public static AtlasForestContext Capture(RegionAtlasWorld world,PcgExplorationContext area){
            world.Initialize();area.Validate();var plan=world.Plan;
            if(area.Area.TerrainRevision!=plan.worldId)throw new ArgumentException("林团与探险区域来自不同世界");
            return new AtlasForestContext{worldId=plan.worldId,areaId=area.Area.AreaId,cells=area.Area.Cells.Select(c=>{
                if(!world.TryCell(c.MapLocalCenter,out _,out var fact))throw new InvalidOperationException("林团查询越界");
                return new AtlasForestCellContext{cellId=c.CellId,naturalForestWeight=plan.nature.cells[fact.natureCell].forest,
                    patchMultiplier=plan.ForestPatchFactor(c.MapLocalCenter,fact.biome),sandboxTree=fact.tree};
            }).ToArray()};
        }
        public string ToJson()=>JsonUtility.ToJson(this,true);
    }
}
