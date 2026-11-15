using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public enum MineVisitPhase { Main, ClearSwitch, IntoMine, BackToMain }

    // Local working at the departure yard. All positions come from the two saved rails;
    // the expedition's own fork choices and direction stay intact throughout the visit.
    internal sealed class AtlasMineVisit
    {
        readonly Vector3[] yard,inbound,outbound;
        public readonly float yardLength,clearAt,splitAt,inboundLength;
        AtlasMineVisit(Vector3[] main,AtlasMineSiding mine,float split,float clear){
            yard=main;yardLength=RegionAtlasPlan.Length(main);splitAt=split;clearAt=clear;
            inbound=main.Skip(mine.sourceVertex).Reverse().Concat(mine.points.Skip(1)).ToArray();
            outbound=inbound.Reverse().ToArray();inboundLength=RegionAtlasPlan.Length(inbound);
        }
        public static AtlasMineVisit From(RegionAtlasPlan plan,float carSpan,float bogie,float choiceLock){
            var mine=plan.mineSidings?.FirstOrDefault(s=>s.sourceLine==0);if(mine==null)return null;
            var main=plan.legs[0].approach;int i=mine.sourceVertex;
            if(i<=0||i>=main.Length-1||mine.points==null||mine.points.Length<2||
                Vector3.Distance(main[i],mine.points[0])>.01f||
                Vector3.Dot((main[i-1]-main[i]).normalized,(mine.points[1]-main[i]).normalized)<.95f)return null;
            float split=RegionAtlasPlan.Length(main.Take(i+1).ToArray()),clear=split+carSpan+bogie+1;
            // All wheelsets clear the switch, with enough room left to choose the original fork.
            if(clear>=RegionAtlasPlan.Length(main)-choiceLock-.5f||
                RegionAtlasPlan.Length(mine.points)<carSpan+2*bogie+3)return null;
            return new AtlasMineVisit(main,mine,split,clear);
        }
        public Vector3[] Line(MineVisitPhase phase)=>phase==MineVisitPhase.ClearSwitch?yard:phase==MineVisitPhase.IntoMine?inbound:outbound;
        public float Stop(MineVisitPhase phase)=>phase==MineVisitPhase.ClearSwitch?clearAt:phase==MineVisitPhase.IntoMine?inboundLength-2:inboundLength-yardLength+clearAt;
        public float StartInbound(float yardHead,float span)=>yardLength-yardHead+span;
        public float StartOutbound(float inboundHead,float span)=>inboundLength-inboundHead+span;
        public float Rejoin(float outboundHead)=>yardLength-inboundLength+outboundHead;
    }
}
