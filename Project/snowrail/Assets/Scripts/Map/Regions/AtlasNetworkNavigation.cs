using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasNetworkChoice
    {
        public string nodeId,incomingEdgeId,edgeId;
    }
    public enum AtlasNetworkEnd { Decision, Destination, Terminus, Obstruction }
    public sealed class AtlasNetworkDecision
    {
        public int index;
        public string nodeId,incomingEdgeId,selectedEdgeId;
        public string[] options;
        public float arc;
    }
    public sealed class AtlasNetworkRoute
    {
        public Vector3[] points;
        public AtlasNetworkDecision[] decisions;
        public AtlasNetworkEnd end;
        public string endNodeId,blockedEdgeId,hazardId;
        public float stopArc;
    }

    // Resolve only choices the player actually made. Unknown forks stop before the points;
    // hazards never steer the route automatically onto the safe alternative.
    public static class AtlasNetworkNavigation
    {
        public static AtlasNetworkRoute Build(AtlasRailNetwork network,IReadOnlyList<AtlasNetworkChoice> choices,float stopClearance)
        {
            if(network==null||network.nodes==null||network.edges==null||network.entryLead==null||network.entryLead.Length<2||choices==null||stopClearance<4)
                throw new ArgumentException("铁路网络或行程参数缺失。");
            var nodes=network.nodes.ToDictionary(n=>n.id);var edges=network.edges.ToDictionary(e=>e.id);
            var start=network.nodes.Single(n=>n.siteId==network.startSiteId);
            var goal=network.nodes.Single(n=>n.siteId==network.endSiteId);
            var incident=network.nodes.ToDictionary(n=>n.id,n=>network.edges.Where(e=>e.fromNodeId==n.id||e.toNodeId==n.id).OrderBy(e=>e.id,StringComparer.Ordinal).ToArray());
            if(Vector3.Distance(network.entryLead.Last(),start.position)>.001f)throw new InvalidOperationException("出发引线没有连接实际起点。");
            var points=new List<Vector3>(network.entryLead);
            var decisions=new List<AtlasNetworkDecision>();float arc=RegionAtlasPlan.Length(points.ToArray());
            string current=start.id,incoming=null;int used=0;
            AtlasNetworkRoute Finish(AtlasNetworkEnd end,string blocked=null,string hazard=null){
                if(used!=choices.Count)throw new InvalidOperationException("保存的选路顺序超出了当前实际可达线路。");
                float margin=end==AtlasNetworkEnd.Decision?stopClearance:2;
                return new AtlasNetworkRoute{points=points.ToArray(),decisions=decisions.ToArray(),end=end,endNodeId=current,blockedEdgeId=blocked,hazardId=hazard,stopArc=Mathf.Max(0,arc-margin)};
            }
            void Append(Vector3[] line){
                if(Vector3.Distance(points.Last(),line[0])>.001f)throw new InvalidOperationException("网络路线接缝不连续。");
                for(int i=1;i<line.Length;i++){arc+=Vector3.Distance(points.Last(),line[i]);points.Add(line[i]);}
            }
            int limit=(choices.Count+1)*(network.edges.Length+1);
            for(int step=0;step<limit;step++){
                if(current==goal.id)return Finish(AtlasNetworkEnd.Destination);
                var options=incident[current].Where(e=>e.id!=incoming).ToArray();
                if(options.Length==0)return Finish(AtlasNetworkEnd.Terminus);
                AtlasRailEdge selected;
                if(options.Length>1){
                    var decision=new AtlasNetworkDecision{index=used,nodeId=current,incomingEdgeId=incoming,options=options.Select(e=>e.id).ToArray(),arc=arc};decisions.Add(decision);
                    if(used==choices.Count)return Finish(AtlasNetworkEnd.Decision);
                    var choice=choices[used];
                    if(choice==null||choice.nodeId!=current||(choice.incomingEdgeId??"")!=(incoming??"")||!decision.options.Contains(choice.edgeId))
                        throw new InvalidOperationException("保存的路口/入线/出线与当前网络不匹配。");
                    decision.selectedEdgeId=choice.edgeId;used++;selected=edges[choice.edgeId];
                }else selected=options[0];
                if(incoming!=null){var turn=AtlasNetworkJunctions.Turn(network,current,incoming,selected.id);if(turn!=null)Append(turn);}
                var physical=AtlasNetworkJunctions.Edge(network,selected);
                var line=selected.fromNodeId==current?physical:physical.Reverse().ToArray();
                float length=RegionAtlasPlan.Length(selected.points),trim=AtlasNetworkJunctions.Cut(network,current);bool reverse=selected.toNodeId==current;
                var damage=(network.hazards??Array.Empty<AtlasNetworkHazard>()).Where(h=>h.edgeId==selected.id)
                    .Select(h=>new{h,from=(reverse?length-h.toArc:h.fromArc)-trim}).OrderBy(h=>h.from).FirstOrDefault();
                if(damage!=null){
                    float keep=damage.from-stopClearance+2;
                    if(keep<=2)throw new InvalidOperationException("危险区太靠近路口，缺少停车余量。");
                    Append(AtlasRailGeometry.Prefix(line,keep));return Finish(AtlasNetworkEnd.Obstruction,selected.id,damage.h.id);
                }
                Append(line);incoming=selected.id;current=selected.fromNodeId==current?selected.toNodeId:selected.fromNodeId;
            }
            throw new InvalidOperationException("网络出现无抉择的闭环，不能自动无限行驶。");
        }
        public static Vector3[] Orient(AtlasRailEdge edge,string from){
            if(edge.fromNodeId==from)return edge.points;
            if(edge.toNodeId!=from)throw new ArgumentException("铁路不与指定节点相连。");
            var result=(Vector3[])edge.points.Clone();Array.Reverse(result);return result;
        }
        public static List<AtlasNetworkChoice> Choose(IReadOnlyList<AtlasNetworkChoice> old,AtlasNetworkDecision decision,string edgeId){
            if(!decision.options.Contains(edgeId)||decision.index>old.Count)throw new ArgumentException("不是当前路口的可选线路。");
            var result=old.Take(decision.index).Select(c=>new AtlasNetworkChoice{nodeId=c.nodeId,incomingEdgeId=c.incomingEdgeId,edgeId=c.edgeId}).ToList();
            result.Add(new AtlasNetworkChoice{nodeId=decision.nodeId,incomingEdgeId=decision.incomingEdgeId,edgeId=edgeId});return result;
        }
        public static Vector3 ExitDirection(AtlasRailNetwork network,string nodeId,string edgeId){
            var edge=network.edges.Single(e=>e.id==edgeId);
            if(edge.fromNodeId!=nodeId&&edge.toNodeId!=nodeId)throw new ArgumentException("线路不属于此岔口。");
            bool forward=edge.fromNodeId==nodeId;float length=RegionAtlasPlan.Length(edge.points);
            float distance=Mathf.Min(length*.5f,AtlasNetworkJunctions.Cut(network,nodeId)+4);
            var origin=network.nodes.Single(n=>n.id==nodeId).position;
            var direction=AtlasRailGeometry.At(edge.points,forward?distance:length-distance)-origin;direction.y=0;
            return direction.normalized;
        }
        public static string Direction(RegionAtlasPlan plan,AtlasNetworkDecision decision,string edgeId,bool destinationKnown=false){
            var network=plan.railNetwork;var edge=network.edges.Single(e=>e.id==edgeId);
            var exit=ExitDirection(network,decision.nodeId,edgeId);
            int bearing=(Mathf.RoundToInt(Mathf.Atan2(exit.x,exit.z)*Mathf.Rad2Deg/45)+8)%8;
            string direction=new[]{"向北","向东北","向东","向东南","向南","向西南","向西","向西北"}[bearing];
            // Geometry establishes a bearing, not knowledge of the destination. Explicit reports may name it.
            if(!destinationKnown)return direction+"的铁路";
            var other=network.nodes.Single(n=>n.id==(edge.fromNodeId==decision.nodeId?edge.toNodeId:edge.fromNodeId));
            var site=plan.sites.FirstOrDefault(s=>s.id==other.siteId);
            var place=plan.traces.FirstOrDefault(t=>t.id==other.placeId);
            if(place!=null)return direction+" · "+place.name;
            return site==null?direction+"的铁路":direction+" · "+site.name+"方向";
        }
    }
}
