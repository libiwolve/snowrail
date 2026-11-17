using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Decide transport demand before routing it. District borders do not dictate junctions.
    public static class AtlasRailNetworkPlanner
    {
        sealed class Connection
        {
            public AtlasSite a,b;
            public Vector3[] points;
            public float length,cost;
            public string via;
            public string Key=>string.IsNullOrEmpty(via)?Pair(a.id,b.id):Pair(a.id,b.id)+"~"+via;
        }
        public static AtlasRailNetwork Build(RegionAtlasPlan plan,RegionRouteRules terrain,AtlasRailNetworkProfile rules)
        {
            if(!rules)throw new InvalidOperationException("缺少全图运输网络配置。");
            rules.Validate();terrain.Validate();
            var byId=plan.sites.ToDictionary(s=>s.id);
            var start=byId[plan.legs[0].startSiteId];var end=byId[plan.legs.Last().endSiteId];
            float width=plan.Width*plan.regionColumns,depth=plan.Depth*plan.regionRows;
            // Historic transport value uses existing natural supply and authored economic roles.
            // Size is deliberately absent: a productive village can outweigh a larger settlement.
            var values=plan.sites.Select(s=>{
                var v=new AtlasRailSiteValue{siteId=s.id,supply=s.supplyPotential*rules.supplyWeight,
                    fuel=s.livelihood=="coal"?rules.fuelBonus:0,
                    trade=!string.IsNullOrEmpty(s.fishTradeRole)||!string.IsNullOrEmpty(s.commodityTrade?.commodity)?rules.tradeBonus:0,
                    depot=s.majorFuelDepot?rules.majorDepotBonus:0};v.total=v.supply+v.fuel+v.trade+v.depot;return v;
            }).ToDictionary(v=>v.siteId);
            bool Important(AtlasSite s)=>values[s.id].total>=rules.minimumServiceValue;
            var military=new List<(AtlasImpact impact,AtlasSite origin,AtlasSite destination)>();
            if(rules.connectMilitaryThroughLines)foreach(var impact in plan.impacts){
                var origin=byId[impact.sourceSiteId];var direction=impact.position-origin.position;direction.y=0;direction.Normalize();
                var destination=plan.sites.Where(s=>s!=origin&&Horizontal(s.position,impact.position)>impact.radius+20)
                    .Where(s=>{var d=s.position-impact.position;d.y=0;return Vector3.Dot(d.normalized,direction)>.5f;})
                    .OrderBy(s=>Horizontal(s.position,impact.position)).ThenBy(s=>s.id,StringComparer.Ordinal).FirstOrDefault();
                if(destination==null)throw new InvalidOperationException("军事遗址另一侧没有合理的既有运输目的地，不能伪造孤立的断轨装饰。");
                military.Add((impact,origin,destination));
            }
            var served=plan.sites.Where(s=>Important(s)||s==start||s==end||military.Any(m=>m.origin==s||m.destination==s)).OrderBy(s=>s.id,StringComparer.Ordinal).ToArray();
            AtlasSite Hub(bool east){
                var candidates=served.Where(s=>Important(s)&&(east?s.position.x>=width*.5f:s.position.x<width*.5f));
                var hub=candidates.Where(s=>Mathf.Abs(s.position.x-width*.5f)<=width*rules.centralWidth)
                    .OrderBy(s=>Mathf.Abs(s.position.x-width*.5f)+Mathf.Abs(s.position.z-depth*.5f)*rules.centralLatitudeWeight-values[s.id].total*width*rules.hubValueWeight)
                    .ThenBy(s=>s.id,StringComparer.Ordinal).FirstOrDefault();
                if(hub==null)throw new InvalidOperationException("中央运输联系缺少已有高价值聚落；请调整枢纽范围或价值阈值，不自动新建聚落。");
                return hub;
            }
            var west=Hub(false);var eastHub=Hub(true);
            var cache=new Dictionary<string,Connection>();
            Connection Route(AtlasSite a,AtlasSite b){
                string key=Pair(a.id,b.id);if(cache.TryGetValue(key,out var found))return found;
                if(StringComparer.Ordinal.Compare(a.id,b.id)>0){var swap=a;a=b;b=swap;}
                var points=AtlasTransportPlanner.NetworkConnection(plan,terrain,a.railPosition,b.railPosition);
                float cost=0;for(int i=1;i<points.Length;i++){
                    float length=Vector3.Distance(points[i-1],points[i]);
                    cost+=length+12*Mathf.Abs(points[i].y-points[i-1].y)+(plan.nature.At(points[i]).Wet?8*length:0);
                }
                return cache[key]=new Connection{a=a,b=b,points=points,length=RegionAtlasPlan.Length(points),cost=cost};
            }
            var selected=new Dictionary<string,Connection>();var demands=new List<AtlasRailDemand>();var raw=new RawGraph();
            var components=served.ToDictionary(s=>s.id,s=>s.id);
            string Root(string id){while(components[id]!=id)id=components[id];return id;}
            void Add(Connection c,AtlasRailRole role,string reason){
                if(selected.ContainsKey(c.Key))return;
                selected.Add(c.Key,c);components[Root(c.b.id)]=Root(c.a.id);
                var d=new AtlasRailDemand{id="demand-"+c.Key,fromSiteId=c.a.id,toSiteId=c.b.id,role=role,reason=reason,length=c.length,constructionCost=c.cost};
                demands.Add(d);raw.Add(c.points,d.id,role);
            }
            var trunk=new[]{start,west,eastHub,end};
            for(int i=1;i<trunk.Length;i++)if(trunk[i-1]!=trunk[i])Add(Route(trunk[i-1],trunk[i]),AtlasRailRole.Trunk,"既有聚落间的横贯运输干线");
            foreach(var m in military){
                var before=AtlasTransportPlanner.NetworkConnection(plan,terrain,m.origin.railPosition,m.impact.position);
                var after=AtlasTransportPlanner.NetworkConnection(plan,terrain,m.impact.position,m.destination.railPosition);
                var points=before.Concat(after.Skip(1)).ToArray();float length=RegionAtlasPlan.Length(points);
                Add(new Connection{a=m.origin,b=m.destination,via=m.impact.id,points=points,length=length,cost=length},AtlasRailRole.Industrial,"战前军事设施供给线，继续通往遗址另一侧的既有聚落");
            }

            // A sparse candidate set avoids linking every place to every other place.
            var candidates=new Dictionary<string,Connection>();
            foreach(var a in served)foreach(var b in served.Where(b=>b!=a).OrderBy(b=>Horizontal(a.position,b.position)).ThenBy(b=>b.id,StringComparer.Ordinal).Take(rules.nearbyCandidates)){
                var c=Route(a,b);candidates[c.Key]=c;
            }
            float Rank(Connection c)=>c.cost*(c.a.livelihood!=c.b.livelihood?1-rules.complementaryLivelihoodBenefit:1);
            while(served.Select(s=>Root(s.id)).Distinct().Count()>1){
                var c=candidates.Values.Where(x=>Root(x.a.id)!=Root(x.b.id)).OrderBy(Rank).ThenBy(x=>x.Key,StringComparer.Ordinal).FirstOrDefault();
                if(c==null){
                    var pair=(from a in served from b in served where Root(a.id)!=Root(b.id)
                              orderby Horizontal(a.position,b.position),a.id,b.id select new{a,b}).First();
                    c=Route(pair.a,pair.b);candidates[c.Key]=c;
                }
                bool industrial=c.a.livelihood=="coal"||c.b.livelihood=="coal";
                Add(c,industrial?AtlasRailRole.Industrial:AtlasRailRole.Regional,industrial?"矿业燃料与聚落补给运输":"既有城镇的地区运输联系");
            }
            for(int n=0;n<rules.maximumLinks;n++){
                Connection best=null;float benefit=0;
                foreach(var c in candidates.Values.OrderBy(x=>x.Key,StringComparer.Ordinal)){
                    if(selected.ContainsKey(c.Key)||c.length<rules.minimumLinkLength)continue;
                    float old=raw.Distance(c.points[0],c.points.Last()),saved=old-c.length;
                    if(old<c.length*rules.minimumDetourRatio||saved<rules.minimumDistanceSaved)continue;
                    float score=saved/Rank(c);if(score>benefit){benefit=score;best=c;}
                }
                if(best==null)break;
                Add(best,AtlasRailRole.Link,"明显缩短已有运输绕行的有限联络线");
            }
            var network=raw.Export(plan,served,rules,demands);
            network.sourceWorldId=plan.worldId;network.startSiteId=start.id;network.endSiteId=end.id;network.westHubId=west.id;network.eastHubId=eastHub.id;
            network.unservedSiteIds=plan.sites.Where(s=>!served.Contains(s)).Select(s=>s.id).OrderBy(s=>s,StringComparer.Ordinal).ToArray();
            foreach(var v in values.Values)v.selected=served.Any(s=>s.id==v.siteId);
            network.siteValues=values.Values.OrderBy(v=>v.siteId,StringComparer.Ordinal).ToArray();
            SetEntry(plan,network,terrain);
            network.hazards=AtlasRailNetworkDamage.NuclearGaps(plan,network);
            return network;
        }
        public static void SetEntry(RegionAtlasPlan plan,AtlasRailNetwork network,RegionRouteRules rules){
            var start=network.nodes.Single(n=>n.siteId==network.startSiteId);
            var first=network.edges.Where(e=>e.fromNodeId==start.id||e.toNodeId==start.id).OrderBy(e=>e.role==AtlasRailRole.Trunk?0:1).ThenBy(e=>e.id,StringComparer.Ordinal).First();
            var line=AtlasNetworkNavigation.Orient(first,start.id);var heading=line[1]-line[0];heading.y=0;heading.Normalize();
            for(float length=rules.retreatClearance;length>=rules.stopBeforeGap+6;length-=1){
                var from=start.position-heading*length;
                if(!plan.Coordinates(from,out _,out _,out _)||!AtlasTransportPlanner.ClearsSettlements(plan,from,start.position))continue;
                network.entryLead=AtlasRailGeometry.RoundLimited(0,from,start.position);return;
            }
            // A station's radial platform offset may put the straight backward tangent inside town.
            // Reuse its established station-side entry and approach the new outgoing heading around it.
            var original=plan.legs[0].approach;
            var oldHeading=(original[1]-original[0]).normalized;
            for(float extension=rules.retreatClearance*.5f;extension>=0;extension-=1){
                var from=original[0]-oldHeading*extension;
                if(!plan.Coordinates(from,out _,out _,out _))continue;
                var curved=AtlasTransportPlanner.NetworkEntry(plan,rules,from,start.position,heading);
                if(RegionAtlasPlan.Length(curved)>=rules.stopBeforeGap+6&&curved.All(p=>plan.Coordinates(p,out _,out _,out _))){network.entryLead=curved;return;}
            }
            throw new InvalidOperationException("出发站缺少地图范围内完整编组的选路停车引线。");
        }
        static float Horizontal(Vector3 a,Vector3 b){a.y=b.y=0;return Vector3.Distance(a,b);}
        static string Pair(string a,string b)=>StringComparer.Ordinal.Compare(a,b)<0?a+"~"+b:b+"~"+a;
        static string PointKey(Vector3 p)=>Mathf.RoundToInt(p.x*1000)+","+Mathf.RoundToInt(p.y*1000)+","+Mathf.RoundToInt(p.z*1000);

        // Merge common A* cells into actual tracks, then retain only stations and junction nodes.
        sealed class RawGraph
        {
            sealed class Segment {public string a,b;public HashSet<string> demands=new HashSet<string>();public AtlasRailRole role;}
            readonly Dictionary<string,Vector3> positions=new Dictionary<string,Vector3>();
            readonly Dictionary<string,HashSet<string>> neighbours=new Dictionary<string,HashSet<string>>();
            readonly Dictionary<string,Segment> segments=new Dictionary<string,Segment>();
            public void Add(Vector3[] points,string demand,AtlasRailRole role){
                foreach(var p in points){string key=PointKey(p);positions[key]=p;if(!neighbours.ContainsKey(key))neighbours[key]=new HashSet<string>();}
                for(int i=1;i<points.Length;i++){
                    string a=PointKey(points[i-1]),b=PointKey(points[i]);if(a==b)continue;
                    neighbours[a].Add(b);neighbours[b].Add(a);string key=Pair(a,b);
                    if(!segments.TryGetValue(key,out var s))segments[key]=s=new Segment{a=a,b=b,role=role};
                    s.demands.Add(demand);s.role=(AtlasRailRole)Mathf.Min((int)s.role,(int)role);
                }
            }
            public float Distance(Vector3 from,Vector3 to){
                string start=PointKey(from),end=PointKey(to);var distance=new Dictionary<string,float>{{start,0}};
                var queue=new SortedSet<(float,string)>();queue.Add((0,start));
                while(queue.Count>0){var item=queue.Min;queue.Remove(item);float d=item.Item1;string at=item.Item2;if(d>distance[at])continue;if(at==end)return d;
                    foreach(string next in neighbours[at]){float value=d+Vector3.Distance(positions[at],positions[next]);if(distance.TryGetValue(next,out float previous)&&previous<=value)continue;distance[next]=value;queue.Add((value,next));}}
                return float.PositiveInfinity;
            }
            public AtlasRailNetwork Export(RegionAtlasPlan plan,AtlasSite[] served,AtlasRailNetworkProfile rules,List<AtlasRailDemand> demands){
                var station=served.ToDictionary(s=>PointKey(s.railPosition),s=>s.id);
                var anchors=neighbours.Keys.Where(k=>neighbours[k].Count!=2||station.ContainsKey(k)).ToHashSet();
                var visited=new HashSet<string>();var edges=new List<AtlasRailEdge>();
                foreach(string start in anchors.OrderBy(s=>s,StringComparer.Ordinal))foreach(string first in neighbours[start].OrderBy(s=>s,StringComparer.Ordinal)){
                    if(visited.Contains(Pair(start,first)))continue;
                    var points=new List<Vector3>{positions[start]};var owners=new HashSet<string>();var role=AtlasRailRole.Link;string previous=start,at=first;
                    while(true){
                        string key=Pair(previous,at);visited.Add(key);var segment=segments[key];owners.UnionWith(segment.demands);role=(AtlasRailRole)Mathf.Min((int)role,(int)segment.role);points.Add(positions[at]);
                        if(anchors.Contains(at))break;
                        string next=neighbours[at].First(x=>x!=previous);previous=at;at=next;
                    }
                    Vector3[] rounded=null;foreach(float cut in new[]{rules.maximumCurveCut,2f,0f}){
                        var trial=AtlasRailGeometry.RoundLimited(cut,points.ToArray());
                        if(Enumerable.Range(1,trial.Length-1).All(i=>AtlasTransportPlanner.ClearsSettlements(plan,trial[i-1],trial[i]))){rounded=trial;break;}
                    }
                    if(rounded==null)throw new InvalidOperationException("铁路网络曲线不能满足既有聚落净空。");
                    edges.Add(new AtlasRailEdge{id="edge-"+edges.Count,fromNodeId=start,toNodeId=at,role=role,points=rounded,demandIds=owners.OrderBy(s=>s,StringComparer.Ordinal).ToArray()});
                }
                if(visited.Count!=segments.Count)throw new InvalidOperationException("铁路网络存在未连接到车站的封闭环。");
                foreach(var d in demands)d.edgeIds=edges.Where(e=>e.demandIds.Contains(d.id)).Select(e=>e.id).ToArray();
                return new AtlasRailNetwork{nodes=anchors.OrderBy(k=>k,StringComparer.Ordinal).Select(k=>new AtlasRailNode{id=k,position=positions[k],siteId=station.TryGetValue(k,out var id)?id:null}).ToArray(),edges=edges.ToArray(),demands=demands.ToArray()};
            }
        }
    }
}
