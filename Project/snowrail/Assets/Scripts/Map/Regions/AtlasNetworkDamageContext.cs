using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasNetworkDamageRecord
    {
        public string id,placeId,edgeId,sourceId,kind;
        // Arcs are along the saved pre-war edge, from its from-node towards its to-node.
        public float fromArc,toArc;
        public Vector3[] missingRailPath;
        public Vector3 fromOutward,toOutward;
        public bool potentiallyFatal;
        public int[] footprintCellsInArea;
    }

    // Local physical facts only. Never use this as the player's discovered route information.
    [Serializable] public sealed class AtlasNetworkDamageContext
    {
        public string format="snowrail.network-damage-context";
        public int schemaVersion=1;
        public string worldId,areaId,status;
        public AtlasNetworkDamageRecord[] damage;
        public string[] unsupported={"repairGameplay","fallingFailure","playerKnowledge","remainingRailReachability"};

        public static AtlasNetworkDamageContext Capture(RegionAtlasWorld world,PcgExplorationContext area){
            world.Initialize();area.Validate();var plan=world.Plan;
            if(area.Area.TerrainRevision!=plan.worldId)throw new ArgumentException("网络断路与区域不是同一个世界。");
            var places=area.Area.Places.ToDictionary(p=>p.PlaceId);
            var result=new AtlasNetworkDamageContext{worldId=plan.worldId,areaId=area.Area.AreaId,
                status=plan.UsesRailNetwork?"SavedNetworkClosures":"NotNetworkWorld",damage=Array.Empty<AtlasNetworkDamageRecord>()};
            if(plan.UsesRailNetwork)result.damage=plan.railNetwork.hazards.Where(h=>places.ContainsKey(plan.worldId+"/"+h.id)).Select(h=>{
                var edge=plan.railNetwork.edges.Single(e=>e.id==h.edgeId);
                var path=AtlasNetworkJunctions.Slice(edge.points,h.fromArc,h.toArc);
                return new AtlasNetworkDamageRecord{id=h.id,placeId=plan.worldId+"/"+h.id,edgeId=h.edgeId,sourceId=h.sourceId,
                    kind=h.kind.ToString(),fromArc=h.fromArc,toArc=h.toArc,missingRailPath=path,
                    fromOutward=Tangent(edge.points,h.fromArc,false),toOutward=Tangent(edge.points,h.toArc,true),
                    potentiallyFatal=h.potentiallyFatal,footprintCellsInArea=places[plan.worldId+"/"+h.id].FootprintCellsInArea.ToArray()};
            }).ToArray();
            // All coordinates and arrays are detached, including a full-length slice of an edge.
            return JsonUtility.FromJson<AtlasNetworkDamageContext>(JsonUtility.ToJson(result));
        }
        static Vector3 Tangent(Vector3[] line,float at,bool forward){
            float length=RegionAtlasPlan.Length(line);
            if(forward&&at<length)return (AtlasRailGeometry.At(line,Mathf.Min(length,at+.1f))-AtlasRailGeometry.At(line,at)).normalized;
            if(!forward&&at>0)return (AtlasRailGeometry.At(line,Mathf.Max(0,at-.1f))-AtlasRailGeometry.At(line,at)).normalized;
            return Vector3.zero; // No saved rail beyond this end; do not invent an extension.
        }

        public void Validate(PcgLocalAreaSnapshot area){
            if(format!="snowrail.network-damage-context"||schemaVersion!=1||worldId!=area.TerrainRevision||areaId!=area.AreaId||
                (status!="SavedNetworkClosures"&&status!="NotNetworkWorld")||damage==null||damage.Any(d=>d==null)||
                damage.Select(d=>d.id).Distinct(StringComparer.Ordinal).Count()!=damage.Length||
                (status=="NotNetworkWorld"&&damage.Length!=0))throw new ArgumentException("网络断路上下文身份或记录无效。");
            var places=area.Places.Where(p=>p.Kind=="rail-damage").ToDictionary(p=>p.PlaceId);
            foreach(var d in damage){
                if(string.IsNullOrEmpty(d.id)||d.placeId!=worldId+"/"+d.id||string.IsNullOrEmpty(d.edgeId)||string.IsNullOrEmpty(d.sourceId)||
                    !Enum.TryParse(d.kind,out AtlasNetworkHazardKind kind)||!Enum.IsDefined(typeof(AtlasNetworkHazardKind),kind)||
                    !Finite(d.fromArc)||!Finite(d.toArc)||d.fromArc<0||d.toArc<=d.fromArc||
                    d.missingRailPath==null||d.missingRailPath.Length<2||d.missingRailPath.Any(p=>!Finite(p))||
                    Mathf.Abs(RegionAtlasPlan.Length(d.missingRailPath)-(d.toArc-d.fromArc))>.05f||
                    !Direction(d.fromOutward)||!Direction(d.toOutward)||d.footprintCellsInArea==null||
                    !places.TryGetValue(d.placeId,out var place)||!d.footprintCellsInArea.SequenceEqual(place.FootprintCellsInArea))
                    throw new ArgumentException("网络断口缺少一致的位置、弧段或地点范围。");
            }
            if(status=="SavedNetworkClosures"&&!places.Keys.ToHashSet().SetEquals(damage.Select(d=>d.placeId)))
                throw new ArgumentException("网络断路详情遗漏了局部地点。");
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static bool Finite(Vector3 p)=>Finite(p.x)&&Finite(p.y)&&Finite(p.z);
        static bool Direction(Vector3 p)=>Finite(p)&&(p==Vector3.zero||Mathf.Abs(p.magnitude-1)<.001f);
    }
}
