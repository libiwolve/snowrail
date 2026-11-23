using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Regions
{
    /// <summary>Adapts regional facts to the existing exploration-context v1. Never generates exploration content.</summary>
    public static class RegionAtlasExploration
    {
        // Explicit v2 wire records keep the older bootstrap-dependent snapshot constructors untouched.
        [Serializable] sealed class AreaWire
        {
            public int schemaVersion=2;
            public string radiationRevision="",radiationScope="unavailable";
            public string areaId,terrainRevision,surfaceRevision,placeRevision,routeRevision,stopRevision;
            public int geographySeed,centerCell,radiusCells,missingCellCount;
            public float cellWidth;
            public Vector3 requestedWorld,groundWorld,mapOriginWorld=Vector3.zero,mapRightWorld=Vector3.right,mapForwardWorld=Vector3.forward;
            public string rejection;
            public CellWire[] cells;public PlaceWire[] places;
            public string[] unsupported={"radiation","waterContamination","resourceDepletion","settlementSupplyAvailability","footpathReachability","railOperations","iceLoadBearing","resourceYield"};
        }
        [Serializable] sealed class CellWire
        {
            public int cellId,q,r,baseTerrainCode=-1,climateIceClass=-1;
            public Vector3 mapLocalCenter;
            public bool surfaceKnown=true,hasWater,isLake,isRiver,explored;
            public string terrain,region,biomeName,placeId,radiationBand="Unknown",radiationSourceId="";
            public float baseForestWeight;
            public int[] neighbours;public PcgAreaResource[] resources=Array.Empty<PcgAreaResource>();
        }
        [Serializable] sealed class PlaceWire
        {
            public string placeId,kind="settlement",scale,designStatus="RegionalPrototype",proposedLivelihood;
            public int centerCell;public Vector3 mapLocalCenter;public bool routeConnected;
            public int[] footprintCellsInArea,associatedCellsInArea;
        }
        static readonly Vector2Int[] Directions={new Vector2Int(1,0),new Vector2Int(1,-1),new Vector2Int(0,-1),new Vector2Int(-1,0),new Vector2Int(-1,1),new Vector2Int(0,1)};

        public static bool TryCapture(RegionAtlasWorld world,Vector3 requested,int radius,Vector2 paperOrigin,
            Vector2 forward,float paperUnits,string contentRevision,int visitSeed,out PcgExplorationContext context,out string error)
        {
            context=null;
            if(!TryReadArea(world,requested,radius,out var area,out error))return false;
            context=PcgExplorationContext.Create(area,paperOrigin,forward,paperUnits,contentRevision,visitSeed);return true;
        }

        // Geography has no dependency on an exploration visit, paper projection or train stop.
        public static bool TryReadArea(RegionAtlasWorld world,Vector3 requested,int radius,out PcgLocalAreaSnapshot area,out string error)
            =>TryReadArea(world,requested,radius,false,out area,out error);

        internal const string FactsPending="RegionFactsPending";
        // Runtime discovery must wait for the normal incremental loader, including station dependencies.
        internal static bool TryReadArea(RegionAtlasWorld world,Vector3 requested,int radius,bool residentOnly,out PcgLocalAreaSnapshot area,out string error)
        {
            area=null;error=null;world.Initialize();var plan=world.Plan;
            RegionCell Sample(int ri,int c,int r)=>residentOnly
                ?world.TryResidentCell(ri,c,r,out var cell)?cell:null
                :world.LoadFacts(ri).cells[r*plan.cellColumns+c];
            if(!TryLocate(plan,requested,radius,out int centerRegion,out int col,out int row,out error))return false;
            int gr=plan.regions[centerRegion].z*plan.cellRows+row,gc=plan.regions[centerRegion].x*plan.cellColumns+col;
            int q=gc-(gr-(gr&1))/2;var cells=new List<CellWire>();
            var damagedCells=new Dictionary<string,List<int>>(StringComparer.Ordinal);
            for(int dr=-radius;dr<=radius;dr++)for(int dq=Mathf.Max(-radius,-dr-radius);dq<=Mathf.Min(radius,-dr+radius);dq++)
                if(TryAddress(plan,q+dq,gr+dr,out int ri,out int c,out int r,out int id)){
                    var fact=Sample(ri,c,r);if(fact==null){error=FactsPending;return false;}
                    var center=plan.CellPosition(ri,c,r,fact.height);
                    var neighbours=new List<int>();foreach(var direction in Directions)
                        if(TryAddress(plan,q+dq+direction.x,gr+dr+direction.y,out _,out _,out _,out int ni))neighbours.Add(ni);
                    bool rail=world.Field.RailDistance(center)<1&&AtlasTunnels.Cap(plan,ri,c,r)==null;
                    var radiation=AtlasFalloutRules.Read(plan,center,fact.natureCell,fact.water,out var radiationSource,out _);
                    var resources=new List<PcgAreaResource>();for(int resource=0;resource<plan.nature.resourceIds.Length;resource++)if((fact.resources&(1<<resource))!=0)
                        resources.Add(new PcgAreaResource(plan.nature.resourceIds[resource],false,0));
                    var gap=plan.UsesRailNetwork?AtlasRailNetworkDamage.At(plan.railNetwork,center):null;
                    var scar=gap?.id??fact.routeDamageId;
                    if(plan.UsesRailNetwork&&!string.IsNullOrEmpty(scar)){
                        if(!damagedCells.TryGetValue(scar,out var ids))damagedCells[scar]=ids=new List<int>();
                        ids.Add(id);
                    }
                    cells.Add(new CellWire{cellId=id,q=q+dq,r=gr+dr,mapLocalCenter=center,hasWater=fact.water,isLake=fact.water&&!fact.river,isRiver=fact.river,
                        radiationBand=radiation.ToString(),radiationSourceId=radiationSource,
                        baseTerrainCode=fact.terrain,climateIceClass=fact.ice,resources=resources.ToArray(),
                        explored=world.IsKnown(ri,c,r),terrain=fact.frozen?"Ice":fact.water?"Water":rail&&!(plan.UsesRailNetwork?gap!=null:plan.InRailGap(center))?"Rail":fact.terrain==0?"Mountain":fact.terrain==3?"Forest":"Snowfield",
                        region=string.IsNullOrEmpty(fact.siteId)&&string.IsNullOrEmpty(fact.sanctuaryId)?"Wilderness":"Settlement",biomeName=fact.biome>=0?plan.nature.biomeNames[fact.biome]:"水域",
                        placeId=FullOccupiedPlace(plan.worldId,fact,scar),baseForestWeight=plan.nature.cells[fact.natureCell].forest,neighbours=neighbours.ToArray()});
                }
            foreach(var turnout in plan.turnouts??Array.Empty<AtlasTurnout>()){
                var occupied=cells.FirstOrDefault(c=>c.cellId==turnout.centerCell);
                if(occupied!=null&&string.IsNullOrEmpty(occupied.placeId))occupied.placeId=plan.worldId+"/"+turnout.id;
            }
            foreach(var fish in plan.iceFishing??Array.Empty<AtlasIceFish>()){
                var cell=cells.FirstOrDefault(c=>c.cellId==fish.centerCell);
                if(cell!=null&&string.IsNullOrEmpty(cell.placeId))cell.placeId=plan.worldId+"/"+fish.id;
            }
            int centerId=gr*plan.regionColumns*plan.cellColumns+gc;var origin=cells.First(c=>c.cellId==centerId);
            var rejection=PcgLocationRejection.None;
            if(plan.tunnels!=null&&plan.tunnels.Any(t=>AtlasTunnels.InBore(t,requested)))rejection|=PcgLocationRejection.Tunnel;
            if(plan.overpasses!=null&&plan.overpasses.Any(b=>AtlasOverpassPlanner.OnDeck(b,requested)))rejection|=PcgLocationRejection.Bridge;
            if(origin.hasWater)rejection|=PcgLocationRejection.Water;
            if(!string.IsNullOrEmpty(origin.placeId))rejection|=PcgLocationRejection.Occupied;
            if(Mathf.Abs(requested.y-origin.mapLocalCenter.y)>4)rejection|=PcgLocationRejection.AboveOrBelowGround;
            foreach(var direction in Directions)if(TryAddress(plan,q+direction.x,gr+direction.y,out int ri,out int c,out int r,out _))
            {
                var fact=Sample(ri,c,r);if(fact==null){error=FactsPending;return false;}
                if(Mathf.Abs(fact.height-origin.mapLocalCenter.y)>plan.hexRadius)rejection|=PcgLocationRejection.GroundDiscontinuity;
            }
            var places=new List<PlaceWire>();
            foreach(var tunnel in plan.tunnels??Array.Empty<AtlasRailTunnel>()){
                var ids=cells.Where(c=>Array.BinarySearch(tunnel.footprint,c.cellId)>=0).Select(c=>c.cellId).ToArray();if(ids.Length==0)continue;
                int center=tunnel.footprint[tunnel.footprint.Length/2];
                places.Add(new PlaceWire{placeId=plan.worldId+"/"+tunnel.id,kind="rail-tunnel",scale="Micro",designStatus="RailBoreBelowHexSurface",proposedLivelihood="",centerCell=center,mapLocalCenter=(tunnel.start+tunnel.end)*.5f,routeConnected=true,footprintCellsInArea=ids,associatedCellsInArea=ids});
            }
            foreach(var turnout in plan.turnouts??Array.Empty<AtlasTurnout>()){
                var occupied=cells.FirstOrDefault(c=>c.cellId==turnout.centerCell);
                if(occupied==null)continue;
                var footprint=new[]{turnout.centerCell};
                places.Add(new PlaceWire{placeId=plan.worldId+"/"+turnout.id,kind="rail-switch-stand",scale="Micro",
                    designStatus="VisualRailEquipment",centerCell=turnout.centerCell,mapLocalCenter=turnout.position,
                    routeConnected=true,footprintCellsInArea=footprint,associatedCellsInArea=footprint,proposedLivelihood=""});
            }
            foreach(var fish in plan.iceFishing??Array.Empty<AtlasIceFish>()){
                if(!cells.Any(c=>c.placeId==plan.worldId+"/"+fish.id))continue;
                var ids=new[]{fish.centerCell};
                places.Add(new PlaceWire{placeId=plan.worldId+"/"+fish.id,kind="ice-fishing-work",scale="Micro",
                    designStatus="CutIceOpeningYieldAndLoadBearingUnknown",proposedLivelihood="fishing",centerCell=fish.centerCell,
                    mapLocalCenter=fish.position,routeConnected=false,footprintCellsInArea=ids,associatedCellsInArea=ids});
            }
            // Assign station associations after the occupancy decision. Open ground at a station
            // can name its town without becoming a reserved building site.
            foreach(var site in plan.sites.OrderBy(s=>s.id,StringComparer.Ordinal)){
                string id=plan.worldId+"/"+site.id;
                var footprint=cells.Where(c=>c.placeId==id).Select(c=>c.cellId).OrderBy(c=>c).ToArray();
                var line=AtlasStationAccess.ServingLine(plan,site.id);
                float reach=AtlasTracePlanner.Horizontal(site.position,site.railPosition)+4*plan.hexRadius;
                if(line!=null && cells.Any(c=>string.IsNullOrEmpty(c.placeId)&&AtlasTracePlanner.Horizontal(c.mapLocalCenter,site.position)<=reach)){
                    var entrance=AtlasStationAccess.Entrance(plan,site,line,Sample,out bool complete);
                    if(!complete){error=FactsPending;return false;}
                    foreach(var cell in cells)if(string.IsNullOrEmpty(cell.placeId)&&entrance.Contains(cell.cellId)){
                        cell.placeId=id;cell.region="Settlement";
                    }
                }
                var associated=cells.Where(c=>c.placeId==id).Select(c=>c.cellId).OrderBy(c=>c).ToArray();
                if(associated.Length==0)continue;
                plan.Coordinates(site.position,out int ri,out int c,out int r);int globalRow=plan.regions[ri].z*plan.cellRows+r,globalCol=plan.regions[ri].x*plan.cellColumns+c;
                places.Add(new PlaceWire{placeId=id,scale=site.scale,proposedLivelihood=site.livelihood,designStatus=AtlasFalloutRules.Closure(plan,site.id)!=null?"SupplySuspendedByLocalFallout":site.inhabitedHousehold?"InhabitedHouseholdInventoryUnknown":site.majorFuelDepot?"MajorCoalSourcePotentialInventoryUnknown":!string.IsNullOrEmpty(site.fishTradeRole)?site.fishTradeRole+"InventoryUnknown":site.commodityTrade!=null&&!string.IsNullOrEmpty(site.commodityTrade.commodity)?site.commodityTrade.commodity+"CollectionInventoryUnknown":"RegionalPrototype",centerCell=globalRow*plan.cellColumns*plan.regionColumns+globalCol,
                    mapLocalCenter=site.position,routeConnected=line!=null&&(plan.UsesRailNetwork||!site.supplemental||associated.Length>footprint.Length||(plan.mineSidings?.Any(s=>s.siteId==site.id)??false)),footprintCellsInArea=footprint,associatedCellsInArea=associated});
            }
            foreach(var trace in plan.traces){
                string id=plan.worldId+"/"+trace.id;var footprint=cells.Where(c=>c.placeId==id).Select(c=>c.cellId).ToArray();
                if(footprint.Length==0)continue;
                plan.Coordinates(trace.position,out int ri,out int cc,out int rr);
                int center=(plan.regions[ri].z*plan.cellRows+rr)*plan.regionColumns*plan.cellColumns+plan.regions[ri].x*plan.cellColumns+cc;
                places.Add(new PlaceWire{placeId=id,kind="human-trace",scale="Micro",designStatus="AuthoredScenario",proposedLivelihood="",
                    centerCell=center,mapLocalCenter=trace.position,routeConnected=plan.UsesRailNetwork&&plan.railNetwork.nodes.Any(n=>n.placeId==trace.id&&plan.railNetwork.edges.Any(e=>e.toNodeId==n.id||e.fromNodeId==n.id)),footprintCellsInArea=footprint,associatedCellsInArea=footprint});
            }
            if(plan.springs!=null)foreach(var s in plan.springs){
                string id=plan.worldId+"/"+s.id;var footprint=cells.Where(c=>c.placeId==id).Select(c=>c.cellId).ToArray();
                if(footprint.Length>0)places.Add(new PlaceWire{placeId=id,kind="hot-spring",scale="Landmark",designStatus="LocalGeothermalVent",
                    proposedLivelihood="",centerCell=s.centerCell,mapLocalCenter=s.position,routeConnected=false,footprintCellsInArea=footprint,associatedCellsInArea=footprint});
            }
            if(plan.sanctuaries!=null)foreach(var s in plan.sanctuaries){
                string id=plan.worldId+"/"+s.id;var footprint=cells.Where(c=>c.placeId==id).Select(c=>c.cellId).ToArray();
                // A narrow-pass capture can intersect the road without seeing the courtyard.
                // Keep that road as wilderness; an association is not a building footprint.
                bool onRoad=cells.Any(c=>Array.BinarySearch(s.roadCells,c.cellId)>=0);
                if(footprint.Length>0||onRoad)places.Add(new PlaceWire{placeId=id,kind="food-sanctuary",scale="Village",designStatus="LocalGeothermalFoodBasin",
                    proposedLivelihood="food-export",centerCell=s.centerCell,mapLocalCenter=s.position,routeConnected=false,footprintCellsInArea=footprint,
                    associatedCellsInArea=cells.Where(c=>Array.BinarySearch(s.modifiedCells,c.cellId)>=0).Select(c=>c.cellId).ToArray()});
            }
            if(plan.impacts!=null)foreach(var s in plan.impacts){
                string id=plan.worldId+"/"+s.id;var footprint=cells.Where(c=>c.placeId==id).Select(c=>c.cellId).ToArray();
                if(footprint.Length>0)places.Add(new PlaceWire{placeId=id,kind="impact-military-ruin",scale="Landmark",designStatus="AuthoredNuclearStrike",
                    proposedLivelihood="",centerCell=s.centerCell,mapLocalCenter=s.position,routeConnected=true,footprintCellsInArea=footprint,associatedCellsInArea=footprint});
            }
            foreach(var s in plan.reports??Array.Empty<AtlasReport>()){
                string id=plan.worldId+"/"+s.id;var footprint=cells.Where(c=>c.placeId==id).Select(c=>c.cellId).ToArray();
                if(footprint.Length>0)places.Add(new PlaceWire{placeId=id,kind="route-report",scale="Micro",designStatus="LocalMaintenanceRecord",
                    proposedLivelihood="route-information",centerCell=s.centerCell,mapLocalCenter=s.position,routeConnected=true,footprintCellsInArea=footprint,associatedCellsInArea=footprint});
            }
            string areaId=plan.worldId+":"+centerId+":hex-radius-"+radius;
            foreach(var d in plan.routeDamage??Array.Empty<AtlasRouteDamage>()){
                string id=plan.worldId+"/"+d.id;var footprint=cells.Where(c=>c.placeId==id).Select(c=>c.cellId).ToArray();
                if(footprint.Length>0)places.Add(new PlaceWire{placeId=id,kind="rail-damage",scale="Micro",designStatus="AuthoredDamageAtExistingRailClosure",
                    proposedLivelihood="",centerCell=d.centerCell,mapLocalCenter=d.position,routeConnected=true,footprintCellsInArea=footprint,
                    associatedCellsInArea=cells.Where(c=>Array.BinarySearch(d.footprint,c.cellId)>=0).Select(c=>c.cellId).ToArray()});
            }
            if(plan.UsesRailNetwork)foreach(var h in plan.railNetwork.hazards){
                if(!damagedCells.TryGetValue(h.id,out var ids))continue;
                var edge=plan.railNetwork.edges.Single(e=>e.id==h.edgeId);
                var point=AtlasRailGeometry.At(edge.points,(h.fromArc+h.toArc)*.5f);
                plan.Coordinates(point,out int ri,out int cc,out int rr);int center=(plan.regions[ri].z*plan.cellRows+rr)*plan.regionColumns*plan.cellColumns+plan.regions[ri].x*plan.cellColumns+cc;
                var footprint=ids.OrderBy(i=>i).ToArray();
                places.Add(new PlaceWire{placeId=plan.worldId+"/"+h.id,kind="rail-damage",scale="Micro",designStatus=h.kind==AtlasNetworkHazardKind.Cliff?"CliffEmbankmentLost":h.kind.ToString(),proposedLivelihood="",centerCell=center,mapLocalCenter=point,routeConnected=true,footprintCellsInArea=footprint,associatedCellsInArea=footprint});
            }
            var wire=new AreaWire{areaId=areaId,terrainRevision=plan.worldId,surfaceRevision=plan.worldId+"/surface-v1",placeRevision=plan.worldId+(plan.UsesRailNetwork?"/sites-v4":"/sites-v3"),
                routeRevision=plan.worldId+(plan.UsesRailNetwork?"/rails-v2":"/rails-v1"),stopRevision="unavailable",centerCell=centerId,radiusCells=radius,missingCellCount=1+3*radius*(radius+1)-cells.Count,
                geographySeed=StableSeed(areaId),cellWidth=Mathf.Sqrt(3)*plan.hexRadius,requestedWorld=requested,groundWorld=new Vector3(requested.x,origin.mapLocalCenter.y,requested.z),
                rejection=rejection.ToString(),cells=cells.OrderBy(c=>c.cellId).ToArray(),places=places.ToArray()};
            if(plan.fallout!=null){
                wire.radiationRevision=plan.worldId+"/fallout-v1";wire.radiationScope="static-local-fallout-and-water";
                wire.unsupported=wire.unsupported.Where(s=>s!="radiation").Concat(new[]{"dynamicRadiationTransport","radiationDose","waterAndSupplyRequireAtlasFalloutContext"}).ToArray();
            }
            area=JsonUtility.FromJson<PcgLocalAreaSnapshot>(JsonUtility.ToJson(wire));return true;
        }
        // Share occupied-cell precedence with live discovery. Station associations are not footprints.
        internal static string OccupiedPlace(RegionCell cell)=>!string.IsNullOrEmpty(cell.siteId)?cell.siteId:
            !string.IsNullOrEmpty(cell.traceId)?cell.traceId:!string.IsNullOrEmpty(cell.springId)?cell.springId:
            !string.IsNullOrEmpty(cell.sanctuaryId)?cell.sanctuaryId:!string.IsNullOrEmpty(cell.impactId)?cell.impactId:
            !string.IsNullOrEmpty(cell.reportId)?cell.reportId:null;
        static string FullOccupiedPlace(string worldId,RegionCell cell,string scar){var id=OccupiedPlace(cell)??scar;return string.IsNullOrEmpty(id)?"":worldId+"/"+id;}
        static int StableSeed(string text){unchecked{uint h=2166136261;foreach(char c in text)h=(h^c)*16777619;return (int)(h&0x7fffffff);}}
        internal static bool TryLocate(RegionAtlasPlan plan,Vector3 requested,int radius,out int centerRegion,out int col,out int row,out string error){
            centerRegion=col=row=-1;error=null;
            if(!Finite(requested)){error="InvalidPosition";return false;}
            if(radius<0||radius>PcgLocalAreaQuery.MaximumRadiusCells)throw new ArgumentOutOfRangeException(nameof(radius));
            if(!plan.Coordinates(requested,out centerRegion,out col,out row)){error="OutsideMap";return false;}
            return true;
        }
        static bool Finite(Vector3 p)=>!float.IsNaN(p.x)&&!float.IsNaN(p.y)&&!float.IsNaN(p.z)&&!float.IsInfinity(p.x)&&!float.IsInfinity(p.y)&&!float.IsInfinity(p.z);
        static bool TryAddress(RegionAtlasPlan plan,int q,int r,out int region,out int col,out int row,out int id)
        {
            int c=q+(r-(r&1))/2;int width=plan.cellColumns*plan.regionColumns;region=col=row=id=-1;
            if(c<0||r<0||c>=width||r>=plan.cellRows*plan.regionRows)return false;
            region=r/plan.cellRows*plan.regionColumns+c/plan.cellColumns;col=c%plan.cellColumns;row=r%plan.cellRows;id=r*width+c;return true;
        }
    }
}
