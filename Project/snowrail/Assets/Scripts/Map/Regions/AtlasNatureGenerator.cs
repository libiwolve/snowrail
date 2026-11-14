using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Regions
{
    /// <summary>Whole-expedition facts first. Local generation only refines this saved authority.</summary>
    public static class AtlasNatureGenerator
    {
        static readonly Vector2Int[] Directions={new Vector2Int(1,0),new Vector2Int(1,-1),new Vector2Int(0,-1),new Vector2Int(-1,0),new Vector2Int(-1,1),new Vector2Int(0,1)};
        public static AtlasNature Generate(RegionAtlasProfile p)
        {
            var config=p.nature;config.Validate(p);
            var result=new AtlasNature{columns=p.regionColumns*p.landscape.columns/config.cellStride,rows=p.regionRows*p.landscape.rows/config.cellStride,
                stride=config.cellStride,radius=p.landscape.hexRadius*config.cellStride};
            int n=result.columns*result.rows;var cells=new AtlasNaturalCell[n];result.cells=cells;
            float Noise(Vector3 pos,float scale,int channel)=>Mathf.PerlinNoise(pos.x*scale+p.seed%997+channel,pos.z*scale+p.seed%1009+channel);
            for(int r=0;r<result.rows;r++)for(int c=0;c<result.columns;c++){
                int i=r*result.columns+c;var pos=new Vector3((c+.5f*(r&1))*Mathf.Sqrt(3)*result.radius,0,r*1.5f*result.radius);
                float terrain=Noise(pos,config.terrainScale,12)*.7f+Noise(pos,config.terrainScale*.43f,43)*.3f;
                float h=2+Mathf.Pow(terrain,2)*config.relief+Mathf.Pow(Mathf.Abs(Noise(pos,config.terrainScale*2.2f,123)*2-1),3)*config.relief*.7f;
                int q=c-(r-(r&1))/2;var neighbours=new List<int>();foreach(var d in Directions){int nr=r+d.y,nq=q+d.x,nc=nq+(nr-(nr&1))/2;
                    if(nr>=0&&nr<result.rows&&nc>=0&&nc<result.columns)neighbours.Add(nr*result.columns+nc);}
                float precipitation=.3f+Noise(pos,.009f,77);
                cells[i]=new AtlasNaturalCell{id=i,position=new Vector3(pos.x,h,pos.z),bed=h,waterLevel=h,downstream=-1,flow=precipitation,precipitation=precipitation,
                    geothermal=Mathf.Clamp01((Noise(pos,.008f,211)-.62f)*4),neighbours=neighbours.ToArray()};
            }
            // Priority flood computes basin spill levels and a downhill drainage tree, shared across every region boundary.
            var open=new SortedSet<(float,int)>();var seen=new bool[n];var order=new List<int>(n);
            for(int i=0;i<n;i++)if(cells[i].neighbours.Length<6){open.Add((cells[i].bed,i));seen[i]=true;}
            while(open.Count>0){var first=open.Min;open.Remove(first);int i=first.Item2;order.Add(i);
                foreach(int j in cells[i].neighbours)if(!seen[j]){seen[j]=true;cells[j].waterLevel=Mathf.Max(cells[j].bed,cells[i].waterLevel);cells[j].downstream=i;open.Add((cells[j].waterLevel,j));}}
            for(int k=order.Count-1;k>=0;k--){var c=cells[order[k]];if(c.downstream>=0)cells[c.downstream].flow+=c.flow;}
            AtlasLakeBudget.Apply(cells,config);
            var queue=new Queue<int>();foreach(var c in cells){c.waterDistance=c.Wet?0:int.MaxValue;if(c.Wet)queue.Enqueue(c.id);}
            while(queue.Count>0){int i=queue.Dequeue();foreach(int j in cells[i].neighbours)if(cells[j].waterDistance>cells[i].waterDistance+1){cells[j].waterDistance=cells[i].waterDistance+1;queue.Enqueue(j);}}
            var dto=new MapDataDto{cols=result.columns,rows=result.rows,cellW=Mathf.Sqrt(3)*result.radius,relief=config.relief,cells=new MapCellDto[n]};
            foreach(var c in cells){c.slope=c.neighbours.Max(j=>Mathf.Abs(cells[j].position.y-c.position.y)/dto.cellW);
                // Regional precipitation contributes even where no river is nearby.
                c.moisture=Mathf.Clamp01(.55f*Noise(c.position,.012f,83)+.45f/(1+c.waterDistance*.35f));
                c.forest=c.Wet?0:Mathf.Clamp01((c.moisture-.15f)*1.7f)*(1-Mathf.Clamp01(c.slope));
                c.terrain=c.lake?4:c.river?5:c.slope>.45f?0:c.forest>.38f?3:1;
                dto.cells[c.id]=new MapCellDto{i=c.id,x=c.position.x,z=c.position.z,h=c.position.y,lv=c.lake?4:c.river?2:0,ice=2,flat=false,nb=c.neighbours,dn=c.downstream,
                    moi=c.moisture,frst=c.forest,terr=c.terrain,wn=Mathf.Clamp01(c.flow/300),geo=c.geothermal,wd=c.waterDistance};}
            var data=new MapData(dto);PcgClimate.Apply(data,config.climate);PcgBiome.Apply(data,config.biome);PcgResource.Apply(data,config.resources,config.biome);
            result.resourceIds=data.ResourceIds;result.biomeNames=config.biome.rules.Select(b=>b.name).ToArray();
            foreach(var c in cells){var source=data.Cells[c.id];c.ice=source.Ice;c.biome=source.Biome;c.resources=source.Resources;c.amount=source.ResourceAmount;}
            EvaluateSettlementPotential(result,config);
            return result;
        }
        static void EvaluateSettlementPotential(AtlasNature nature,AtlasNatureProfile config)
        {
            var set=config.settlement;
            var fuelIds=config.resources.resources.Where(d=>d.category==ResourceCategory.Fuel).Select(d=>d.id).ToHashSet();
            var foodIds=config.resources.resources.Where(d=>d.category==ResourceCategory.Food).Select(d=>d.id).ToHashSet();
            int fuel=0,food=0;for(int i=0;i<nature.resourceIds.Length;i++){if(fuelIds.Contains(nature.resourceIds[i]))fuel|=1<<i;if(foodIds.Contains(nature.resourceIds[i]))food|=1<<i;}
            foreach(var c in nature.cells){if(c.Wet)continue;float q=c.waterDistance/Mathf.Max(1,set.waterRange);
                float water=1/(1+q*q*8),flat=Mathf.Clamp01(1-c.slope/set.flatSlope),wood=Mathf.Clamp01(c.forest/set.woodRef);
                // Keep the former water/flatness/wood factors; add measured nearby resource availability.
                var visited=new HashSet<int>{c.id};var queue=new Queue<(int,int)>();queue.Enqueue((c.id,0));int hasFuel=0,hasFood=0;
                while(queue.Count>0){var item=queue.Dequeue();var source=nature.cells[item.Item1];if((source.resources&fuel)!=0)hasFuel++;if((source.resources&food)!=0)hasFood++;
                    if(item.Item2<config.supportRadius)foreach(int j in source.neighbours)if(visited.Add(j))queue.Enqueue((j,item.Item2+1));}
                float supply=(Mathf.Clamp01(hasFuel/18f)+Mathf.Clamp01(hasFood/12f))*.5f;c.support=supply;
                c.suitability=(set.weightWater*water+set.weightFlat*flat+set.weightWood*wood+config.resourceWeight*supply)/Mathf.Max(.001f,set.weightWater+set.weightFlat+set.weightWood+config.resourceWeight);
            }
        }
    }
}
