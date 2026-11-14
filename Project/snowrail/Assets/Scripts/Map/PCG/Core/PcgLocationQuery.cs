using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.Map.PCG
{
    [Flags] public enum PcgLocationRejection
    { None=0, InvalidPosition=1, OutsideMap=2, Bridge=4, Water=8, Occupied=16, Steep=32, GroundDiscontinuity=64, AboveOrBelowGround=128, Tunnel=256 }

    /// <summary>Map suitability only. Does not approve train stopping, reveal fog, move objects or create exploration scenes.</summary>
    public sealed class PcgLocationInfo
    {
        public Vector3 RequestedWorld {get;internal set;}
        public Vector3 GroundWorld {get;internal set;}
        public int CellId {get;internal set;} = -1;
        public string WorldRevision {get;internal set;}
        public string SurfaceRevision {get;internal set;}
        public string StableId => CellId<0?null:WorldRevision+":"+CellId;
        public bool Explored {get;internal set;}
        public PcgPlaceInfo Place {get;internal set;}
        public SettlementInfo Settlement {get;internal set;}
        public PcgLocationRejection Rejection {get;internal set;}
        public bool CanRequestExploration => Rejection==PcgLocationRejection.None;
    }

    public sealed class PcgLocationQuery
    {
        readonly PcgMapSystem service;
        readonly PcgExplorationRules rules;
        readonly PcgLocationBridges bridges;
        readonly string revision,surfaceRevision;
        public string SurfaceRevision => surfaceRevision;
        readonly Dictionary<int,SettlementInfo> settlements=new Dictionary<int,SettlementInfo>();
        readonly IMapSurfaceGeometry geometry;
        readonly HashSet<int> tunnelCells;
        readonly Bounds[] accessObstacles;

        public PcgLocationQuery(PcgMapSystem service,PcgExplorationRules rules,PcgWorldRecipe world,RailCurveSource rail,string surfaceRevision,
            Bounds[] accessObstacles=null)
        {
            this.service=service;this.rules=rules;revision=world.mapSource.Revision;this.surfaceRevision=surfaceRevision;
            this.accessObstacles=(accessObstacles??Array.Empty<Bounds>()).ToArray();
            if(service?.Data?.Layout==null || !(service.Surface is IMapSurfaceGeometry))throw new InvalidOperationException("下车查询需要当前世界共同地表及布局。");
            geometry=(IMapSurfaceGeometry)service.Surface;
            tunnelCells=new HashSet<int>(service.Data.Layout.Railway.tunnels??new int[0]);
            bridges=new PcgLocationBridges(rules,world,rail,service.Data);
            if(service.Data.Settlements!=null)foreach(int id in service.Data.Settlements.SiteIds)
                if(service.Data.Settlements.TryGet(id,out var info))
                {
                    foreach(int cell in info.Footprint)settlements[cell]=info;
                    foreach(int cell in service.Data.Layout.ReservedFootprint(id))settlements[cell]=info;
                }
        }
        public PcgLocationInfo AtWorldPosition(Vector3 requested)
        {
            var result=new PcgLocationInfo{RequestedWorld=requested,WorldRevision=revision,SurfaceRevision=surfaceRevision};
            if(!Finite(requested)){result.Rejection=PcgLocationRejection.InvalidPosition;return result;}
            var p=service.Root.InverseTransformPoint(requested);
            if(!Finite(p)||!service.TryGetSurfaceCell(p.x,p.z,out int id,out float y)){result.Rejection=PcgLocationRejection.OutsideMap;return result;}
            var map=service.Data;
            result.CellId=id;result.GroundWorld=service.Root.TransformPoint(new Vector3(p.x,y,p.z));
            result.Explored=service.IsExplored(service.HexOf(id));
            if(!map.Layout.TryGetPlaceAtCell(id,out var place))service.TryGetPlatformPlace(id,out place);
            result.Place=place;
            settlements.TryGetValue(id,out var settlement);result.Settlement=settlement;
            float radius=rules.footprintRadius;
            if(Mathf.Abs(p.y-y)>rules.maximumGroundDistance)result.Rejection|=PcgLocationRejection.AboveOrBelowGround;
            if(bridges.Contains(new Vector2(p.x,p.z),radius))result.Rejection|=PcgLocationRejection.Bridge;
            // Conservative cell discs cover the complete requested footprint, including a narrow water edge.
            float reach=radius+map.CellW/Mathf.Sqrt(3);
            foreach(var cell in NearbyCells(p.x,p.z,reach))
            {
                if(FlatSquared(cell,p.x,p.z)>reach*reach)continue;
                if(cell.HasWater||cell.IsLake)result.Rejection|=PcgLocationRejection.Water;
                if(tunnelCells.Contains(cell.Index))result.Rejection|=PcgLocationRejection.Tunnel;
            }
            foreach(var site in map.Layout.Appearances)foreach(var zone in site.zones)
            {
                var b=zone.bounds;b.Expand(new Vector3(2*radius,0,2*radius));
                if(p.x>=b.min.x&&p.x<=b.max.x&&p.z>=b.min.z&&p.z<=b.max.z)result.Rejection|=PcgLocationRejection.Occupied;
            }
            if(map.Layout.IsSettlementCell(id)&&!map.Layout.IsCustomCell(id))result.Rejection|=PcgLocationRejection.Occupied;
            foreach(var obstacle in accessObstacles)
            {
                var b=obstacle;b.Expand(new Vector3(2*radius,0,2*radius));
                if(p.x>=b.min.x&&p.x<=b.max.x&&p.z>=b.min.z&&p.z<=b.max.z)result.Rejection|=PcgLocationRejection.Occupied;
            }
            var faces=new List<MapContinuousSurface.Triangle>();geometry.GetTriangles(new Rect(p.x-radius,p.z-radius,2*radius,2*radius),faces);
            float maxSlope=0;
            foreach(var face in faces)
            {
                var normal=Vector3.Cross(face.b-face.a,face.c-face.a).normalized;
                maxSlope=Mathf.Max(maxSlope,Mathf.Acos(Mathf.Clamp01(Mathf.Abs(normal.y)))*Mathf.Rad2Deg);
            }
            if(maxSlope>rules.maximumSlope)result.Rejection|=PcgLocationRejection.Steep;
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6,x=p.x+radius*Mathf.Cos(a),z=p.z+radius*Mathf.Sin(a);
                if(!geometry.TrySample(x,z,out float h)){result.Rejection|=PcgLocationRejection.OutsideMap;continue;}
                if(Mathf.Abs(h-y)>rules.maximumGroundStep)result.Rejection|=PcgLocationRejection.GroundDiscontinuity;
            }
            return result;
        }
        /// <summary>Independent suggestions only; no route/accessibility promise or relocation of the original request.</summary>
        public IReadOnlyList<PcgLocationInfo> NearbyAvailable(Vector3 requested)
        {
            var found=new List<PcgLocationInfo>();if(!Finite(requested))return found.AsReadOnly();
            var p=service.Root.InverseTransformPoint(requested);
            if(!Finite(p)||!geometry.TrySample(p.x,p.z,out _))return found.AsReadOnly();
            foreach(var cell in NearbyCells(p.x,p.z,rules.nearbyRadius).Where(c=>FlatSquared(c,p.x,p.z)<=rules.nearbyRadius*rules.nearbyRadius)
                .OrderBy(c=>FlatSquared(c,p.x,p.z)).ThenBy(c=>c.Index))
            {
                if(!geometry.TrySample(cell.X,cell.Z,out float y))continue;
                var candidate=AtWorldPosition(service.Root.TransformPoint(new Vector3(cell.X,y,cell.Z)));
                if(!candidate.CanRequestExploration)continue;
                found.Add(candidate);if(found.Count>=rules.nearbyCount)break;
            }
            return found.AsReadOnly();
        }
        IEnumerable<MapCell> NearbyCells(float x,float z,float reach)
        {
            var map=service.Data;float dz=map.CellW*Mathf.Sqrt(3)*.5f;
            int r0=Mathf.Max(0,Mathf.FloorToInt((z-reach-map.Cells[0].Z)/dz)),r1=Mathf.Min(map.Rows-1,Mathf.CeilToInt((z+reach-map.Cells[0].Z)/dz));
            for(int r=r0;r<=r1;r++)
            {
                float start=map.Cells[r*map.Cols].X;
                int c0=Mathf.Max(0,Mathf.FloorToInt((x-reach-start)/map.CellW)),c1=Mathf.Min(map.Cols-1,Mathf.CeilToInt((x+reach-start)/map.CellW));
                for(int c=c0;c<=c1;c++)yield return map.Cells[r*map.Cols+c];
            }
        }
        static float FlatSquared(MapCell c,float x,float z)=>(c.X-x)*(c.X-x)+(c.Z-z)*(c.Z-z);
        static bool Finite(Vector3 p)=>!(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)||float.IsInfinity(p.x)||float.IsInfinity(p.y)||float.IsInfinity(p.z));
    }
}
