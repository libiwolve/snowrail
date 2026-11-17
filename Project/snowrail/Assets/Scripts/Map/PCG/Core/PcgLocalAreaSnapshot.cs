using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>Detached map facts for a requested hex neighbourhood. Not a travel permission or exploration layout.</summary>
    [Serializable]
    public sealed class PcgLocalAreaSnapshot
    {
        [SerializeField] int schemaVersion=2;
        [SerializeField] string radiationRevision, radiationScope="unavailable";
        [SerializeField] string areaId, terrainRevision, surfaceRevision, placeRevision, routeRevision, stopRevision;
        [SerializeField] int geographySeed, centerCell, radiusCells, missingCellCount;
        [SerializeField] float cellWidth;
        [SerializeField] Vector3 requestedWorld, groundWorld, mapOriginWorld, mapRightWorld, mapForwardWorld;
        [SerializeField] string rejection;
        [SerializeField] PcgAreaCell[] cells;
        [SerializeField] PcgAreaPlace[] places;
        [SerializeField] string[] unsupported={"radiation", "resourceDepletion", "finalTreeCoverage", "finalWaterFreezeState", "footpathReachability", "railOperations"};

        public int SchemaVersion=>schemaVersion;
        public string RadiationRevision=>radiationRevision;
        public string RadiationScope=>radiationScope;
        public string AreaId=>areaId;
        public string TerrainRevision=>terrainRevision;
        public string SurfaceRevision=>surfaceRevision;
        public string PlaceRevision=>placeRevision;
        public string RouteRevision=>routeRevision;
        public string StopRevision=>stopRevision;
        public int GeographySeed=>geographySeed;
        public int CenterCell=>centerCell;
        public int RadiusCells=>radiusCells;
        public int MissingCellCount=>missingCellCount;
        public float CellWidth=>cellWidth;
        public Vector3 RequestedWorld=>requestedWorld;
        public Vector3 GroundWorld=>groundWorld;
        public Vector3 MapOriginWorld=>mapOriginWorld;
        public Vector3 MapRightWorld=>mapRightWorld;
        public Vector3 MapForwardWorld=>mapForwardWorld;
        public string Rejection=>rejection;
        public IReadOnlyList<PcgAreaCell> Cells=>Array.AsReadOnly(cells);
        public IReadOnlyList<PcgAreaPlace> Places=>Array.AsReadOnly(places);
        public IReadOnlyList<string> Unsupported=>Array.AsReadOnly(unsupported);
        public string ToJson(bool pretty=false)=>JsonUtility.ToJson(this,pretty);

        internal PcgLocalAreaSnapshot(PcgWorldBootstrap boot,PcgLocationInfo location,int radius,
            IEnumerable<PcgAreaCell> samples,IEnumerable<PcgAreaPlace> nearbyPlaces)
        {
            terrainRevision=boot.world.mapSource.Revision;surfaceRevision=boot.Locations.SurfaceRevision;
            if(boot.localRadiation&&boot.localRadiation.enabled)
            {
                radiationRevision=boot.localRadiation.ContentFingerprint;radiationScope="authored-local-zone-only";
                unsupported=unsupported.Where(s=>s!="radiation").Concat(new[]{"radiationTransport", "waterContamination", "resourceUsability", "settlementSupplyAvailability"}).ToArray();
            }
            placeRevision=boot.expectedPlaceFingerprint;routeRevision=boot.expectedCurveHash;stopRevision=boot.expectedStopFingerprint;
            centerCell=location.CellId;radiusCells=radius;requestedWorld=location.RequestedWorld;groundWorld=location.GroundWorld;
            rejection=location.Rejection.ToString();cellWidth=boot.mapSystem.Data.CellW;
            mapOriginWorld=boot.mapSystem.Root.position;
            mapRightWorld=boot.mapSystem.Root.TransformVector(Vector3.right);mapForwardWorld=boot.mapSystem.Root.TransformVector(Vector3.forward);
            cells=samples.OrderBy(c=>c.CellId).ToArray();places=nearbyPlaces.OrderBy(p=>p.PlaceId,StringComparer.Ordinal).ToArray();
            missingCellCount=1+3*radius*(radius+1)-cells.Length;
            // A visit time, camera, knowledge state or position within the same hex never changes geographic randomness.
            areaId=terrainRevision+":"+centerCell+":hex-radius-"+radius;
            string hash=PcgPlaceSource.Hash(System.Text.Encoding.UTF8.GetBytes("map-area-v1:"+areaId));
            geographySeed=(int)(Convert.ToUInt32(hash.Substring(0,8),16)&0x7fffffffu);
        }
    }

    [Serializable]
    public sealed class PcgAreaCell
    {
        [SerializeField] int cellId,q,r,baseTerrainCode,climateIceClass;
        [SerializeField] Vector3 mapLocalCenter;
        [SerializeField] bool surfaceKnown,hasWater,isLake,isRiver,explored;
        [SerializeField] string terrain,region,biomeName,placeId;
        [SerializeField] string radiationBand="Unknown", radiationSourceId="";
        [SerializeField] float baseForestWeight;
        [SerializeField] int[] neighbours;
        [SerializeField] PcgAreaResource[] resources;
        public int CellId=>cellId;
        public string RadiationBand=>radiationBand;
        public string RadiationSourceId=>radiationSourceId;
        public int Q=>q;
        public int R=>r;
        public Vector3 MapLocalCenter=>mapLocalCenter;
        public bool SurfaceKnown=>surfaceKnown;
        public bool HasWater=>hasWater;
        public bool IsLake=>isLake;
        public bool IsRiver=>isRiver;
        public int BaseTerrainCode=>baseTerrainCode;
        public int ClimateIceClass=>climateIceClass;
        public float BaseForestWeight=>baseForestWeight;
        public bool Explored=>explored;
        public string Terrain=>terrain;
        public string Region=>region;
        public string BiomeName=>biomeName;
        public string PlaceId=>placeId;
        public IReadOnlyList<int> Neighbours=>Array.AsReadOnly(neighbours);
        public IReadOnlyList<PcgAreaResource> Resources=>Array.AsReadOnly(resources);
        internal PcgAreaCell(PcgMapSystem map,MapCell cell,string biome,PcgPlaceInfo place,PcgLocalRadiationProfile radiation=null)
        {
            cellId=cell.Index;var hex=map.HexOf(cellId);q=hex.Q;r=hex.R;
            surfaceKnown=map.TryGetLocalPosition(hex,out var position);
            mapLocalCenter=surfaceKnown?position:new Vector3(cell.X,0,cell.Z);
            if(radiation&&radiation.enabled)
            {
                radiationBand=radiation.AtMapLocal(new Vector3(cell.X,0,cell.Z)).ToString();radiationSourceId=radiation.sourceId;
            }
            baseTerrainCode=cell.Terrain;climateIceClass=cell.Ice;baseForestWeight=cell.Forest;
            hasWater=cell.HasWater;isLake=cell.IsLake;isRiver=cell.IsRiver&&!cell.IsLake;
            explored=map.IsExplored(hex);terrain=map.GetTerrain(hex).ToString();region=map.GetRegion(hex).ToString();
            biomeName=biome;placeId=place?.PlaceId??"";neighbours=cell.Neighbours.ToArray();
            var resourceList=new List<PcgAreaResource>();
            for(int i=0;i<map.Data.ResourceIds.Length;i++)
                if((cell.Resources&PcgResource.MaskOf(i))!=0)
                    resourceList.Add(new PcgAreaResource(map.Data.ResourceIds[i],i<8,PcgResource.AmountOf(cell,i)));
            resources=resourceList.ToArray();
        }
    }

    [Serializable]
    public sealed class PcgAreaResource
    {
        [SerializeField] string id;
        [SerializeField] bool initialAbundanceKnown;
        [SerializeField] int initialAbundance;
        public string Id=>id;
        public bool InitialAbundanceKnown=>initialAbundanceKnown;
        public int InitialAbundance=>initialAbundance;
        internal PcgAreaResource(string id,bool known,int amount)
        {this.id=id;initialAbundanceKnown=known;initialAbundance=amount;}
    }

    [Serializable]
    public sealed class PcgAreaPlace
    {
        [SerializeField] string placeId,kind,scale,designStatus,proposedLivelihood;
        [SerializeField] int centerCell;
        [SerializeField] Vector3 mapLocalCenter;
        [SerializeField] bool routeConnected;
        [SerializeField] int[] footprintCellsInArea,associatedCellsInArea;
        public string PlaceId=>placeId;
        public int CenterCell=>centerCell;
        public string Kind=>kind;
        public string Scale=>scale;
        public string DesignStatus=>designStatus;
        public string ProposedLivelihood=>proposedLivelihood;
        public Vector3 MapLocalCenter=>mapLocalCenter;
        public bool RouteConnected=>routeConnected;
        public IReadOnlyList<int> FootprintCellsInArea=>Array.AsReadOnly(footprintCellsInArea);
        public IReadOnlyList<int> AssociatedCellsInArea=>Array.AsReadOnly(associatedCellsInArea);
        internal PcgAreaPlace(PcgPlaceInfo place,HashSet<int> included,IEnumerable<PcgAreaCell> cells)
        {
            placeId=place.PlaceId;kind=place.Kind;scale=place.Scale.ToString();designStatus=place.Status.ToString();
            proposedLivelihood=place.Livelihood;centerCell=place.CenterCell;mapLocalCenter=place.Appearance.position;
            routeConnected=place.RouteConnected;footprintCellsInArea=place.ReservedCells.Where(included.Contains).OrderBy(i=>i).ToArray();
            associatedCellsInArea=cells.Where(c=>c.PlaceId==placeId).Select(c=>c.CellId).OrderBy(i=>i).ToArray();
        }
    }
}
