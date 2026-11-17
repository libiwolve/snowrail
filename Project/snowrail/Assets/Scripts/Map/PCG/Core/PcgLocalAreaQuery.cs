using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Map.PCG
{
    /// <summary>Read only, on demand. Explicit radius avoids choosing an exploration world's scale for its consumer.</summary>
    public sealed class PcgLocalAreaQuery
    {
        public const int MaximumRadiusCells=32;
        readonly PcgWorldBootstrap world;
        internal PcgLocalAreaQuery(PcgWorldBootstrap world){this.world=world;}

        /// <summary>Map-side handoff; caller explicitly chooses extent, paper scale and content randomness.</summary>
        public PcgExplorationContext CaptureExploration(Vector3 requestedWorld,int radiusCells,
            Vector2 paperOrigin,Vector2 mapLocalForward,float paperUnitsPerMapUnit,string contentRevision,int visitSeed)
            => PcgExplorationContext.Create(Capture(requestedWorld,radiusCells),paperOrigin,mapLocalForward,
                paperUnitsPerMapUnit,contentRevision,visitSeed);

        public PcgLocalAreaSnapshot Capture(Vector3 requestedWorld,int radiusCells)
        {
            if(!world.IsReady||world.Locations==null)throw new InvalidOperationException("世界尚未就绪，不能读取局部地图。");
            if(radiusCells<0||radiusCells>MaximumRadiusCells)throw new ArgumentOutOfRangeException(nameof(radiusCells),"局部快照支持0–32圈六边格；范围由调用方明确指定。");
            var location=world.Locations.AtWorldPosition(requestedWorld);
            if(location.CellId<0)throw new ArgumentException("查询位置不在有效地图内："+location.Rejection,nameof(requestedWorld));
            var map=world.mapSystem;var center=map.HexOf(location.CellId);var ids=new HashSet<int>();
            // Axial hex disk, with real out-of-map cells omitted rather than replaced by snowfield.
            for(int dq=-radiusCells;dq<=radiusCells;dq++)
                for(int dr=Math.Max(-radiusCells,-dq-radiusCells);dr<=Math.Min(radiusCells,-dq+radiusCells);dr++)
                {
                    int id=map.IndexOf(new HexCoord(center.Q+dq,center.R+dr));if(id>=0)ids.Add(id);
                }
            var cells=new List<PcgAreaCell>();var places=new Dictionary<string,PcgPlaceInfo>(StringComparer.Ordinal);
            var rules=world.world.settings.biome.rules;
            foreach(int id in ids.OrderBy(i=>i))
            {
                var cell=map.Data.Cells[id];
                if(!map.Data.Layout.TryGetPlaceAtCell(id,out var place))map.TryGetPlatformPlace(id,out place);
                if(place!=null)places[place.PlaceId]=place;
                string biome=cell.Biome>=0&&cell.Biome<rules.Length?rules[cell.Biome]?.name:null;
                cells.Add(new PcgAreaCell(map,cell,biome??"unknown",place,world.localRadiation));
            }
            // A large settlement's occupied edge can intersect the area even when its center is far outside.
            foreach(var place in map.Data.Layout.Places)
                if(place.ReservedCells.Any(ids.Contains))places[place.PlaceId]=place;
            return new PcgLocalAreaSnapshot(world,location,radiusCells,cells,
                places.Values.Select(p=>new PcgAreaPlace(p,ids,cells)));
        }
    }
}
