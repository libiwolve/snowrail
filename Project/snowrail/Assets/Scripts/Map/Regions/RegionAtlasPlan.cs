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
    }
    [Serializable] public sealed class AtlasSite
    {
        public string id,name,scale,livelihood;public int regionIndex;public Vector3 position;public float radius;
    }
    [Serializable] public sealed class AtlasLeg
    {
        public string id;public int order;public Vector3 entry,exit,fork,merge;
        public Vector3[] approach,north,south,departure,connector;
        public Vector3[] spur;
        public float northBreak=-1,southBreak=-1,gapLength,stopBeforeGap;
        public Vector3 northBreakPosition,southBreakPosition;
        public float forkArc;
        public Vector3[] Branch(int choice)=>choice==0?north:choice==1?south:choice==2?spur:throw new ArgumentOutOfRangeException(nameof(choice));
        public float BreakArc(int choice)=>choice==0?northBreak:choice==1?southBreak:-1;
        public AtlasRouteEnd End(int choice)=>choice==2?AtlasRouteEnd.Terminus:BreakArc(choice)>0?AtlasRouteEnd.BrokenTrack:AtlasRouteEnd.Through;
        public Vector3[] DriveLine(int choice)=>End(choice)==AtlasRouteEnd.BrokenTrack?AtlasRailGeometry.Prefix(Branch(choice),BreakArc(choice)-gapLength*.5f-stopBeforeGap):Branch(choice);
    }
    [Serializable] public sealed class RegionAtlasPlan
    {
        public int version,seed,regionColumns,regionRows,cellColumns,cellRows;
        public float hexRadius;public string worldId;
        public AtlasRegion[] regions;public AtlasSite[] sites;public AtlasLeg[] legs;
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
            foreach(var l in legs){yield return l.approach;yield return l.north;yield return l.south;yield return l.spur;yield return l.departure;if(l.connector.Length>1)yield return l.connector;}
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
        {foreach(var leg in legs)for(int choice=0;choice<2;choice++)if(leg.BreakArc(choice)>0){var center=choice==0?leg.northBreakPosition:leg.southBreakPosition;
            if(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(center.x,center.z))<leg.gapLength*.5f)return true;}return false;}
        public static float Length(Vector3[] p){float s=0;for(int i=1;i<p.Length;i++)s+=Vector3.Distance(p[i-1],p[i]);return s;}
        public float ReferenceTravelDistance=>Length(legs[0].approach)-ClosestArc(legs[0].approach,sites[0].position)+ClosestArc(legs[0].north,sites[1].position);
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
        {
            var result=new List<Vector3>{controls[0]};
            Action<Vector3> line=end=>{var start=result[result.Count-1];int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(start,end)/.7f));for(int i=1;i<=steps;i++)result.Add(Vector3.Lerp(start,end,i/(float)steps));};
            for(int k=1;k<controls.Length-1;k++){
                var before=controls[k]-controls[k-1];var after=controls[k+1]-controls[k];
                if(Vector3.Dot(before.normalized,after.normalized)>.9999f){line(controls[k]);continue;}
                float cut=Mathf.Min(16,Mathf.Min(before.magnitude,after.magnitude)*.4f);
                var a=controls[k]-before.normalized*cut;var b=controls[k]+after.normalized*cut;line(a);
                int steps=Mathf.Max(8,Mathf.CeilToInt(cut*3));for(int i=1;i<=steps;i++){float t=i/(float)steps;result.Add((1-t)*(1-t)*a+2*(1-t)*t*controls[k]+t*t*b);}
            }line(controls[controls.Length-1]);return result.ToArray();
        }
    }
    public static class RegionAtlasPlanner
    {
        public static RegionAtlasPlan Build(RegionAtlasProfile p)
        {
            p.Validate();var plan=new RegionAtlasPlan{version=RegionAtlasProfile.Version,seed=p.seed,regionColumns=p.regionColumns,regionRows=p.regionRows,cellColumns=p.landscape.columns,cellRows=p.landscape.rows,hexRadius=p.landscape.hexRadius};
            plan.regions=new AtlasRegion[p.regionColumns*p.regionRows];
            string[] types={"针叶林丘陵","河谷矿区","开阔冻原","山口旧城"};
            for(int z=0;z<p.regionRows;z++)for(int x=0;x<p.regionColumns;x++){
                int i=z*p.regionColumns+x;plan.regions[i]=new AtlasRegion{id="r"+x+"-"+z,index=i,x=x,z=z,seed=unchecked(p.seed+i*7919),name=types[(x+z*2)%4],country="territory-"+(z/2),origin=new Vector3(x*p.Width,0,z*p.Depth)};}
            var legs=new List<AtlasLeg>();
            // Macro-blocks snake from the south-west. A country may span several blocks;
            // crossing a standard region boundary never itself triggers a choice.
            int bxCount=p.regionColumns/2,bzCount=p.regionRows/2;
            for(int bz=0;bz<bzCount;bz++)for(int j=0;j<bxCount;j++){
                int bx=bz%2==0?j:bxCount-1-j;bool mirror=bz%2!=0;
                Vector3 P(float x,float z)=>new Vector3((bx*2+(mirror?2-x:x))*p.Width,2,(bz*2+z)*p.Depth);
                float v=(RegionExpeditionGenerator.Random01(p.seed,bx,bz,9)-.5f)*.12f;
                var entry=P(.08f,.34f);var fork=P(.32f,.34f);var merge=P(1.72f,1.60f);var exit=P(1.92f,1.60f);
                var leg=new AtlasLeg{id="leg-"+legs.Count,order=legs.Count,entry=entry,exit=exit,fork=fork,merge=merge,
                    approach=AtlasRailGeometry.Round(entry,fork),
                    north=AtlasRailGeometry.Round(fork,P(.43f,.34f),P(.62f,.59f),P(.62f,1.12f),P(.48f,1.40f+v),P(.82f,1.64f),P(1.18f,1.64f),P(1.48f,1.60f),merge),
                    south=AtlasRailGeometry.Round(fork,P(.43f,.34f),P(.73f,.19f),P(1.20f,.29f+v),P(1.50f,.57f),P(1.50f,1.12f),P(1.57f,1.60f),merge),
                    departure=AtlasRailGeometry.Round(merge,exit),connector=Array.Empty<Vector3>(),
                    spur=AtlasRailGeometry.Round(fork,P(.40f,.34f),P(.48f,.10f),P(.78f,.08f),P(.93f,.11f)),
                    gapLength=p.routeRules.gapLength,stopBeforeGap=p.routeRules.stopBeforeGap};
                if(Array.IndexOf(p.routeRules.blockedNorthBlocks,leg.order)>=0)leg.northBreak=RegionAtlasPlan.Length(leg.north)*p.routeRules.breakFraction;
                if(Array.IndexOf(p.routeRules.blockedSouthBlocks,leg.order)>=0)leg.southBreak=RegionAtlasPlan.Length(leg.south)*p.routeRules.breakFraction;
                if(leg.northBreak>0)leg.northBreakPosition=AtlasRailGeometry.At(leg.north,leg.northBreak);
                if(leg.southBreak>0)leg.southBreakPosition=AtlasRailGeometry.At(leg.south,leg.southBreak);
                legs.Add(leg);
            }
            for(int i=0;i<legs.Count-1;i++){
                var from=legs[i].exit;var to=legs[i+1].entry;var fwd=(legs[i].exit-legs[i].merge).normalized;var incoming=(legs[i+1].fork-legs[i+1].entry).normalized;
                if(Vector3.Dot(fwd,incoming)>.9f){float boundary=(from.x+to.x)*.5f;float z=(from.z+to.z)*.5f;
                    legs[i].connector=AtlasRailGeometry.Round(from,from+fwd*12,new Vector3(from.x+fwd.x*16,2,z),new Vector3(to.x-incoming.x*16,2,z),to-incoming*12,to);}
                else{float middleZ=(from.z+to.z)*.5f;float bendX=Mathf.Clamp(from.x+fwd.x*12,6,p.Width*p.regionColumns-6);
                    legs[i].connector=AtlasRailGeometry.Round(from,new Vector3(bendX,2,from.z),new Vector3(bendX,2,middleZ),new Vector3(to.x-incoming.x*12,2,to.z),to);}
            }
            plan.legs=legs.ToArray();var sites=new List<AtlasSite>();
            for(int i=0;i<legs.Count;i++){
                var leg=legs[i];Add(leg.approach[leg.approach.Length/2]+Vector3.back*11,i==0?"Town":"Dwelling",i==0?"远征起始镇":"换线驿舍","railway");
                Add(leg.north[(int)(leg.north.Length*.57f)]+Vector3.forward*12,"Town","林间供热镇","forestry");
                Add(leg.south[(int)(leg.south.Length*.55f)]+Vector3.back*12,"Village","矿工村","coal");
                Add(leg.departure[leg.departure.Length/2]+Vector3.forward*14,"City",i==legs.Count-1?"终点旧城":"山口汇合城","transport");
                Add(leg.spur[leg.spur.Length-1]+Vector3.forward*8,"Dwelling","废货场守路屋","shelter");
            }
            void Add(Vector3 position,string scale,string name,string livelihood){if(!plan.Coordinates(position,out int region,out _,out _))throw new InvalidOperationException("聚落超出地区。");
                var template=p.Template(scale);sites.Add(new AtlasSite{id="site-"+sites.Count,name=name,scale=scale,livelihood=livelihood,regionIndex=region,position=position,radius=template.radius});}
            plan.sites=sites.ToArray();return plan;
        }
    }
}
