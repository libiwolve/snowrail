using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class RegionCell
    {
        public int column,row; public float height,moisture; public bool water,tree,frozen;
        public string siteId,traceId,springId,sanctuaryId,impactId,reportId,routeDamageId;
        public bool impactFloor;
        public bool sanctuaryRoad,sanctuaryRidge;
        public int natureCell,resources,resourceAmount,biome,ice,terrain;
        public bool river;
        public float groundHeight; // Solid riverbed under the independently rendered ice or water.
    }
    [Serializable] public sealed class ExpeditionRegion
    {
        public string id,kind; public int index,seed; public RegionCell[] cells;
    }
    [Serializable] public sealed class RegionRailEdge
    {
        public string id,from,to; public Vector3[] points;
    }
    [Serializable] public sealed class RegionGate
    {
        public string id,leftRegion,rightRegion; public Vector3 position,tangent;
    }
    [Serializable] public sealed class RegionSite
    {
        public string id,name,regionId,template; public Vector3 position; public float radius;
    }
    [Serializable] public sealed class RegionExpeditionPlan
    {
        public int version,seed,columns,rows; public float radius;
        public ExpeditionRegion[] regions; public RegionRailEdge[] edges;
        public RegionGate[] gates; public RegionSite[] sites;
        public float Width => columns*Mathf.Sqrt(3)*radius;
        public Vector3 CellPosition(int region,int col,int row,float y) =>
            new Vector3((region*columns+col+.5f*(row&1))*Mathf.Sqrt(3)*radius,y,row*1.5f*radius);
        public Vector3[] Route(bool north)
        {
            var points=new List<Vector3>();
            string[] ids={"approach",north?"north-west":"south-west",north?"north-east":"south-east","exit"};
            foreach(var id in ids){var e=Array.Find(edges,x=>x.id==id);
                foreach(var p in e.points)if(points.Count==0||(points[points.Count-1]-p).sqrMagnitude>.000001f)points.Add(p);}
            return points.ToArray();
        }
        public bool TryCell(Vector3 world,out ExpeditionRegion region,out RegionCell cell)
        {
            region=null;cell=null;
            // Cube rounding respects the actual hex boundary instead of a rectangular nearest-row guess.
            float q=(world.x/Mathf.Sqrt(3)-world.z/3)/radius,r=world.z/(1.5f*radius);
            float cx=q,cz=r,cy=-q-r;int ix=Mathf.RoundToInt(cx),iy=Mathf.RoundToInt(cy),iz=Mathf.RoundToInt(cz);
            float dx=Mathf.Abs(ix-cx),dy=Mathf.Abs(iy-cy),dz=Mathf.Abs(iz-cz);
            if(dx>dy&&dx>dz)ix=-iy-iz;else if(dy>dz)iy=-ix-iz;else iz=-ix-iy;
            int col=ix+(iz-(iz&1))/2;
            if(col<0||col>=columns*regions.Length||iz<0||iz>=rows)return false;
            region=regions[col/columns];cell=region.cells[iz*columns+col%columns];return true;
        }
    }

    // One world-space field is shared by both regions; generation order never changes their seam.
    public sealed class RegionExpeditionGenerator
    {
        readonly RegionExpeditionProfile config;
        readonly List<Vector3[]> lines=new List<Vector3[]>();
        readonly List<Vector3[]> coarseLines=new List<Vector3[]>();
        RegionSite[] sites;
        public RegionExpeditionGenerator(RegionExpeditionProfile config){this.config=config;config.Validate();}
        public static float Random01(int seed,int x,int z,int channel)
        {
            unchecked{uint h=(uint)seed^(uint)x*374761393u^(uint)z*668265263u^(uint)channel*2246822519u;
                h=(h^(h>>13))*1274126177u;h^=h>>16;return (h&0xFFFFFF)/16777216f;}
        }
        Vector3 P(float x,float z)=>new Vector3(x*config.Width,2,z*config.Depth);
        RegionRailEdge Edge(string id,string a,string b,params Vector3[] controls)
        {
            var spline=new TrainRailSpline(RoundCorners(controls),.5f,1,0,0,0);
            lines.Add(spline.Points);
            var coarse=new List<Vector3>();for(int i=0;i<spline.Count;i+=5)coarse.Add(spline.Points[i]);
            if(coarse[coarse.Count-1]!=spline.Points[spline.Count-1])coarse.Add(spline.Points[spline.Count-1]);
            coarseLines.Add(coarse.ToArray());
            return new RegionRailEdge{id=id,from=a,to=b,points=spline.Points};
        }
        static Vector3[] RoundCorners(Vector3[] controls)
        {
            var result=new List<Vector3>{controls[0]};
            Action<Vector3> straight=end=>{var start=result[result.Count-1];int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(start,end)/.5f));
                for(int i=1;i<=steps;i++)result.Add(Vector3.Lerp(start,end,i/(float)steps));};
            for(int k=1;k<controls.Length-1;k++){
                var incoming=controls[k]-controls[k-1];var outgoing=controls[k+1]-controls[k];
                float cut=Mathf.Min(12,Mathf.Min(incoming.magnitude,outgoing.magnitude)*.4f);
                var a=controls[k]-incoming.normalized*cut;var b=controls[k]+outgoing.normalized*cut;straight(a);
                int steps=Mathf.Max(4,Mathf.CeilToInt(cut*4));
                for(int i=1;i<=steps;i++){float t=i/(float)steps;result.Add((1-t)*(1-t)*a+2*(1-t)*t*controls[k]+t*t*b);}
            }
            straight(controls[controls.Length-1]);return result.ToArray();
        }
        public RegionExpeditionPlan Generate()
        {
            lines.Clear();coarseLines.Clear();
            float variation=(Random01(config.seed,0,0,3)-.5f)*.08f;
            var fork=P(.26f,.5f);var merge=P(1.72f,.5f);
            var north=P(1,.77f+variation);var south=P(1,.26f+variation);
            var edges=new[]{
                Edge("approach","start","fork",P(.06f,.5f),fork),
                Edge("north-west","fork","north-gate",fork,P(.36f,.5f),P(.52f,.77f+variation),P(.88f,.77f+variation),north),
                Edge("north-east","north-gate","merge",north,P(1.12f,.77f+variation),P(1.46f,.72f),P(1.62f,.5f),merge),
                Edge("south-west","fork","south-gate",fork,P(.36f,.5f),P(.52f,.26f+variation),P(.88f,.26f+variation),south),
                Edge("south-east","south-gate","merge",south,P(1.12f,.26f+variation),P(1.46f,.3f),P(1.62f,.5f),merge),
                Edge("exit","merge","end",merge,P(1.94f,.5f))};
            sites=new[]{Site("west-depot","西侧起始站","departure",P(.14f,.5f)+Vector3.forward*9,config.departure),
                Site("forest-town","林间锅炉镇","timberTown",P(.68f,.77f+variation)+Vector3.forward*10,config.timberTown),
                Site("coal-town","南线煤村","miningTown",P(1.23f,.274f)+Vector3.back*11,config.miningTown),
                Site("east-hub","东侧汇合镇","destination",P(1.88f,.5f)+Vector3.forward*10,config.destination)};
            var plan=new RegionExpeditionPlan{version=RegionExpeditionProfile.GeneratorVersion,seed=config.seed,columns=config.columns,rows=config.rows,radius=config.hexRadius,edges=edges,sites=sites,
                gates=new[]{new RegionGate{id="border-0-1/north",leftRegion="region-0",rightRegion="region-1",position=north,tangent=Vector3.right},
                    new RegionGate{id="border-0-1/south",leftRegion="region-0",rightRegion="region-1",position=south,tangent=Vector3.right}},regions=new ExpeditionRegion[2]};
            for(int index=0;index<2;index++){
                var region=new ExpeditionRegion{id="region-"+index,index=index,seed=unchecked(config.seed+index*7919),kind=index==0?"林地丘陵":"冻原矿区",cells=new RegionCell[config.columns*config.rows]};
                for(int row=0;row<config.rows;row++)for(int col=0;col<config.columns;col++){
                    var p=plan.CellPosition(index,col,row,0);float railDistance=RailDistance(p);var site=NearestSite(p);
                    float height=Height(p.x,p.z,railDistance,site);bool water=Lake(p.x,p.z)&&railDistance>7&&site==null;
                    float wet=Noise(p.x,p.z,.026f,90);
                    region.cells[row*config.columns+col]=new RegionCell{column=col,row=row,height=water?.65f:height,water=water,moisture=wet,siteId=site?.id,
                        tree=!water&&railDistance>2.5f&&site==null&&height<10&&wet>.36f&&Random01(config.seed,index*config.columns+col,row,1)<config.forestChance*(index==0?1:.65f)};
                }
                plan.regions[index]=region;
            }
            return plan;
        }
        RegionSite Site(string id,string name,string template,Vector3 p,CompactSiteProfile profile)=>new RegionSite{id=id,name=name,template=template,position=p,radius=profile.radius,regionId=p.x<config.Width?"region-0":"region-1"};
        RegionSite NearestSite(Vector3 p){foreach(var s in sites)if(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(s.position.x,s.position.z))<s.radius+2)return s;return null;}
        public float RailDistance(Vector3 p)
        {
            float best=float.MaxValue;foreach(var line in coarseLines)for(int i=1;i<line.Length;i++){
                var a=line[i-1];var b=line[i];a.y=b.y=p.y=0;var ab=b-a;
                float t=Mathf.Clamp01(Vector3.Dot(p-a,ab)/Mathf.Max(.0001f,ab.sqrMagnitude));best=Mathf.Min(best,(p-(a+t*ab)).sqrMagnitude);}
            return Mathf.Sqrt(best);
        }
        float Noise(float x,float z,float frequency,float offset)=>Mathf.PerlinNoise(x*frequency+offset+config.seed%1009,z*frequency+offset+config.seed%997);
        bool Lake(float x,float z){float dx=(x-config.Width*1.23f)/(config.Width*.11f),dz=(z-config.Depth*.53f)/(config.Depth*.12f);return dx*dx+dz*dz<1;}
        float Height(float x,float z,float distance,RegionSite site)
        {
            float hill=Noise(x,z,.018f,10)*2.7f;
            float ridge=Mathf.Pow(Mathf.Max(0,Noise(x,z,.013f,42)-.38f)*2,2)*config.mountainHeight;
            float edge=Mathf.SmoothStep(0,1,Mathf.Abs(z/config.Depth-.5f)*2);
            float raw=2+hill+ridge*(.25f+edge);
            float amount=Mathf.SmoothStep(0,1,(distance-4)/13);
            foreach(var place in sites){float d=Vector2.Distance(new Vector2(x,z),new Vector2(place.position.x,place.position.z));
                amount=Mathf.Min(amount,Mathf.SmoothStep(0,1,(d-place.radius-2)/12));}
            return 2+Mathf.Round((raw-2)*amount*2)/2;
        }
    }
}
