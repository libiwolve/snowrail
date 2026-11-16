using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasOverpassPlanner
    {
        struct Segment { public int line,index;public Vector3 a,b; }
        static Vector2 Flat(Vector3 v)=>new Vector2(v.x,v.z);
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        public static AtlasOverpass[] Select(RegionAtlasPlan plan,AtlasOverpassProfile cfg){
            if(!cfg.enabledLayer)return Array.Empty<AtlasOverpass>();
            var lines=plan.RailLines().ToArray();var segments=new List<Segment>();
            var grid=new Dictionary<Vector2Int,List<int>>();var result=new List<AtlasOverpass>();
            for(int l=0;l<lines.Length;l++)for(int i=1;i<lines[l].Length;i++){
                var current=new Segment{line=l,index=i,a=lines[l][i-1],b=lines[l][i]};
                var lo=Vector2.Min(Flat(current.a),Flat(current.b));var hi=Vector2.Max(Flat(current.a),Flat(current.b));
                var touched=new List<Vector2Int>();var seen=new HashSet<int>();
                for(int x=Mathf.FloorToInt(lo.x/16);x<=Mathf.FloorToInt(hi.x/16);x++)
                for(int z=Mathf.FloorToInt(lo.y/16);z<=Mathf.FloorToInt(hi.y/16);z++){
                    var key=new Vector2Int(x,z);touched.Add(key);
                    if(!grid.TryGetValue(key,out var list))continue;
                    foreach(int candidate in list){
                        if(!seen.Add(candidate))continue;var other=segments[candidate];
                        if(other.line==l&&Mathf.Abs(other.index-i)<=2)continue;
                        TryPair(other,current);
                    }
                }
                int id=segments.Count;segments.Add(current);
                foreach(var key in touched){if(!grid.TryGetValue(key,out var list))grid[key]=list=new List<int>();list.Add(id);}
            }
            return result.ToArray();
            void TryPair(Segment a,Segment b){
                var u=Flat(a.b-a.a);var v=Flat(b.b-b.a);float den=Cross(u,v);
                if(Mathf.Abs(den)<.00001f)return;
                float angle=Vector2.Angle(u,v);angle=Mathf.Min(angle,180-angle);if(angle<cfg.minimumAngle)return;
                var delta=Flat(b.a-a.a);float t=Cross(delta,v)/den,s=Cross(delta,u)/den;
                if(t<0||t>1||s<0||s>1)return;
                var p=Vector3.Lerp(a.a,a.b,t);var q=Vector3.Lerp(b.a,b.b,s);
                if(p.y<q.y){var temp=p;p=q;q=temp;var seg=a;a=b;b=seg;}
                if(p.y-q.y-cfg.deckDepth<cfg.minimumClearance||plan.InRailGap(p)||result.Any(r=>Vector2.Distance(Flat(r.upperCenter),Flat(p))<cfg.halfSpan*2))return;
                float arc=RegionAtlasPlan.ClosestArc(lines[a.line],p),length=RegionAtlasPlan.Length(lines[a.line]);
                if(arc<cfg.halfSpan||arc+cfg.halfSpan>length)return;
                var path=new List<Vector3>();
                for(float d=-cfg.halfSpan;d<cfg.halfSpan;d+=.35f)path.Add(AtlasRailGeometry.At(lines[a.line],arc+d));
                path.Add(AtlasRailGeometry.At(lines[a.line],arc+cfg.halfSpan));
                float clearance=float.PositiveInfinity;
                foreach(var point in path){
                    if(plan.InRailGap(point))return;
                    // A conservative band spans both track widths, rather than checking only their centre intersection.
                    foreach(var pair in Enumerable.Range(1,lines[b.line].Length-1)){
                        var start=lines[b.line][pair-1];var end=lines[b.line][pair];var edge=Flat(end-start);
                        float f=Mathf.Clamp01(Vector2.Dot(Flat(point-start),edge)/Mathf.Max(edge.sqrMagnitude,.00001f));
                        var lower=Vector3.Lerp(start,end,f);
                        if(Vector2.Distance(Flat(point),Flat(lower))<1.3f)clearance=Mathf.Min(clearance,point.y-lower.y-cfg.deckDepth);
                    }
                }
                if(clearance<cfg.minimumClearance||float.IsInfinity(clearance)||!plan.Coordinates(p,out int region,out _,out _))return;
                result.Add(new AtlasOverpass{id="overpass-"+a.line+"-"+a.index+"-"+b.line+"-"+b.index,regionIndex=region,upperLine=a.line,lowerLine=b.line,
                    upperCenter=p,lowerCenter=q,upperPath=path.ToArray(),clearance=clearance,deckDepth=cfg.deckDepth});
            }
        }
        public static bool UpperAt(AtlasOverpass crossing,Vector3 point){
            var path=crossing.upperPath;
            for(int i=1;i<path.Length;i++){
                var a=path[i-1];var v=path[i]-a;float f=Mathf.Clamp01(Vector3.Dot(point-a,v)/Mathf.Max(v.sqrMagnitude,.00001f));
                if(Vector3.Distance(point,a+f*v)<.3f)return true;
            }return false;
        }
        public static bool OnDeck(AtlasOverpass crossing,Vector3 point){
            var path=crossing.upperPath;
            for(int i=1;i<path.Length;i++){
                var a=path[i-1];var delta=Flat(path[i]-a);
                float f=Mathf.Clamp01(Vector2.Dot(Flat(point-a),delta)/Mathf.Max(delta.sqrMagnitude,.00001f));
                var deck=Vector3.Lerp(a,path[i],f);
                if(Vector2.Distance(Flat(point),Flat(deck))<=.85f&&point.y>=deck.y-.25f&&point.y<=deck.y+1.5f)return true;
            }return false;
        }
    }
}
