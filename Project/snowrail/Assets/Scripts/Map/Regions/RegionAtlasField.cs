using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasRegionData
    {
        public string worldId,regionId;public int version,index;public RegionCell[] cells;
    }
    public sealed class RegionAtlasField
    {
        readonly RegionAtlasPlan plan;readonly RegionAtlasProfile profile;
        readonly Vector3[][] coarse;
        public RegionAtlasField(RegionAtlasPlan plan,RegionAtlasProfile profile)
        {
            this.plan=plan;this.profile=profile;var lines=new List<Vector3[]>();
            foreach(var source in plan.RailLines()){var c=new List<Vector3>();for(int i=0;i<source.Length;i+=8)c.Add(source[i]);
                if(c[c.Count-1]!=source[source.Length-1])c.Add(source[source.Length-1]);lines.Add(c.ToArray());}coarse=lines.ToArray();
        }
        public AtlasRegionData Generate(int index)
        {
            var data=new AtlasRegionData{worldId=plan.worldId,regionId=plan.regions[index].id,index=index,version=plan.version,cells=new RegionCell[plan.cellColumns*plan.cellRows]};
            for(int row=0;row<plan.cellRows;row++)for(int col=0;col<plan.cellColumns;col++)data.cells[row*plan.cellColumns+col]=Sample(index,col,row);
            return data;
        }
        public RegionCell Sample(int index,int col,int row)
        {
            var region=plan.regions[index];var p=plan.CellPosition(index,col,row,0);float rail=RailDistance(p);
            AtlasSite site=null;float formation=Mathf.SmoothStep(0,1,(rail-4)/18);
            foreach(var s in plan.sites){float d=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(s.position.x,s.position.z));
                if(d<s.radius+1)site=s;formation=Mathf.Min(formation,Mathf.SmoothStep(0,1,(d-s.radius-1)/12));}
            float wet=Noise(p,.024f,90);float ridge=Mathf.Pow(Mathf.Max(0,Noise(p,.012f,42)-.36f)*2,2)*profile.landscape.mountainHeight;
            // World-space relief continues across all borders, including north/south.
            float raw=Noise(p,.025f,10)*2.8f+ridge;
            float height=2+Mathf.Round(raw*formation*2)/2;
            bool lake=Lake(p)&&rail>8&&site==null;
            bool gap=plan.InRailGap(p);if(gap){height=-2;lake=false;}
            int gc=region.x*plan.cellColumns+col,gr=region.z*plan.cellRows+row;
            float density=region.name=="开阔冻原"?.52f:region.name=="针叶林丘陵"?1.15f:.8f;
            return new RegionCell{column=col,row=row,height=lake?.8f:height,water=lake,frozen=lake,moisture=wet,siteId=site?.id??"",
                tree=!gap&&!lake&&rail>2.6f&&site==null&&height<12&&wet>.35f&&RegionExpeditionGenerator.Random01(plan.seed,gc,gr,1)<profile.landscape.forestChance*density};
        }
        public float HeightAt(Vector3 p)
        {return plan.Coordinates(p,out int i,out int col,out int row)?Sample(i,col,row).height:-1;}
        float Noise(Vector3 p,float scale,float offset)=>Mathf.PerlinNoise(p.x*scale+offset+plan.seed%1009,p.z*scale+offset+plan.seed%997);
        bool Lake(Vector3 p)
        {
            // Isolated basins stay within a region, while the surrounding relief is shared.
            float x=p.x/plan.Width,z=p.z/plan.Depth;int rx=Mathf.FloorToInt(x),rz=Mathf.FloorToInt(z);
            if((rx+rz)%3!=1)return false;
            float dx=(x-rx-.48f)/.16f,dz=(z-rz-.73f)/.12f;return dx*dx+dz*dz<1;
        }
        public float RailDistance(Vector3 p)
        {
            float best=float.MaxValue;p.y=0;
            foreach(var line in coarse)for(int i=1;i<line.Length;i++){
                var a=line[i-1];var b=line[i];a.y=b.y=0;
                // Cheap segment bounds prevent far-away countries affecting the current region's sample cost.
                if(p.x<Mathf.Min(a.x,b.x)-35||p.x>Mathf.Max(a.x,b.x)+35||p.z<Mathf.Min(a.z,b.z)-35||p.z>Mathf.Max(a.z,b.z)+35)continue;
                var ab=b-a;float t=Mathf.Clamp01(Vector3.Dot(p-a,ab)/Mathf.Max(.0001f,ab.sqrMagnitude));best=Mathf.Min(best,(p-a-t*ab).sqrMagnitude);
            }return Mathf.Sqrt(best);
        }
    }
}
