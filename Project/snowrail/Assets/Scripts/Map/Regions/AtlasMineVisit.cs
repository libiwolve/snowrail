using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public enum MineVisitPhase { Main, ClearSwitch, IntoMine, BackToMain }

    // A reversing visit anchored to the selected, traversable expedition route.
    // No generated track or expedition choice is changed by the local movement.
    internal sealed class AtlasMineVisit
    {
        readonly Vector3[] yard,inbound,outbound;
        public readonly float yardLength,clearAt,splitAt,inboundLength,availableFrom;
        AtlasMineVisit(Vector3[] main,AtlasMineSiding mine,int vertex,float split,float clear,float from){
            yard=main;yardLength=RegionAtlasPlan.Length(main);splitAt=split;clearAt=clear;availableFrom=from;
            inbound=main.Skip(vertex).Reverse().Concat(mine.points.Skip(1)).ToArray();
            outbound=inbound.Reverse().ToArray();inboundLength=RegionAtlasPlan.Length(inbound);
        }
        public static AtlasMineVisit From(RegionAtlasPlan plan,int[] choices,float carSpan,float bogie,float choiceLock){
            var mine=plan.mineSidings?.SingleOrDefault();if(mine==null)return null;
            var source=plan.RailLines().ElementAtOrDefault(mine.sourceLine);
            if(source==null||mine.sourceVertex<=0||mine.sourceVertex>=source.Length-1||mine.points==null||mine.points.Length<2)return null;
            bool selected=false;
            for(int k=0;k<plan.legs.Length;k++){
                var leg=plan.legs[k];
                selected|=ReferenceEquals(source,leg.approach)||ReferenceEquals(source,leg.Branch(choices[k]));
                if(leg.End(choices[k])!=AtlasRouteEnd.Through)break;
                selected|=ReferenceEquals(source,leg.departure)||ReferenceEquals(source,leg.connector);
            }
            if(!selected)return null;
            // Preserve the original departure-yard arc domain so existing mine saves still load.
            var main=mine.sourceLine==0?source:plan.Route(choices);int i=System.Array.FindIndex(main,p=>(p-source[mine.sourceVertex]).sqrMagnitude<.000001f);
            if(i<=0||i>=main.Length-1||Vector3.Distance(main[i],mine.points[0])>.01f||
                (main[i+1]-source[mine.sourceVertex+1]).sqrMagnitude>.000001f||
                // Discrete rail samples may deviate up to 20 degrees at a reversing turnout.
                Vector3.Dot((main[i]-main[i+1]).normalized,(mine.points[1]-main[i]).normalized)<Mathf.Cos(20*Mathf.Deg2Rad))return null;
            float split=RegionAtlasPlan.Length(main.Take(i+1).ToArray()),clear=split+carSpan+bogie+1;
            float nextFork=plan.DecisionArcs(choices).Where(a=>a>split).DefaultIfEmpty(float.PositiveInfinity).Min();
            if(clear>=RegionAtlasPlan.Length(main)-2-bogie||clear>=nextFork-choiceLock-.5f||
                RegionAtlasPlan.Length(mine.points)<carSpan+2*bogie+3)return null;
            // A branch mine only becomes available near its own turnout, after the preceding choice.
            float from=mine.sourceLine==0?0:Mathf.Max(split-20,plan.DecisionArcs(choices).Where(a=>a<split).DefaultIfEmpty(0).Max()+choiceLock);
            return new AtlasMineVisit(main,mine,i,split,clear,from);
        }
        public Vector3[] Line(MineVisitPhase phase)=>phase==MineVisitPhase.ClearSwitch?yard:phase==MineVisitPhase.IntoMine?inbound:outbound;
        public float Stop(MineVisitPhase phase)=>phase==MineVisitPhase.ClearSwitch?clearAt:phase==MineVisitPhase.IntoMine?inboundLength-2:inboundLength-yardLength+clearAt;
        public float StartInbound(float yardHead,float span)=>yardLength-yardHead+span;
        public float StartOutbound(float inboundHead,float span)=>inboundLength-inboundHead+span;
        public float Rejoin(float outboundHead)=>yardLength-inboundLength+outboundHead;
    }
}
