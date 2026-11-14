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
            var region=plan.regions[index];var p=plan.CellPosition(index,col,row,0);var source=plan.nature.At(p);
            float rail=RailDistance(p,out float railHeight),height=plan.nature.Height(p);bool river=Channel(source,p,out float channelY);
            bool water=source.lake||river;
            bool bank=source.river&&!water;
            AtlasSite site=null;
            if(!water){
                height+=Mathf.PerlinNoise(p.x*.1f,p.z*.1f)*.3f;
                if(rail<8)height=Mathf.Lerp(railHeight-.65f,height,Mathf.SmoothStep(0,1,(rail-2.3f)/5.7f));
                foreach(var s in plan.sites){float distance=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(s.position.x,s.position.z));
                    if(distance<s.radius+1)site=s;
                    if(distance<s.radius+6)height=Mathf.Lerp(s.position.y,height,Mathf.SmoothStep(0,1,(distance-s.radius-1)/5));}
            }else height=source.lake?source.lakeSurface:channelY;
            bool gap=plan.InRailGap(p);if(gap){height-=4;water=false;}
            int gc=region.x*plan.cellColumns+col,gr=region.z*plan.cellRows+row;
            // Region detail inherits water, resource potential and settlement identity from the saved whole-world facts.
            return new RegionCell{column=col,row=row,height=height,water=water,frozen=water&&source.ice>=2,river=water&&source.river,moisture=source.moisture,
                natureCell=source.id,resources=source.resources,resourceAmount=source.amount,biome=source.biome,ice=source.ice,terrain=bank?1:source.terrain,siteId=site?.id??"",
                tree=!gap&&!water&&rail>2.6f&&site==null&&RegionExpeditionGenerator.Random01(plan.seed,gc,gr,1)<profile.landscape.forestChance*source.forest};
        }
        // Both the sandbox and the exploration handoff sample the same channel raster.
        bool Channel(AtlasNaturalCell cell,Vector3 p,out float height)
        {
            height=cell.position.y;
            if(!cell.river) return false;
            float best=float.PositiveInfinity, y=height;
            if(cell.downstream>=0) Segment(cell,plan.nature.cells[cell.downstream]);
            foreach(int j in cell.neighbours){
                var from=plan.nature.cells[j];
                if(from.downstream==cell.id && (from.river||from.lake)) Segment(from,cell);
            }
            height=y;return best<=1;
            void Segment(AtlasNaturalCell a,AtlasNaturalCell b){
                var delta=new Vector2(b.position.x-a.position.x,b.position.z-a.position.z);
                var offset=new Vector2(p.x-a.position.x,p.z-a.position.z);
                float t=Mathf.Clamp01(Vector2.Dot(offset,delta)/Mathf.Max(.001f,delta.sqrMagnitude));
                float width=Mathf.Lerp(a.river?a.channelWidth:cell.channelWidth,b.river?b.channelWidth:cell.channelWidth,t);
                float d=(offset-t*delta).sqrMagnitude/(width*width);
                if(d<best){best=d;y=Mathf.Lerp(a.position.y,b.position.y,t);}
            }
        }
        public float HeightAt(Vector3 p)
        {return plan.Coordinates(p,out int i,out int col,out int row)?Sample(i,col,row).height:-1;}
        public float RailDistance(Vector3 p)=>RailDistance(p,out _);
        public float RailDistance(Vector3 p,out float height)
        {
            height=0;
            float best=float.MaxValue;p.y=0;
            foreach(var line in coarse)for(int i=1;i<line.Length;i++){
                var a=line[i-1];var b=line[i];float ay=a.y,by=b.y;a.y=b.y=0;
                // Cheap segment bounds prevent far-away countries affecting the current region's sample cost.
                if(p.x<Mathf.Min(a.x,b.x)-35||p.x>Mathf.Max(a.x,b.x)+35||p.z<Mathf.Min(a.z,b.z)-35||p.z>Mathf.Max(a.z,b.z)+35)continue;
                var ab=b-a;float t=Mathf.Clamp01(Vector3.Dot(p-a,ab)/Mathf.Max(.0001f,ab.sqrMagnitude));float d=(p-a-t*ab).sqrMagnitude;if(d<best){best=d;height=Mathf.Lerp(ay,by,t);}
            }return Mathf.Sqrt(best);
        }
    }
}
