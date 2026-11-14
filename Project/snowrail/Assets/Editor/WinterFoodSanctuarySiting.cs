using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterFoodSanctuarySiting
    {
        public static SettlementCompositionBaker.Result Fit(MapData map,IMapSurface surface,PcgBasinProfile basin,SettlementGenerationRequest request,out SettlementComposition composition)
        {
            var template=SettlementRecipeGenerator.Generate(request);
            var boxes=new List<Bounds>();
            try
            {
                foreach(var module in template.modules)
                {
                    var go=Object.Instantiate(module.prefab);go.transform.SetPositionAndRotation(module.offset,Quaternion.Euler(0,module.yaw,0));go.transform.localScale=module.scale;
                    var box=SettlementCompositionBaker.BoundsOf(go);box.Expand(new Vector3(.8f,0,.8f));boxes.Add(box);Object.DestroyImmediate(go);
                }
                foreach(var lane in template.lanes)for(int i=1;i<lane.points.Length;i++)
                {
                    var a=lane.points[i-1];var b=lane.points[i];
                    boxes.Add(new Bounds(new Vector3((a.x+b.x)/2,0,(a.y+b.y)/2),new Vector3(Mathf.Abs(a.x-b.x)+lane.width+.7f,1,Mathf.Abs(a.y-b.y)+lane.width+.7f)));
                }
                var start=map.Cells[basin.settlementSearchCell];var list=new List<(int id,float score)>();
                int reach=Mathf.CeilToInt(basin.settlementSearchRadius/1.5f),row=start.Index/map.Cols,col=start.Index%map.Cols;
                for(int r=Math.Max(0,row-reach);r<Math.Min(map.Rows,row+reach);r+=4)for(int c=Math.Max(0,col-reach);c<Math.Min(map.Cols,col+reach);c+=4)
                {
                    var cell=map.Cells[r*map.Cols+c];float dx=cell.X-start.X,dz=cell.Z-start.Z;
                    if(dx*dx+dz*dz>basin.settlementSearchRadius*basin.settlementSearchRadius||cell.HasWater)continue;
                    bool valid=true;float relief=0;
                    foreach(var box in boxes)
                    {
                        var at=new Bounds(box.center+new Vector3(cell.X,0,cell.Z),box.size);
                        var ids=PcgFootprintCells.Cover(map,new[]{at},new int[0]);
                        if(ids.Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake||map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z))) {valid=false;break;}
                        float low=float.PositiveInfinity,high=float.NegativeInfinity;
                        foreach(var id in ids){var ground=map.Cells[id];surface.TrySample(ground.X,ground.Z,out float y);low=Mathf.Min(low,y);high=Mathf.Max(high,y);}
                        if(high-low>1.05f){valid=false;break;}relief+=high-low;
                    }
                    if(valid)list.Add((cell.Index,Mathf.Sqrt(dx*dx+dz*dz)+relief*3));
                }
                foreach(var candidate in list.OrderBy(c=>c.score).Take(12))
                {
                    request.siteId=candidate.id;var built=SettlementRecipeGenerator.Generate(request);
                    try{var result=SettlementCompositionBaker.Build(built,map,surface);composition=built;return result;}
                    catch(InvalidOperationException){Object.DestroyImmediate(built);}
                }
                throw new InvalidOperationException("盆内未找到满足实际农区/粮仓/雪路占地与坡度的位置。保留候选数据，不强行压水面。");
            }
            finally{Object.DestroyImmediate(template);}
        }
    }
}
