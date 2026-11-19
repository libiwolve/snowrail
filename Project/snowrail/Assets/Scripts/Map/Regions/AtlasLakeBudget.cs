using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // The outer boundary drains to the world edge; selected deep basins are terminal lakes.
    public static class AtlasLakeBudget
    {
        public static void Apply(AtlasNaturalCell[] cells, AtlasNatureProfile rules)
        {
            // v22: accumulate flow, incise the real elevation field, then reroute on the cut terrain.
            var owner=new int[cells.Length];
            Trace(cells,rules,owner,out _);
            float peak=rules.riverCatchment;
            foreach(var c in cells) peak=Mathf.Max(peak,c.flow);
            foreach(var c in cells)
            {
                c.originalBed=c.bed;
                if(c.flow>=rules.riverCatchment)
                    c.bed-=rules.maximumIncision*Mathf.Log(1+c.flow)/Mathf.Log(1+peak);
                c.position.y=c.bed;
            }
            var order=Trace(cells,rules,owner,out var sinkSpill);
            foreach(var sink in sinkSpill) FillLake(cells,owner,sink.Key,sink.Value,rules);

            // Cut drainage through shallow sills; the river surface cannot climb downstream.
            for(int k=order.Count-1;k>=0;k--)
            {
                var c=cells[order[k]];
                c.river=!c.lake && c.flow>=rules.riverCatchment;
                if(!c.river) continue;
                float scale=Mathf.Log(1+c.flow/rules.riverCatchment)/Mathf.Log(1+peak/rules.riverCatchment);
                c.channelWidth=Mathf.Lerp(rules.headwaterRadius,rules.mainRiverRadius,Mathf.Clamp01(scale));
                c.channelDepth=Mathf.Lerp(.22f,1.2f,Mathf.Clamp01(scale));
                c.position.y=Mathf.Min(c.position.y,c.bed-.12f);
                if(c.downstream<0) continue;
                var next=cells[c.downstream];
                if(!next.lake) next.position.y=Mathf.Min(next.position.y,c.position.y);
            }
            foreach(int i in order)
            {
                var c=cells[i];
                if(c.river && c.downstream>=0) c.position.y=Mathf.Max(c.position.y,cells[c.downstream].position.y);
            }
        }

        static List<int> Trace(AtlasNaturalCell[] cells,AtlasNatureProfile rules,int[] owner,out Dictionary<int,float> sinkSpill)
        {
            sinkSpill = new Dictionary<int,float>();
            Drain(cells, sinkSpill, owner,rules.followTerrainSlope);
            var visited = new bool[cells.Length];
            var basin = new List<int>();
            foreach (var start in cells)
            {
                if (visited[start.id] || start.waterLevel-start.bed <= rules.basinDepth) continue;
                basin.Clear(); basin.Add(start.id); visited[start.id]=true;
                var bottom=start;
                for(int k=0;k<basin.Count;k++)
                {
                    var cell=cells[basin[k]];
                    if(cell.bed<bottom.bed) bottom=cell;
                    foreach(int j in cell.neighbours)
                    {
                        var n=cells[j];
                        if(visited[j] || n.waterLevel-n.bed<=rules.basinDepth || Mathf.Abs(n.waterLevel-start.waterLevel)>.001f) continue;
                        visited[j]=true; basin.Add(j);
                    }
                }
                if(basin.Count>=rules.lakeBasinCells && start.waterLevel-bottom.bed>=rules.lakeBasinDepth)
                    sinkSpill.Add(bottom.id,start.waterLevel);
            }

            // Assign each source exactly one route and one outlet (edge or closed basin).
            var order=Drain(cells,sinkSpill,owner,rules.followTerrainSlope);
            foreach(var c in cells) c.flow=c.rainRunoff+c.glacierMelt;
            for(int k=order.Count-1;k>=0;k--)
            {
                var c=cells[order[k]];
                if(c.downstream>=0) cells[c.downstream].flow+=c.flow;
            }
            return order;
        }

        static List<int> Drain(AtlasNaturalCell[] cells, Dictionary<int,float> sinks,int[] owner,bool followTerrainSlope)
        {
            // On equal spill plateaus, prefer shorter routes through low ground, not row-major cell IDs.
            var cost=new float[cells.Length]; var settled=new bool[cells.Length];
            var open=new SortedSet<(float,float,int)>(); var order=new List<int>(cells.Length);
            foreach(var c in cells)
            {
                c.downstream=-1;c.waterLevel=float.PositiveInfinity;cost[c.id]=float.PositiveInfinity;
                if(c.neighbours.Length==6 && !sinks.ContainsKey(c.id)) continue;
                cost[c.id]=0;c.waterLevel=c.bed;owner[c.id]=c.id;open.Add((c.bed,0,c.id));
            }
            while(open.Count>0)
            {
                var first=open.Min;open.Remove(first);var c=cells[first.Item3];
                if(settled[c.id]) continue;settled[c.id]=true;order.Add(c.id);
                foreach(int j in c.neighbours)
                {
                    if(settled[j]) continue;
                    var n=cells[j];float level=Mathf.Max(n.bed,c.waterLevel);
                    float distance=cost[c.id]+1+.1f*Mathf.Abs(n.bed-c.bed);
                    if(level>n.waterLevel || (level==n.waterLevel && distance>=cost[j])) continue;
                    n.downstream=c.id;owner[j]=owner[c.id];cost[j]=distance;
                    n.waterLevel=level;open.Add((level,distance,j));
                }
            }
            if(followTerrainSlope)foreach(int i in order){
                var c=cells[i];if(c.neighbours.Length<6||sinks.ContainsKey(i))continue;
                // Priority flood supplies a terminating route across flats. On a real slope,
                // use its steepest descent instead of the shortest path to a distant outlet.
                int next=c.downstream;float drop=0;
                foreach(int j in c.neighbours){float candidate=c.waterLevel-cells[j].waterLevel;
                    if(candidate>drop){drop=candidate;next=j;}}
                if(next>=0){c.downstream=next;owner[i]=owner[next];}
            }
            return order;
        }

        static void FillLake(AtlasNaturalCell[] cells,int[] owner,int sink,float spill,AtlasNatureProfile rules)
        {
            int budget=Mathf.FloorToInt(cells[sink].flow/rules.lakeLoss);
            if(budget<rules.minimumLakeCells) return;
            // Expand from the bottom only through connected ground below the same physical waterline.
            // Accept an entire equal-height band or none; never leap a ridge to a separate low patch.
            var open=new SortedSet<(float,int)>{(cells[sink].bed,sink)};
            var seen=new HashSet<int>{sink};var wet=new List<int>();var band=new List<int>();float surface=cells[sink].bed;
            while(open.Count>0 && open.Min.Item1<spill)
            {
                float h=open.Min.Item1;band.Clear();
                while(open.Count>0 && open.Min.Item1==h)
                {
                    var first=open.Min;open.Remove(first);band.Add(first.Item2);
                    foreach(int j in cells[first.Item2].neighbours)
                        if(owner[j]==sink && seen.Add(j)) open.Add((Mathf.Max(h,cells[j].bed),j));
                }
                if(wet.Count+band.Count>budget) break;
                wet.AddRange(band);
                float next=open.Count==0?spill:Mathf.Min(open.Min.Item1,spill);
                surface=(h+next)*.5f;
            }
            if(wet.Count<rules.minimumLakeCells || surface-cells[sink].bed<rules.basinDepth) return;
            foreach(int i in wet)
            {
                var c=cells[i];c.lake=true;c.lakeSurface=surface;c.position.y=surface;c.lakeSupply=cells[sink].flow;
            }
        }
    }
}
