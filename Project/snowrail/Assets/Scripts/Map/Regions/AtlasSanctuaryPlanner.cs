using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasSanctuaryPlanner
    {
        static readonly Vector2Int[] Directions={new Vector2Int(1,0),new Vector2Int(1,-1),new Vector2Int(0,-1),new Vector2Int(-1,0),new Vector2Int(-1,1),new Vector2Int(0,1)};
        public static AtlasSanctuary[] Select(RegionAtlasPlan plan,RegionAtlasProfile profile,Action<string> diagnostics=null){
            var cfg=profile.sanctuary;if(!cfg.enabledLayer)return Array.Empty<AtlasSanctuary>();
            var field=new RegionAtlasField(plan,profile);var ranked=new List<(AtlasNaturalCell cell,int group,int enclosed,float score)>();
            foreach(var c in plan.nature.cells){
                if(c.Wet||c.waterDistance<3||c.waterDistance>8)continue;
                var p=c.position;
                if(!plan.Coordinates(p,out int ri,out int col,out int row))continue;
                if(col<cfg.outerRings+2||row<cfg.outerRings+2||col>plan.cellColumns-cfg.outerRings-3||row>plan.cellRows-cfg.outerRings-3)continue;
                if(plan.sites.Any(s=>Distance(p,s.position)<s.radius+30)||plan.traces.Any(t=>Distance(p,t.position)<t.radius+28))continue;
                float rail=NearestRail(plan,p);if(rail<cfg.minimumRailDistance||rail>cfg.maximumRailDistance)continue;
                var ring=Enumerable.Range(0,12).Select(_=>float.NegativeInfinity).ToArray();
                foreach(var n in plan.nature.cells){float d=Distance(n.position,p);if(d<18||d>32)continue;
                    float a=Mathf.Repeat(Mathf.Atan2(n.position.z-p.z,n.position.x-p.x)*Mathf.Rad2Deg,360);
                    int sector=Mathf.Min(11,(int)(a/30));ring[sector]=Mathf.Max(ring[sector],n.bed);}
                int enclosed=ring.Count(y=>y>=c.bed+cfg.naturalRidgeRise);if(enclosed<cfg.minimumEnclosedSectors)continue;
                int group=plan.regions[ri].z/2*(plan.regionColumns/2)+plan.regions[ri].x/2;
                ranked.Add((c,group,enclosed,enclosed+ring.OrderBy(y=>y).Skip(3).Average(y=>y-c.bed)*.25f-rail*.008f));
            }
            foreach(var c in ranked.OrderBy(c=>c.group).ThenByDescending(c=>c.score).ThenBy(c=>c.cell.id)){
                var result=Fit(plan,profile,field,c.cell,c.enclosed,diagnostics);if(result!=null)return new[]{result};
            }
            return Array.Empty<AtlasSanctuary>();
        }
        static AtlasSanctuary Fit(RegionAtlasPlan plan,RegionAtlasProfile profile,RegionAtlasField field,AtlasNaturalCell source,int enclosed,Action<string> diagnostics){
            AtlasSanctuary Reject(string reason){diagnostics?.Invoke(source.id+": "+reason);return null;}
            var cfg=profile.sanctuary;plan.Coordinates(source.position,out int ri,out int col,out int row);
            int cq=col-(row-(row&1))/2,width=plan.cellColumns*plan.regionColumns;
            var patch=new SortedDictionary<int,(Vector2Int hex,Vector3 p,float old)>();
            int Id(int c,int r)=>(plan.regions[ri].z*plan.cellRows+r)*width+plan.regions[ri].x*plan.cellColumns+c;
            for(int dr=-cfg.outerRings;dr<=cfg.outerRings;dr++)for(int dq=Mathf.Max(-cfg.outerRings,-dr-cfg.outerRings);dq<=Mathf.Min(cfg.outerRings,-dr+cfg.outerRings);dq++){
                int r=row+dr,c=cq+dq+(r-(r&1))/2;var fact=field.Sample(ri,c,r);var p=plan.CellPosition(ri,c,r,fact.height);
                if(fact.water||!string.IsNullOrEmpty(fact.siteId)||!string.IsNullOrEmpty(fact.traceId)||field.RailDistance(p)<8||plan.InRailGap(p))return Reject("footprint obstruction/water");
                patch.Add(Id(c,r),(new Vector2Int(dq,dr),p,fact.height));
            }
            var interior=patch.Where(k=>Radius(k.Value.hex)<=cfg.terraceRings).ToArray();
            float interiorRelief=interior.Max(k=>k.Value.old)-interior.Min(k=>k.Value.old);
            if(interiorRelief>cfg.maximumInteriorRelief)return Reject("interior relief="+interiorRelief);
            float floor=interior.Average(k=>k.Value.old)-cfg.basinFloorInset;var center=plan.CellPosition(ri,col,row,floor);
            var water=plan.nature.cells.Where(c=>c.Wet&&Distance(c.position,center)<=cfg.maximumWaterDistance).OrderBy(c=>Distance(c.position,center)).FirstOrDefault();
            if(water==null)return Reject("water out of reach");
            foreach(int direction in Enumerable.Range(0,6).OrderBy(d=>{
                var hex=Rotate(new Vector2Int(cfg.outerRings,-2),d);return patch.First(k=>k.Value.hex==hex).Value.old;
            })){
                var route=new List<Vector2Int>();int bend=cfg.terraceRings+1;
                for(int i=0;i<=bend;i++)route.Add(new Vector2Int(i,0));
                route.Add(new Vector2Int(bend,-1));route.Add(new Vector2Int(bend,-2));
                for(int i=bend+1;i<=cfg.outerRings;i++)route.Add(new Vector2Int(i,-2));
                var road=route.Select(v=>Rotate(v,direction)).ToArray();var roadSet=road.ToHashSet();
                float endHeight=patch.First(k=>k.Value.hex==road.Last()).Value.old;
                var heights=new Dictionary<int,float>();float maxEdit=0;
                foreach(var k in patch){int radius=Radius(k.Value.hex);float original=k.Value.old,y=original;
                    float crest=cfg.terraceRings+3;
                    // Inherited mountain relief and broad deterministic variation break the artificial concentric terraces.
                    float variation=(Mathf.PerlinNoise(k.Value.p.x*.13f+plan.seed%97,k.Value.p.z*.13f)-.5f)*2*cfg.ridgeVariation;
                    float peak=Mathf.Min(floor+cfg.ridgeRise+variation+Mathf.Max(0,original-floor)*.2f,original+cfg.maximumEarthwork);
                    peak=Mathf.Max(floor+cfg.ridgeRise-2,peak);
                    if(radius<=cfg.terraceRings)y=floor;
                    else if(radius<=crest)y=Mathf.Max(original,Mathf.Lerp(floor,peak,(radius-cfg.terraceRings)/(crest-cfg.terraceRings)));
                    else y=Mathf.Lerp(Mathf.Max(original,peak),original,(radius-crest)/(cfg.outerRings-crest));
                    if(roadSet.Contains(k.Value.hex))y=Mathf.Lerp(floor,endHeight,Mathf.Clamp01((radius-cfg.terraceRings)/(float)(cfg.outerRings-cfg.terraceRings)));
                    heights[k.Key]=y;maxEdit=Mathf.Max(maxEdit,Mathf.Abs(y-original));
                }
                if(maxEdit>cfg.maximumEarthwork){diagnostics?.Invoke(source.id+": earthwork="+maxEdit);continue;}
                var pathIds=road.Select(v=>patch.Single(k=>k.Value.hex==v).Key).ToArray();
                if(Enumerable.Range(1,pathIds.Length-1).Any(i=>Mathf.Abs(heights[pathIds[i]]-heights[pathIds[i-1]])>1.5f)){
                    diagnostics?.Invoke(source.id+": path steps too high");continue;
                }
                var sun=cfg.sunlightDirection.normalized;bool lit=true;
                for(float t=2;t<90;t+=2){var p=center+Vector3.up*.6f+sun*t;float h=field.HeightAt(p);
                    if(plan.Coordinates(p,out int i,out int c,out int r)&&i==ri&&heights.TryGetValue(Id(c,r),out float changed))h=changed;
                    if(h>p.y){lit=false;break;}}
                if(!lit){diagnostics?.Invoke(source.id+": sunlight blocked");continue;}
                var roadIds=road.Select(v=>patch.Single(k=>k.Value.hex==v).Key).ToArray();
                Vector3 Position(int id){var p=patch[id].p;p.y=heights[id];return p;}
                int entrance=roadIds.First(id=>Radius(patch[id].hex)==cfg.terraceRings+3);
                var sanctuary=new AtlasSanctuary{id="food-sanctuary-"+source.id,regionIndex=ri,natureCell=source.id,waterSource=water.id,position=center,
                    farmYaw=-Mathf.Atan2((Position(roadIds[1])-center).z,(Position(roadIds[1])-center).x)*Mathf.Rad2Deg,
                    centerCell=Id(col,row),entranceCell=entrance,entrance=Position(entrance),approach=Position(roadIds.Last()),
                    sunlightDirection=sun,naturalEnclosedSectors=enclosed,maximumEarthwork=maxEdit,
                    modifiedCells=patch.Keys.ToArray(),heights=patch.Keys.Select(id=>heights[id]).ToArray(),
                    interiorCells=interior.Select(k=>k.Key).OrderBy(id=>id).ToArray(),roadCells=roadIds.OrderBy(id=>id).ToArray(),road=roadIds.Select(Position).ToArray()};
                AtlasSanctuaryOuterSlope.Apply(plan,profile,field,sanctuary);
                return sanctuary;
            }
            return null;
        }
        static Vector2Int Rotate(Vector2Int v,int turns){for(int i=0;i<turns;i++)v=new Vector2Int(-v.y,v.x+v.y);return v;}
        static int Radius(Vector2Int v)=>Mathf.Max(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.x+v.y));
        static float Distance(Vector3 a,Vector3 b)=>AtlasTracePlanner.Horizontal(a,b);
        static float NearestRail(RegionAtlasPlan p,Vector3 point){float best=float.MaxValue;foreach(var line in p.RailLines())for(int i=0;i<line.Length;i+=8)best=Mathf.Min(best,Distance(point,line[i]));return best;}
    }
}
