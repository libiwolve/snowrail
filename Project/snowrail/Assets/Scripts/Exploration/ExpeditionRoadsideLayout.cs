using System;
using System.Collections.Generic;
using System.Linq;
using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Exploration
{
    // Select optional encounters on reachable land. Event contents remain owned by EventSystem.
    public static class ExpeditionRoadsideLayout
    {
        public static ExpeditionMapPlan Build(PcgExplorationContext context, ExpeditionTerrainRules rules,
            ExpeditionRoadsideProfile profile, Func<ExpeditionMapPlan,bool> assign,
            Func<ExpeditionMapPlan,bool> validate, Func<ExpeditionMapPlan,bool> advance,
            out ExpeditionWalkGrid grid, out ExpeditionMapReport report)
        {
            grid=null; report=new ExpeditionMapReport { Profile="roadside-walk" };
            try
            {
                if(context==null || !context.MapEntrySuitable) throw new InvalidOperationException("缺少可用下车上下文。");
                context.Validate(); rules.Sanitize();
                var size=profile.worldArt.BoardSize;
                var plan=new ExpeditionMapPlan { Seed=context.DeriveContentSeed("roadside-walk-v1",false),
                    MapWidth=size.x,MapLength=size.y,GridW=rules.Bake.GridResX,GridH=rules.Bake.GridResY,
                    Rules=rules,FreeWalking=true };
                ExpeditionContextSurface.Populate(context,plan);
                var data=ExpeditionContextMapData.Build(context,plan,profile.worldArt,out _,out _);
                var walkGrid=new ExpeditionWalkGrid(context,profile,plan,(x,z)=>ExpeditionWorldBuilder.HeightAt(data,x,z));
                grid=walkGrid;
                var selected=new List<Vector2Int>{Vector2Int.zero};
                var candidates=walkGrid.Cells.Keys.OrderBy(c=>c.x).ThenBy(c=>c.y).ToArray();
                while(selected.Count<=profile.maximumEncounters)
                {
                    Vector2Int best=default; float bestScore=-1;
                    foreach(var c in candidates)
                    {
                        var point=walkGrid.Cells[c];
                        if(selected.Contains(c) || !ExpeditionContextSurface.CanStand(context,point.x,point.z,1))continue;
                        float score=selected.Min(s=>(walkGrid.Cells[s]-point).sqrMagnitude);
                        if(score<profile.encounterSpacing*profile.encounterSpacing || score<=bestScore)continue;
                        best=c;bestScore=score;
                    }
                    if(bestScore<0)break;
                    selected.Add(best);
                }
                if(selected.Count<2)throw new InvalidOperationException("下车点周围没有足够的可达陆地放置沿途事件。");
                for(int i=0;i<selected.Count;i++)
                {
                    var p=walkGrid.Cells[selected[i]];
                    var id=i==0?"roadside-return":"roadside-"+selected[i].x+"-"+selected[i].y;
                    plan.Nodes.Add(new ExpeditionNodeSpec {Id=id,X=p.x,Z=p.z,IsStart=i==0,
                        Layer=i==0?0:1,IndexInLayer=i,Links=i==0?Enumerable.Range(1,selected.Count-1).ToArray():new[]{0}});
                    walkGrid.Nodes.Add(selected[i],id);
                    if(i==0)continue;
                    var route=walkGrid.Path(Vector2Int.zero,selected[i],_=>true);
                    route.Insert(0,Vector2Int.zero);
                    plan.LinkRoutes.Add(i,route.SelectMany(c=>new[]{walkGrid.Cells[c].x,walkGrid.Cells[c].z}).ToArray());
                }
                ExpeditionMapPlanner.CompleteLayout(plan,context,assign,validate,advance);
                if(!plan.EventAssignmentValid)throw new InvalidOperationException(plan.EventAssignmentError);
                if(plan.NodeEventNames.Length!=plan.Nodes.Count) plan.NodeEventNames=new string[plan.Nodes.Count];
                plan.NodeEventNames[0]="列车停靠处";
                report.Seed=plan.Seed;report.NodeCount=plan.Nodes.Count;report.Passed=true;
                return plan;
            }
            catch(Exception error)
            {
                report.Violations.Add(new ExpeditionRuleViolation("Roadside",error.Message));
                return null;
            }
        }

        public static void PrepareWalking(ExpeditionWalkGrid grid, Func<float,float,float> ground,
            float centreZ, Transform scenery)
        {
            foreach(var cell in grid.Cells.Keys.ToArray())
            {
                var p=grid.Cells[cell];grid.Cells[cell]=new Vector3(p.x,ground(p.x,p.z)+.035f,p.z+centreZ);
            }
            grid.ExcludeScenery(scenery);
            grid.KeepReachable(Vector2Int.zero);
            foreach(var node in grid.Nodes)
                if(!grid.Cells.ContainsKey(node.Key))
                    throw new InvalidOperationException("沿途地点被实际场景阻断："+node.Value);
        }
    }
}
