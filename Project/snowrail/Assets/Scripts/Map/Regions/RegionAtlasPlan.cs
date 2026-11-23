using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasRegion
    {
        public string id,name,country;public int index,x,z,seed;public Vector3 origin;
        public AtlasRegionalLandscape landscapeFacts;
    }
    [Serializable] public sealed class AtlasSite
    {
        public string id,name,scale,livelihood;public int regionIndex;public Vector3 position;public float radius;
        public Vector3 railPosition;public int natureCell,waterSource;public int[] resourceSources;
        public float suitability,supplyPotential;
        public bool supplemental,majorFuelDepot;
        // Explicit positive evidence only; missing/false does not establish abandonment.
        public bool inhabitedHousehold;
        public int coalSourceCount;
        public string fishTradeRole,tradePartnerId;public Vector3 tradeOffset;public float tradeYaw;
        public int[] fishHaulCells;
        public AtlasCommodityTrade commodityTrade;
        public int supplementalRailLine=-1;
    }
    [Serializable] public sealed class AtlasLeg
    {
        public string id;public int order;public Vector3 entry,exit,fork,merge;
        public string startSiteId,endSiteId,northSiteId,southSiteId,spurSiteId,northLabel,southLabel,spurLabel;
        public Vector3[] approach,north,south,departure,connector;
        public Vector3[] spur;
        public float northBreak=-1,southBreak=-1,spurBreak=-1,gapLength,stopBeforeGap;
        public Vector3 northBreakPosition,southBreakPosition,spurBreakPosition;
        public float forkArc;
        public Vector3[] Branch(int choice)=>choice==0?north:choice==1?south:choice==2?spur:throw new ArgumentOutOfRangeException(nameof(choice));
        public float BreakArc(int choice)=>choice==0?northBreak:choice==1?southBreak:choice==2?spurBreak:-1;
        public AtlasRouteEnd End(int choice)=>BreakArc(choice)>0?AtlasRouteEnd.BrokenTrack:choice==2?AtlasRouteEnd.Terminus:AtlasRouteEnd.Through;
        public Vector3[] DriveLine(int choice)=>End(choice)==AtlasRouteEnd.BrokenTrack?AtlasRailGeometry.Prefix(Branch(choice),BreakArc(choice)-gapLength*.5f-stopBeforeGap):Branch(choice);
    }
    [Serializable] public sealed class RegionAtlasPlan
    {
        public int version,seed,regionColumns,regionRows,cellColumns,cellRows;
        public float hexRadius;public string worldId;
        public float stationShoulderRelief;
        public AtlasSettlementFringeSettings settlementFringe;
        public AtlasForestPatchSettings forestPatches;
        public int forestPatchRevision;
        public int windEdgeRevision;public float windEdgeBearing;public AtlasWindEdgeRule windEdge;
        // Unity may construct missing nested records on old JSON; the explicit revision preserves old worlds.
        public float ForestPatchFactor(Vector3 position,int biome)=>forestPatchRevision>0&&forestPatches!=null?forestPatches.Factor(seed,position,biome):1;
        public float railCutClearance,railBedHalfWidth;
        public int railRibbonRevision;
        // Revision gates old JSON: Unity may instantiate an absent nested object.
        public int railNetworkRevision;
        public AtlasRailNetwork railNetwork;
        // Explicit optional bed support. Empty on existing worlds; does not alter natural ground facts.
        public string[] supportedRailEdges=Array.Empty<string>();
        public bool UsesRailNetwork=>railNetworkRevision>0;
        public AtlasOverpass[] overpasses=Array.Empty<AtlasOverpass>();
        public AtlasRailTunnel[] tunnels=Array.Empty<AtlasRailTunnel>();
        public AtlasMineSiding[] mineSidings=Array.Empty<AtlasMineSiding>();
        public AtlasIceFish[] iceFishing=Array.Empty<AtlasIceFish>();
        public AtlasRegion[] regions;public AtlasSite[] sites;public AtlasLeg[] legs;
        public AtlasNature nature;
        public AtlasSpring[] springs=Array.Empty<AtlasSpring>();
        public AtlasSanctuary[] sanctuaries=Array.Empty<AtlasSanctuary>();
        public AtlasImpact[] impacts=Array.Empty<AtlasImpact>();
        public AtlasReport[] reports=Array.Empty<AtlasReport>();
        public AtlasSettlementEdge[] settlementEdges=Array.Empty<AtlasSettlementEdge>();
        public AtlasTrace[] traces=Array.Empty<AtlasTrace>();
        public AtlasRouteDamage[] routeDamage=Array.Empty<AtlasRouteDamage>();
        public AtlasTurnout[] turnouts=Array.Empty<AtlasTurnout>();
        public AtlasLinePole[] linePoles=Array.Empty<AtlasLinePole>();
        public AtlasFallout fallout;
        // Optional authored opening districts; absent in existing everyday worlds.
        public SandboxOpeningLayout opening;
        public float Width=>cellColumns*Mathf.Sqrt(3)*hexRadius;
        public float Depth=>cellRows*1.5f*hexRadius;
        public Vector3 CellPosition(int index,int col,int row,float height)
        {
            var r=regions[index];return r.origin+new Vector3((col+.5f*(row&1))*Mathf.Sqrt(3)*hexRadius,height,row*1.5f*hexRadius);
        }
        public bool Coordinates(Vector3 world,out int region,out int col,out int row)
        {
            float aq=(world.x/Mathf.Sqrt(3)-world.z/3)/hexRadius,ar=world.z/(1.5f*hexRadius),ay=-aq-ar;
            int q=Mathf.RoundToInt(aq),r=Mathf.RoundToInt(ar),y=Mathf.RoundToInt(ay);
            float dx=Mathf.Abs(q-aq),dy=Mathf.Abs(y-ay),dz=Mathf.Abs(r-ar);
            if(dx>dy&&dx>dz)q=-y-r;else if(dy>dz)y=-q-r;else r=-q-y;
            int c=q+(r-(r&1))/2;region=-1;col=row=-1;
            if(c<0||c>=cellColumns*regionColumns||r<0||r>=cellRows*regionRows)return false;
            region=r/cellRows*regionColumns+c/cellColumns;col=c%cellColumns;row=r%cellRows;return true;
        }
        public string CellIdentity(int region,int col,int row)=>worldId+"/"+regions[region].id+"/"+col+","+row;
        public IEnumerable<Vector3[]> RailLines()
        {
            if(UsesRailNetwork){foreach(var line in AtlasNetworkJunctions.Lines(railNetwork))yield return line;yield break;}
            foreach(var l in legs){yield return l.approach;yield return l.north;yield return l.south;yield return l.spur;yield return l.departure;if(l.connector.Length>1)yield return l.connector;}
            if(mineSidings!=null)foreach(var s in mineSidings)yield return s.points;
        }
        public Vector3[] Route(bool[] choices)
            =>Route(choices.Select(n=>n?0:1).ToArray());
        public Vector3[] Route(int[] choices)
        {
            if(choices.Length!=legs.Length)throw new ArgumentException("远征路线选择数量不匹配。");
            var result=new List<Vector3>();for(int i=0;i<legs.Length;i++){
                var leg=legs[i];foreach(var line in new[]{leg.approach,leg.DriveLine(choices[i])})
                    foreach(var p in line)if(result.Count==0||(result[result.Count-1]-p).sqrMagnitude>.000001f)result.Add(p);
                if(leg.End(choices[i])!=AtlasRouteEnd.Through)break;
                foreach(var line in new[]{leg.departure,leg.connector})foreach(var p in line)if((result[result.Count-1]-p).sqrMagnitude>.000001f)result.Add(p);
            }return result.ToArray();
        }
        public float[] DecisionArcs(bool[] choices)
            =>DecisionArcs(choices.Select(n=>n?0:1).ToArray());
        public float[] DecisionArcs(int[] choices)
        {
            var arcs=Enumerable.Repeat(float.PositiveInfinity,legs.Length).ToArray();float prefix=0;
            for(int i=0;i<legs.Length;i++){var l=legs[i];arcs[i]=prefix+Length(l.approach);if(l.End(choices[i])!=AtlasRouteEnd.Through)break;prefix=arcs[i]+Length(l.Branch(choices[i]))+Length(l.departure)+Length(l.connector);}
            return arcs;
        }
        public int TerminatedLeg(int[] choices){for(int i=0;i<legs.Length;i++)if(legs[i].End(choices[i])!=AtlasRouteEnd.Through)return i;return -1;}
        public bool InRailGap(Vector3 p)
        {if(UsesRailNetwork)return AtlasRailNetworkDamage.Contains(railNetwork,p);
            foreach(var leg in legs)for(int choice=0;choice<3;choice++)if(leg.BreakArc(choice)>0){var center=choice==0?leg.northBreakPosition:choice==1?leg.southBreakPosition:leg.spurBreakPosition;
            if(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(center.x,center.z))<leg.gapLength*.5f)return true;}return false;}
        public static float Length(Vector3[] p){float s=0;for(int i=1;i<p.Length;i++)s+=Vector3.Distance(p[i-1],p[i]);return s;}
        public float ReferenceTravelDistance=>Length(legs[0].approach)-ClosestArc(legs[0].approach,sites.First(s=>s.id==legs[0].startSiteId).railPosition)+ClosestArc(legs[0].north,sites.First(s=>s.id==legs[0].northSiteId).railPosition);
        public static float ClosestArc(Vector3[] line,Vector3 position)
        {
            float best=float.MaxValue,arc=0,prefix=0;
            for(int i=1;i<line.Length;i++){var d=line[i]-line[i-1];float t=Mathf.Clamp01(Vector3.Dot(position-line[i-1],d)/Mathf.Max(.000001f,d.sqrMagnitude));
                float distance=(position-line[i-1]-d*t).sqrMagnitude;if(distance<best){best=distance;arc=prefix+t*d.magnitude;}prefix+=d.magnitude;}
            return arc;
        }
    }
    public static class AtlasRailGeometry
    {
        public static Vector3 At(Vector3[] line,float arc){for(int i=1;i<line.Length;i++){float d=Vector3.Distance(line[i-1],line[i]);if(arc<=d)return Vector3.Lerp(line[i-1],line[i],arc/d);arc-=d;}return line[line.Length-1];}
        public static Vector3[] Prefix(Vector3[] line,float length)
        {var points=new List<Vector3>{line[0]};for(int i=1;i<line.Length;i++){float d=Vector3.Distance(line[i-1],line[i]);if(d>=length){points.Add(Vector3.Lerp(line[i-1],line[i],length/d));break;}points.Add(line[i]);length-=d;}return points.ToArray();}
        public static Vector3[] Round(params Vector3[] controls)
            =>RoundLimited(16,controls);
        public static Vector3[] RoundLimited(float maximumCut,params Vector3[] controls)
        {
            var result=new List<Vector3>{controls[0]};
            Action<Vector3> line=end=>{var start=result[result.Count-1];int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(start,end)/.7f));for(int i=1;i<=steps;i++)result.Add(Vector3.Lerp(start,end,i/(float)steps));};
            for(int k=1;k<controls.Length-1;k++){
                var before=controls[k]-controls[k-1];var after=controls[k+1]-controls[k];
                if(Vector3.Dot(before.normalized,after.normalized)>.9999f){line(controls[k]);continue;}
                float cut=Mathf.Min(maximumCut,Mathf.Min(before.magnitude,after.magnitude)*.4f);
                if(cut<.0001f){line(controls[k]);continue;}
                var a=controls[k]-before.normalized*cut;var b=controls[k]+after.normalized*cut;line(a);
                int steps=Mathf.Max(8,Mathf.CeilToInt(cut*3));for(int i=1;i<=steps;i++){float t=i/(float)steps;result.Add((1-t)*(1-t)*a+2*(1-t)*t*controls[k]+t*t*b);}
            }line(controls[controls.Length-1]);return result.ToArray();
        }
    }
    public static class RegionAtlasPlanner
    {
        public static RegionAtlasPlan Build(RegionAtlasProfile p)
        {
            p.Validate();var plan=new RegionAtlasPlan{version=RegionAtlasProfile.Version,seed=p.seed,regionColumns=p.regionColumns,regionRows=p.regionRows,
                cellColumns=p.landscape.columns,cellRows=p.landscape.rows,hexRadius=p.landscape.hexRadius};
            plan.nature=AtlasNatureGenerator.Generate(p);
            plan.regions=new AtlasRegion[p.regionColumns*p.regionRows];
            for(int z=0;z<p.regionRows;z++)for(int x=0;x<p.regionColumns;x++){
                int i=z*p.regionColumns+x;var origin=new Vector3(x*p.Width,0,z*p.Depth);
                var facts=AtlasRegionalLandscape.Describe(plan.nature,x,z,plan.cellColumns/plan.nature.stride,plan.cellRows/plan.nature.stride,p.scenery);
                plan.regions[i]=new AtlasRegion{id="r"+x+"-"+z,index=i,x=x,z=z,seed=unchecked(p.seed+i*7919),name=facts.Name(p.scenery),landscapeFacts=facts,country="territory-"+(z/2),origin=origin};
            }
            AtlasSettlementPlanner.Populate(plan,p);
            AtlasTransportPlanner.Connect(plan,p);
            AtlasTracePlanner.Populate(plan,p);
            plan.springs=AtlasSpringPlanner.Select(plan,p);
            plan.sanctuaries=AtlasSanctuaryPlanner.Select(plan,p);
            plan.impacts=AtlasImpactPlanner.Select(plan,p);
            plan.routeDamage=AtlasRouteDamagePlanner.Select(plan);
            plan.reports=AtlasReportPlanner.Select(plan,p);
            AtlasFreightRemainsPlanner.Populate(plan,p);
            AtlasTracePlanner.PopulateAfterFixedPlaces(plan,p);
            AtlasSettlementExpansion.Populate(plan,p);
            plan.settlementEdges=AtlasSettlementEdges.Select(plan,p);
            // Grade unoccupied station margins after all fixed supports have been chosen.
            plan.stationShoulderRelief=p.nature.stationShoulderRelief;
            if(p.railEarthworks.enabledLayer){plan.railCutClearance=p.railEarthworks.clearance;plan.railBedHalfWidth=p.railEarthworks.bedHalfWidth;}
            plan.railRibbonRevision=1;
            plan.turnouts=AtlasTurnouts.Select(plan,p);
            plan.settlementFringe=p.settlementFringe.Snapshot();
            plan.forestPatches=p.forest.PatchSnapshot();
            plan.forestPatchRevision=plan.forestPatches==null?0:1;
            plan.linePoles=AtlasLinePoles.Select(plan,p);
            plan.fallout=AtlasFalloutRules.Build(plan,p);
            plan.overpasses=AtlasOverpassPlanner.Select(plan,p.overpasses);
            AtlasFishTrade.Populate(plan,p);
            AtlasSettlementExpansion.Populate(plan,p,true);
            AtlasMineSidings.Populate(plan,p);
            AtlasCoalTownYard.Populate(plan,p);
            if(p.forest.enabledLayer&&p.forest.windEdge.enabledLayer){
                plan.windEdgeRevision=1;plan.windEdgeBearing=p.scenery.snowBearing;
                plan.windEdge=JsonUtility.FromJson<AtlasWindEdgeRule>(JsonUtility.ToJson(p.forest.windEdge.rule));
            }
            plan.iceFishing=AtlasIceFishPlanner.Select(plan,p);
            AtlasCommodityTradePlanner.Populate(plan,p);
            AtlasTracePlanner.PopulateAfterSettlements(plan,p);
            AtlasTunnelPlanner.Populate(plan,p);
            return p.enableRailNetwork?AtlasNetworkAssembly.Build(plan,p):plan;
        }
    }
}
