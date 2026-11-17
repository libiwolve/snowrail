using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Regions
{
    /// <summary>One local handoff of existing map facts, not player knowledge or generated exploration gameplay.</summary>
    [Serializable] public sealed class AtlasExplorationBundle
    {
        public string format="snowrail.atlas-exploration-bundle";
        public int schemaVersion=5;
        public string worldId,areaId;
        public PcgExplorationContext context;
        public AtlasForestContext forest;
        public AtlasFalloutContext fallout;
        public AtlasTraceContext traces;
        public AtlasRouteDamageContext routeDamage;
        // Null in legacy v1 means not captured, not that no sanctuary exists nearby.
        public AtlasSanctuaryContext sanctuary;
        // Null in v1/v2 means not captured. Empty v3 places means queried with no local trade site.
        public AtlasTradeContext trade;
        // Null before v4 means not captured. Contains roof, floor and bore separately.
        public AtlasTunnelContext tunnels;
        // Null before v5 means not captured, not that the network is intact.
        public AtlasNetworkDamageContext networkDamage;

        // A successful capture can still describe an unsuitable disembarkation point. Read context.MapEntrySuitable.
        public static bool TryCapture(RegionAtlasWorld world,Vector3 requested,int radius,Vector2 paperOrigin,
            Vector2 forward,float paperUnits,string contentRevision,int visitSeed,out AtlasExplorationBundle bundle,out string error)
        {
            bundle=null;
            if(!RegionAtlasExploration.TryCapture(world,requested,radius,paperOrigin,forward,paperUnits,
                contentRevision,visitSeed,out var area,out error))return false;
            var result=new AtlasExplorationBundle{worldId=world.Plan.worldId,areaId=area.Area.AreaId,context=area,
                forest=AtlasForestContext.Capture(world,area),fallout=AtlasFalloutContext.Capture(world,area),
                traces=AtlasTraceContext.Capture(world,area),routeDamage=AtlasRouteDamageContext.Capture(world,area),
                sanctuary=AtlasSanctuaryContext.Capture(world,area),trade=AtlasTradeContext.Capture(world,area),tunnels=AtlasTunnelContext.Capture(world,area),
                networkDamage=AtlasNetworkDamageContext.Capture(world,area)};
            result.Validate();bundle=result;return true;
        }

        public string ToJson(bool pretty=false){Validate();return JsonUtility.ToJson(this,pretty);}
        public static AtlasExplorationBundle FromJson(string json)
        {
            if(string.IsNullOrWhiteSpace(json))throw new ArgumentException("探险组合包JSON为空。");
            var result=JsonUtility.FromJson<AtlasExplorationBundle>(json);
            if(result==null)throw new ArgumentException("探险组合包JSON无对象。");
            // Unity creates an empty inline object even when an older JSON has no field.
            // Version 1 never captured sanctuary data; do not turn that absence into a query result.
            if(result.schemaVersion==1)result.sanctuary=null;
            if(result.schemaVersion<3)result.trade=null;
            if(result.schemaVersion<4)result.tunnels=null;
            if(result.schemaVersion<5)result.networkDamage=null;
            result.Validate();return result;
        }

        public void Validate()
        {
            if(format!="snowrail.atlas-exploration-bundle"||(schemaVersion<1||schemaVersion>5))
                throw new ArgumentException("不支持的探险组合包格式/版本。");
            if(context==null||forest==null||fallout==null||traces==null||routeDamage==null)
                throw new ArgumentException("探险组合包缺少必需上下文。");
            if(schemaVersion>=2&&sanctuary==null)throw new ArgumentException("v2探险组合包缺少桃花源上下文。");
            if(schemaVersion==1&&sanctuary!=null)throw new ArgumentException("包含桃花源的组合包必须使用v2。");
            if(schemaVersion>=3&&trade==null)throw new ArgumentException("v3探险组合包缺少贸易上下文。");
            if(schemaVersion<3&&trade!=null)throw new ArgumentException("包含贸易的组合包必须使用v3。");
            if(schemaVersion>=4&&tunnels==null)throw new ArgumentException("v4探险组合包缺少隧道上下文。");
            if(schemaVersion<4&&tunnels!=null)throw new ArgumentException("包含隧道上下文的组合包必须使用v4。");
            if(schemaVersion>=5&&networkDamage==null)throw new ArgumentException("v5探险组合包缺少网络断路上下文。");
            if(schemaVersion<5&&networkDamage!=null)throw new ArgumentException("包含网络断路的组合包必须使用v5。");
            context.Validate();
            networkDamage?.Validate(context.Area);
            if(worldId!=context.Area.TerrainRevision||areaId!=context.Area.AreaId)
                throw new ArgumentException("探险组合包与主快照身份不一致。");
            CheckHeader(forest.format,"snowrail.forest-context",forest.schemaVersion,forest.worldId,forest.areaId);
            CheckHeader(fallout.format,"snowrail.fallout-context",fallout.schemaVersion,fallout.worldId,fallout.areaId);
            CheckHeader(traces.format,"snowrail.trace-context",traces.schemaVersion,traces.worldId,traces.areaId);
            CheckHeader(routeDamage.format,"snowrail.route-damage-context",routeDamage.schemaVersion,routeDamage.worldId,routeDamage.areaId);
            CheckCells(forest.cells,c=>c.cellId);
            CheckCells(fallout.cells,c=>c.cellId);
            var places=context.Area.Places.Select(p=>p.PlaceId).ToHashSet();
            if(tunnels!=null){
                CheckHeader(tunnels.format,"snowrail.tunnel-context",tunnels.schemaVersion,tunnels.worldId,tunnels.areaId);
                CheckRecords(tunnels.tunnels,t=>t.id,t=>places.Contains(worldId+"/"+t.id));
                foreach(var t in tunnels.tunnels)if(t.path==null||t.path.Length<2||t.caps==null||t.footprint==null||t.caps.Length!=t.footprint.Length||!t.caps.Select(c=>c.cellId).SequenceEqual(t.footprint)||t.caps.Any(c=>c.outline==null||c.outline.Length<3||c.surface<c.underside||c.floor>c.surface))throw new ArgumentException("隧道上下文缺少一致的洞顶/地面与净空记录。");
            }
            if(trade!=null){
                CheckHeader(trade.format,"snowrail.trade-context",trade.schemaVersion,trade.worldId,trade.areaId);
                CheckRecords(trade.places,t=>t.siteId,t=>t.placeId==worldId+"/"+t.siteId&&places.Contains(t.placeId));
                foreach(var t in trade.places){
                    if(string.IsNullOrEmpty(t.commodity)||string.IsNullOrEmpty(t.role)||
                        t.sourceCells==null||t.haulCells==null||t.sourceCells.Any(i=>i<0)||t.haulCells.Any(i=>i<0)||
                        t.sourceCells.Distinct().Count()!=t.sourceCells.Length||
                        t.inventoryStatus!="Unknown"||t.partnerRouteStatus!="NotVerified")
                        throw new ArgumentException("贸易记录缺少来源、短驳或明确的未知能力边界。");
                }
            }
            CheckRecords(traces.traces,t=>t.id,t=>places.Contains(worldId+"/"+t.id));
            CheckRecords(fallout.supplyClosures,s=>s.siteId,s=>places.Contains(worldId+"/"+s.siteId));
            var cells=context.Area.Cells.Select(c=>c.CellId).ToHashSet();
            // Footprints remain complete records and may extend beyond this local capture.
            CheckRecords(routeDamage.damage,d=>d.id,d=>d.footprint!=null&&d.footprint.Any(cells.Contains));
            if(sanctuary!=null){
                CheckHeader(sanctuary.format,"snowrail.sanctuary-context",sanctuary.schemaVersion,sanctuary.worldId,sanctuary.areaId);
                var foodPlaces=context.Area.Places.Where(p=>p.Kind=="food-sanctuary").Select(p=>p.PlaceId).ToHashSet();
                CheckRecords(sanctuary.sanctuaries,s=>s.id,s=>foodPlaces.Contains(worldId+"/"+s.id));
                if(!foodPlaces.SetEquals(sanctuary.sanctuaries.Select(s=>worldId+"/"+s.id)))
                    throw new ArgumentException("桃花源上下文遗漏了主快照的粮谷地点。");
            }
        }

        void CheckHeader(string actual,string expected,int version,string world,string area)
        {
            if(actual!=expected||version!=1||world!=worldId||area!=areaId)
                throw new ArgumentException("附加上下文版本或世界/区域身份不一致："+expected);
        }
        void CheckCells<T>(T[] values,Func<T,int> id) where T:class
        {
            if(values==null||values.Any(v=>v==null))throw new ArgumentException("附加上下文缺少格子记录。");
            var ids=values.Select(id).ToHashSet();
            if(ids.Count!=values.Length||!ids.SetEquals(context.Area.Cells.Select(c=>c.CellId)))
                throw new ArgumentException("附加上下文格子必须与主快照一一对应。");
        }
        static void CheckRecords<T>(T[] values,Func<T,string> id,Func<T,bool> belongs) where T:class
        {
            if(values==null||values.Any(v=>v==null||string.IsNullOrEmpty(id(v))||!belongs(v))||
                values.Select(id).Distinct(StringComparer.Ordinal).Count()!=values.Length)
                throw new ArgumentException("附加上下文存在重复、缺失或不属于局部快照的地点记录。");
        }
    }
}
