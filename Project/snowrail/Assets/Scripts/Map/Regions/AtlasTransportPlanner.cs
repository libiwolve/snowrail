using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasTransportPlanner
    {
        public static void Connect(RegionAtlasPlan plan,RegionAtlasProfile profile)
        {
            var sites=plan.sites.ToDictionary(s=>s.id);var nature=plan.nature;var rules=profile.routeRules;
            var industry=rules.westToEastExpedition?CoalWorkAreas(plan,profile):null;
            foreach(var leg in plan.legs){var start=sites[leg.startSiteId];var end=sites[leg.endSiteId];var north=sites[leg.northSiteId];var south=sites[leg.southSiteId];var spur=sites[leg.spurSiteId];
                var direction=end.railPosition-start.railPosition;direction.y=0;direction.Normalize();
                var startTangent=StationTangent(start,direction);var endTangent=StationTangent(end,direction);
                leg.entry=start.railPosition-startTangent*12;leg.fork=start.railPosition+startTangent*12;
                leg.merge=end.railPosition-endTangent*12;leg.exit=end.railPosition+endTangent*12;
                leg.approach=AtlasRailGeometry.Round(leg.entry,start.railPosition,leg.fork);
                leg.north=Through(plan,rules,leg,north,null,3,industry);
                // Secondary routes pay a cost for reusing the same corridor, rather than being drawn as a fixed oval.
                var avoided=new HashSet<int>(leg.north.Select(v=>nature.IndexAt(v)));
                var corridor=rules.alternateCorridorRings>0?AlternateCorridor(nature,avoided,rules.alternateCorridorRings,rules.corridorJunctionRadius,leg.fork,leg.merge,south.railPosition):avoided;
                float penalty=rules.alternateCorridorRings>0?rules.alternateCorridorCost:3;
                leg.south=Through(plan,rules,leg,south,corridor,penalty,industry);
                leg.spur=Path(plan,rules,leg.fork,spur.railPosition,avoided);
                leg.departure=AtlasRailGeometry.Round(leg.merge,end.railPosition,leg.exit);leg.connector=Array.Empty<Vector3>();
                leg.gapLength=profile.routeRules.gapLength;leg.stopBeforeGap=profile.routeRules.stopBeforeGap;
                leg.northLabel=north.name+"方向";leg.southLabel=south.name+"方向";leg.spurLabel=spur.name+"支线";
            }
            for(int i=0;i<plan.legs.Length-1;i++)plan.legs[i].connector=Path(plan,rules,plan.legs[i].exit,plan.legs[i+1].entry,industry,avoidanceCost:rules.industrialAvoidanceCost);
            // Change only the local approach to a through station or adjoining leg that doubles back.
            // Other transport corridors remain the same inputs to later water, ruin and trace placement.
            for(int i=0;i<plan.legs.Length;i++){
                var leg=plan.legs[i];var direction=leg.exit-leg.entry;
                leg.north=RepairStop(plan,rules,leg.north,sites[leg.northSiteId],direction);
                leg.south=RepairStop(plan,rules,leg.south,sites[leg.southSiteId],direction);
                if(leg.connector.Length>1){
                    var next=plan.legs[i+1];var connector=leg.connector;
                    if(Turn(connector[1]-connector[0],leg.exit-leg.merge)>=rules.reversalAngle)
                        connector=RepairDeparture(plan,rules,connector,leg.exit-leg.merge);
                    if(Turn(connector.Last()-connector[connector.Length-2],next.fork-next.entry)>=rules.reversalAngle){
                        Array.Reverse(connector);connector=RepairDeparture(plan,rules,connector,next.entry-next.fork);Array.Reverse(connector);
                    }
                    leg.connector=connector;
                }
            }
            // Destruction is a later overlay. It never generates resources or justifies the original settlement.
            foreach(var leg in plan.legs){
                if(Array.IndexOf(profile.routeRules.blockedNorthBlocks,leg.order)>=0)PlaceBreak(plan,leg,0,profile.routeRules.breakFraction);
                if(Array.IndexOf(profile.routeRules.blockedSouthBlocks,leg.order)>=0)PlaceBreak(plan,leg,1,profile.routeRules.breakFraction);
            }
        }
        static Vector3[] Through(RegionAtlasPlan plan,RegionRouteRules rules,AtlasLeg leg,AtlasSite station,HashSet<int> corridor,float penalty,HashSet<int> industry){
            var stop=station.railPosition;
            var approach=Path(plan,rules,leg.fork,stop,corridor,avoidanceCost:penalty);
            var exit=Path(plan,rules,stop,leg.merge,corridor,avoidanceCost:penalty);
            if(rules.stationExitRings==0)return Join(approach,exit);
            var cells=approach.Select(v=>plan.nature.IndexAt(v)).ToHashSet();
            float run=0;
            for(int i=1;i<exit.Length;i++){
                run=cells.Contains(plan.nature.IndexAt(exit[i]))?run+Vector3.Distance(exit[i-1],exit[i]):0;
                if(run<rules.stationRetraceLimit)continue;
                // Arrive and depart along the same station tangent; orient it toward the onward junction.
                // Route both sides of the platform independently of downstream destruction.
                var heading=StationTangent(station,leg.merge-stop);
                var region=plan.regions[station.regionIndex];
                var district=rules.stationExitStayInDistrict?new Rect((region.x/2)*2*plan.Width,(region.z/2)*2*plan.Depth,2*plan.Width,2*plan.Depth):(Rect?)null;
                approach=Path(plan,rules,leg.fork,stop,corridor,toHeading:heading,avoidanceCost:penalty,industrialArea:industry,district:district);
                var avoid=AlternateCorridor(plan.nature,approach.Select(v=>plan.nature.IndexAt(v)).ToHashSet(),rules.stationExitRings,rules.stationLeadLength*2,stop,leg.merge);
                if(corridor!=null)avoid.UnionWith(corridor);
                exit=Path(plan,rules,stop,leg.merge,avoid,fromHeading:heading,avoidanceCost:penalty,industrialArea:industry,district:district);
                break;
            }
            return Join(approach,exit);
        }
        static HashSet<int> AlternateCorridor(AtlasNature nature,HashSet<int> center,int rings,float junctionRadius,params Vector3[] junctions){
            var area=new HashSet<int>(center);var edge=new HashSet<int>(center);
            for(int ring=0;ring<rings;ring++){
                var next=new HashSet<int>();foreach(int id in edge)foreach(int neighbour in nature.cells[id].neighbours)
                    if(area.Add(neighbour))next.Add(neighbour);
                edge=next;
            }
            area.RemoveWhere(id=>junctions.Any(p=>AtlasTracePlanner.Horizontal(nature.cells[id].position,p)<junctionRadius));
            return area;
        }
        // Inter-district lines should prefer going around potential coal work yards.
        // Use the same natural ore sources and town-distance rule as the later yard placement.
        static HashSet<int> CoalWorkAreas(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var reserved=new HashSet<int>();
            if(!profile.mineSiding.enabledLayer||!profile.traces.enabled)return reserved;
            var rule=profile.traces.rules.FirstOrDefault(r=>r.condition==AtlasTraceCondition.CoalTownYard);
            int coal=Array.IndexOf(plan.nature.resourceIds,"coal");if(!rule||coal<0)return reserved;
            var towns=plan.sites.Where(s=>s.livelihood=="coal"&&(s.scale=="Town"||s.scale=="City")).ToArray();
            foreach(var c in plan.nature.cells){
                if(c.Wet||c.slope>rule.maximumSlope||!new[]{c.id}.Concat(c.neighbours).Any(id=>!plan.nature.cells[id].Wet&&(plan.nature.cells[id].resources&(1<<coal))!=0))continue;
                if(!towns.Any(s=>{float d=AtlasTracePlanner.Horizontal(s.position,c.position);return d>=rule.settlementDistance.x&&d<=rule.settlementDistance.y;}))continue;
                reserved.Add(c.id);foreach(int id in c.neighbours)reserved.Add(id);
            }
            return reserved;
        }
        static float Turn(Vector3 a,Vector3 b){a.y=b.y=0;return Vector3.Angle(a,b);}
        static Vector3[] RepairStop(RegionAtlasPlan p,RegionRouteRules cfg,Vector3[] line,AtlasSite site,Vector3 direction){
            int at=Array.IndexOf(line,site.railPosition);
            if(at<=0||at>=line.Length-1||Turn(line[at]-line[at-1],line[at+1]-line[at])<cfg.reversalAngle)return line;
            var heading=StationTangent(site,direction);
            var back=line.Take(at+1).Reverse().ToArray();var forward=line.Skip(at).ToArray();
            back=RepairDeparture(p,cfg,back,-heading);Array.Reverse(back);
            return Join(back,RepairDeparture(p,cfg,forward,heading));
        }
        static Vector3[] RepairDeparture(RegionAtlasPlan p,RegionRouteRules cfg,Vector3[] line,Vector3 heading){
            if(line.Length<3)throw new InvalidOperationException("原站口线路太短，无法接入通过曲线。");
            float arc=0;int j=1;while(j<line.Length-2&&arc<cfg.localRejoinDistance){arc+=Vector3.Distance(line[j-1],line[j]);j++;}
            var lead=Path(p,cfg,line[0],line[j],null,heading,(line[j+1]-line[j]).normalized);
            return AtlasStationArc.Fit(p,cfg,lead,heading,line[j+1]-line[j]).Concat(line.Skip(j+1)).ToArray();
        }
        static void PlaceBreak(RegionAtlasPlan plan,AtlasLeg leg,int choice,float fraction)
        {
            var line=leg.Branch(choice);float length=RegionAtlasPlan.Length(line),target=length*fraction;
            var protectedLines=plan.legs.SelectMany(l=>new[]{l.approach,l.departure,l.connector,l.spur,l.Branch(1-choice)}).Where(a=>a.Length>1).ToArray();
            for(int attempt=0;attempt<35;attempt++){float arc=target-attempt*4;if(arc<leg.gapLength+leg.stopBeforeGap+20)break;var p=AtlasRailGeometry.At(line,arc);
                if(plan.sites.Any(s=>Vector3.Distance(s.position,p)<s.radius+leg.gapLength))continue;
                if(protectedLines.Any(other=>Distance(other,p)<leg.gapLength+3))continue;
                if(choice==0){leg.northBreak=arc;leg.northBreakPosition=p;}else{leg.southBreak=arc;leg.southBreakPosition=p;}return;}
            // No isolated segment is available: keep the route intact instead of destroying both alternatives.
        }
        static float Distance(Vector3[] line,Vector3 p)=>Vector3.Distance(AtlasRailGeometry.At(line,RegionAtlasPlan.ClosestArc(line,p)),p);
        static Vector3[] Join(Vector3[] a,Vector3[] b)=>a.Concat(b.Skip(1)).ToArray();
        static Vector3 StationTangent(AtlasSite site,Vector3 direction)
        {
            var outward=site.railPosition-site.position;outward.y=0;
            var tangent=Vector3.Cross(Vector3.up,outward).normalized;
            return Vector3.Dot(tangent,direction)<0?-tangent:tangent;
        }
        public static bool ClearsSettlements(RegionAtlasPlan plan,Vector3 a,Vector3 b)
        {
            a.y=b.y=0;var delta=b-a;
            foreach(var site in plan.sites){
                var center=site.position;center.y=0;
                float t=Mathf.Clamp01(Vector3.Dot(center-a,delta)/Mathf.Max(.00001f,delta.sqrMagnitude));
                // Includes the rail bed and the poles alongside it, using the same site radius as the art and trees.
                if((center-a-t*delta).sqrMagnitude<(site.radius+2.8f)*(site.radius+2.8f))return false;
            }
            return true;
        }
        // Network planning uses the same terrain costs and settlement clearance as existing routes.
        // Unrounded controls let the network explicitly merge shared tracks before drawing curves.
        public static Vector3[] NetworkConnection(RegionAtlasPlan plan,RegionRouteRules rules,Vector3 from,Vector3 to)
            =>Path(plan,rules,from,to,null,round:false);
        public static Vector3[] NetworkConnection(RegionAtlasPlan plan,RegionRouteRules rules,Vector3 from,Vector3 to,Vector3 fromHeading,Vector3 toHeading,Func<Vector3,Vector3,bool> clearance)
            =>Path(plan,rules,from,to,null,fromHeading,toHeading,round:false,extraClearance:clearance);
        public static Vector3[] NetworkEntry(RegionAtlasPlan plan,RegionRouteRules rules,Vector3 from,Vector3 to,Vector3 heading)
            =>Path(plan,rules,from,to,null,toHeading:heading);
        public static Vector3[] NetworkAvoidingPlace(RegionAtlasPlan plan,RegionRouteRules rules,Vector3[] line,Vector3 center,float radius){
            bool Clear(Vector3 a,Vector3 b){a.y=b.y=center.y=0;var d=b-a;
                return Vector3.Distance(center,a+d*Mathf.Clamp01(Vector3.Dot(center-a,d)/Mathf.Max(.00001f,d.sqrMagnitude)))>=radius;}
            return Path(plan,rules,line[0],line[line.Length-1],null,extraClearance:Clear);
        }

        static Vector3[] Path(RegionAtlasPlan plan,RegionRouteRules rules,Vector3 from,Vector3 to,HashSet<int> avoided,Vector3 fromHeading=default,Vector3 toHeading=default,float avoidanceCost=3,HashSet<int> industrialArea=null,Rect? district=null,bool round=true,Func<Vector3,Vector3,bool> extraClearance=null)
        {
            // Station and junction headings belong to the route, not just the rendered track.
            // Reserve short tangent leads so two independent searches cannot turn back at a through stop.
            var originalFrom=from;var originalTo=to;
            float lead=rules.stationLeadLength;
            fromHeading.y=toHeading.y=0;fromHeading.Normalize();toHeading.Normalize();
            from+=fromHeading*lead;to-=toHeading*lead;
            if((fromHeading.sqrMagnitude>.5f&&!ClearsSettlements(plan,originalFrom,from))||(toHeading.sqrMagnitude>.5f&&!ClearsSettlements(plan,to,originalTo)))
                throw new InvalidOperationException("站口进出方向无法满足聚落净空。");
            var nature=plan.nature;int start=nature.IndexAt(from),goal=nature.IndexAt(to),count=nature.cells.Length;
            var cost=Enumerable.Repeat(float.PositiveInfinity,count).ToArray();var parent=Enumerable.Repeat(-1,count).ToArray();var open=new SortedSet<(float,int)>();var closed=new bool[count];
            Vector3 Position(int i)=>i==start?from:i==goal?to:nature.cells[i].position+Vector3.up*(nature.cells[i].Wet?1.4f:0);
            cost[start]=0;open.Add((0,start));
            while(open.Count>0){var item=open.Min;open.Remove(item);int i=item.Item2;if(closed[i])continue;closed[i]=true;if(i==goal)break;
                foreach(int j in nature.cells[i].neighbours){if(closed[j])continue;var cell=nature.cells[j];var a=Position(i);var b=Position(j);
                    if(district.HasValue&&!district.Value.Contains(new Vector2(b.x,b.z)))continue;
                    if(!ClearsSettlements(plan,a,b))continue;
                    if(extraClearance!=null&&!extraClearance(a,b))continue;
                    var horizontal=b-a;horizontal.y=0;horizontal.Normalize();
                    if(i==start&&fromHeading.sqrMagnitude>.5f&&Vector3.Dot(horizontal,fromHeading)<rules.minimumHeadingDot)continue;
                    if(j==goal&&toHeading.sqrMagnitude>.5f&&Vector3.Dot(horizontal,toHeading)<rules.minimumHeadingDot)continue;
                    float distance=Vector3.Distance(a,b);float grade=Mathf.Abs(a.y-b.y)/Mathf.Max(.01f,distance);
                    float next=cost[i]+distance*(1+grade*12+(cell.Wet?8:0)+(avoided!=null&&avoided.Contains(j)?avoidanceCost:0)+(industrialArea!=null&&industrialArea.Contains(j)?rules.industrialAvoidanceCost:0));
                    if(next>=cost[j])continue;cost[j]=next;parent[j]=i;open.Add((next+Vector3.Distance(cell.position,nature.cells[goal].position),j));}}
            if(start!=goal&&parent[goal]<0)throw new InvalidOperationException("无法连接自然选址的交通需求。");
            var points=new List<Vector3>();for(int at=goal;at>=0;at=parent[at]){points.Add(Position(at));if(at==start)break;}
            points.Reverse();points[0]=from;if(points.Count==1)points.Add(to);else points[points.Count-1]=to;
            if(fromHeading.sqrMagnitude>.5f)points.Insert(0,originalFrom);
            if(toHeading.sqrMagnitude>.5f)points.Add(originalTo);
            if(!round)return points.ToArray();
            foreach(float cut in new[]{16f,2f,.5f,0f}){
                var rounded=AtlasRailGeometry.RoundLimited(cut,points.ToArray());
                if(Enumerable.Range(1,rounded.Length-1).All(i=>ClearsSettlements(plan,rounded[i-1],rounded[i])&&(extraClearance==null||extraClearance(rounded[i-1],rounded[i]))))return rounded;
            }
            throw new InvalidOperationException("铁路连接不能满足聚落统一净空，请检查站口位置。");
        }
    }
}
