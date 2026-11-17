using System;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    public static class PcgPlacePreparation
    {
        public static void Apply(PcgPlaceSource source,PcgWorldRecipe world,MapData map,IMapSurface surface,
            string curveHash,string stationHash,PcgLandscapeProfile landscape)
        {
            if(!source)return;
            if(surface==null || !ReferenceEquals(surface.Map,map))throw new InvalidOperationException("登记地点前必须准备同一份地表。");
            var places=source.Read(map,world.mapSource.Revision,curveHash,stationHash,
                landscape?PcgPlaceSource.Hash(landscape.deltaCsv.bytes):null);
            map.Layout.RegisterPlaces(places,map.Placement);
            // Surface locks are an immutable snapshot from before this registration. The new mask is for placement only.
            world.LoadFinalRail(map);
        }
    }
}
