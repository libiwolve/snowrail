using System;
using System.Collections.Generic;
using System.Linq;
namespace Snowrail.Map.Regions
{
    /// <summary>Spill height is capacity, not actual water. A simple generation-scale balance limits persistent surface area.</summary>
    public static class AtlasLakeBudget
    {
        public static void Apply(AtlasNaturalCell[] cells,AtlasNatureProfile profile)
        {
            var seen=new bool[cells.Length];var queue=new Queue<int>();var upstream=new List<int>[cells.Length];
            for(int i=0;i<cells.Length;i++)upstream[i]=new List<int>();foreach(var c in cells)if(c.downstream>=0)upstream[c.downstream].Add(c.id);
            foreach(var start in cells){if(seen[start.id]||start.waterLevel-start.bed<=profile.basinDepth)continue;
                var basin=new List<int>();queue.Enqueue(start.id);seen[start.id]=true;
                while(queue.Count>0){int i=queue.Dequeue();basin.Add(i);foreach(int j in cells[i].neighbours)
                    if(!seen[j]&&cells[j].waterLevel-cells[j].bed>profile.basinDepth&&Math.Abs(cells[j].waterLevel-start.waterLevel)<.001f){seen[j]=true;queue.Enqueue(j);}}
                var contributing=new HashSet<int>(basin);var pending=new Queue<int>(basin);
                // Count precipitation once per contributing cell, even when a drainage path leaves and re-enters a basin fringe.
                while(pending.Count>0){int i=pending.Dequeue();foreach(int source in upstream[i])if(contributing.Add(source))pending.Enqueue(source);}
                float catchment=contributing.Sum(i=>cells[i].precipitation);
                float supply=catchment*profile.runoffSupply;
                int supported=Math.Min(basin.Count,(int)Math.Floor(supply/profile.lakeLoss));
                foreach(int i in basin){cells[i].lakeSupply=supply;cells[i].lakeCapacityArea=basin.Count;}
                if(supported<profile.minimumLakeCells)continue;
                var sorted=basin.OrderBy(i=>cells[i].bed).ToArray();
                float surface=supported==basin.Count?start.waterLevel:(cells[sorted[supported-1]].bed+cells[sorted[supported]].bed)*.5f;
                if(surface-cells[sorted[0]].bed<profile.basinDepth)continue;
                foreach(int i in basin)if(cells[i].bed<surface){cells[i].lake=true;cells[i].lakeSurface=surface;}
            }
            foreach(var c in cells){
                // In a non-spilling dry depression the river ends; never draw an uphill river over an imaginary filled basin.
                c.river=!c.lake&&c.waterLevel-c.bed<=profile.basinDepth&&c.flow>=profile.riverCatchment;
                c.position.y=c.lake?c.lakeSurface:c.bed;
            }
        }
    }
}
