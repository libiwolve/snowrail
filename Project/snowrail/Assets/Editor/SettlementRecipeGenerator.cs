using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>Counts and spatial rows produce a repeatable art recipe; no map ownership is inferred here.</summary>
    public static class SettlementRecipeGenerator
    {
        public static SettlementComposition Generate(SettlementGenerationRequest request)
        {
            if(!request || !request.definition || !request.layout || !request.art) throw new InvalidOperationException("生成配置缺少聚落设定、布局或模块库。");
            var d=request.definition; var pattern=request.layout; var kit=request.art; d.Validate();
            if(d.scale==SettlementScale.Unknown || pattern.supportedScale!=d.scale)
                throw new InvalidOperationException("聚落规模需要匹配对应的布局规则。");
            if(!kit.foundationMaterial || !kit.pathMaterial) throw new InvalidOperationException("模块库缺少地基或路径材质。");
            if(pattern.rows==null || pattern.rows.Any(r=>r==null || string.IsNullOrWhiteSpace(r.id) || r.capacity<1) ||
                pattern.rows.Select(r=>r.id).Distinct().Count()!=pattern.rows.Length) throw new InvalidOperationException("布局行 ID 缺失、重复或容量无效。");
            if(kit.modules==null || kit.modules.Any(m=>m==null || string.IsNullOrWhiteSpace(m.id) || !m.prefab || m.scale<=0) ||
                kit.modules.Select(m=>m.id).Distinct().Count()!=kit.modules.Length) throw new InvalidOperationException("美术模块 ID 重复、模型缺失或比例无效。");
            var recipe=ScriptableObject.CreateInstance<SettlementComposition>();
            try
            {
                recipe.centerCell=request.siteId; recipe.displayName=pattern.displayName;
                recipe.designNotes="Generated from "+d.name+" / "+pattern.name+" seed="+request.seed+". "+d.notes;
                recipe.foundationMaterial=kit.foundationMaterial;recipe.pathMaterial=kit.pathMaterial;recipe.edgeClearance=kit.clearance;
                recipe.lanes=pattern.lanes.Select(l=>new SettlementLane{name=l.name,width=l.width,points=(Vector2[])l.points.Clone()}).ToArray();
                recipe.openCourts=(Bounds[])pattern.openCourts.Clone();
                var placements=new List<SettlementModulePlacement>(); var entrances=new List<SettlementEntrance>();
                foreach(var facility in d.facilities.Where(f=>f.count>0))
                {
                    var rows=pattern.rows.Where(r=>r.facility==facility.facility).ToArray();
                    if(rows.Sum(r=>r.capacity)<facility.count) throw new InvalidOperationException("布局容量不足："+facility.facility);
                    var variants=kit.modules.Where(m=>m.facility==facility.facility).OrderBy(m=>m.id,StringComparer.Ordinal).ToArray();
                    if(variants.Length==0) throw new InvalidOperationException("缺少设施美术："+facility.facility);
                    int left=facility.count;
                    // Fill rows in rounds so household groups grow together, instead of completing one dense block first.
                    for(int slot=0;left>0;slot++) foreach(var row in rows)
                    {
                        if(left==0) break;
                        if(slot>=row.capacity) continue;
                        string id=row.id+"/"+slot;
                        var module=string.IsNullOrEmpty(row.moduleId)?variants[Hash(request.seed,id)%variants.Length]:variants.SingleOrDefault(v=>v.id==row.moduleId);
                        if(module==null)throw new InvalidOperationException("地块指定的模块不属于对应设施："+row.id+" / "+row.moduleId);
                        float t=row.capacity==1 ? .5f : slot/(float)(row.capacity-1);
                        var p=Vector2.Lerp(row.start,row.end,t);
                        float yaw=row.facing+module.yawOffset;
                        if(module.entrance)
                        {
                            if(module.outward.sqrMagnitude<.001f) throw new InvalidOperationException("模型入口方向为空："+module.id);
                            yaw=row.facing-Mathf.Atan2(module.outward.x,module.outward.y)*Mathf.Rad2Deg;
                            var front=Quaternion.Euler(0,row.facing,0)*Vector3.forward;
                            if(row.explicitLaneJoin && row.capacity!=1)throw new InvalidOperationException("固定入户接点只适用于单地块。");
                            var join=row.explicitLaneJoin ? row.laneJoin : p+new Vector2(front.x,front.z)*row.laneDistance;
                            entrances.Add(new SettlementEntrance{moduleName=id,threshold=module.threshold,outward=module.outward,laneJoin=join});
                        }
                        placements.Add(new SettlementModulePlacement{name=id,group=row.district,prefab=module.prefab,
                            offset=new Vector3(p.x,0,p.y),yaw=yaw,scale=Vector3.one*module.scale,pathSurface=module.pathSurface,clearanceSlices=module.clearanceSlices});
                        foreach(var detail in kit.details.Where(v=>v.beside==facility.facility))
                        {
                            if(!detail.prefab || detail.scale<=0 || string.IsNullOrEmpty(detail.id))throw new InvalidOperationException("院落小件配置不完整。");
                            if(Hash(request.seed,id+detail.id)/(double)uint.MaxValue>=detail.chance)continue;
                            placements.Add(new SettlementModulePlacement{name=id+" detail "+detail.id,group=row.district,
                                prefab=detail.prefab,offset=new Vector3(p.x,0,p.y)+Quaternion.Euler(0,row.facing,0)*detail.offset,
                                yaw=row.facing+detail.yaw,scale=Vector3.one*detail.scale,foundation=false,
                                groundSupportPoints=(Vector3[])detail.supportPoints.Clone(),groundSupportMaterial=detail.supportMaterial});
                        }
                        left--;
                    }
                }
                if(request.dressing)
                {
                    foreach(var m in request.dressing.modules)
                    {
                        if(m==null || !m.prefab || string.IsNullOrWhiteSpace(m.name))throw new InvalidOperationException("作业区配置缺少模型或名称。");
                        placements.Add(new SettlementModulePlacement{name="Yard/"+m.name,group=m.group,prefab=m.prefab,
                            offset=m.offset,yaw=m.yaw,scale=m.scale,foundation=m.foundation,reserve=m.reserve,pathSurface=m.pathSurface,clearanceSlices=m.clearanceSlices,
                            groundSupportPoints=(Vector3[])m.groundSupportPoints.Clone(),groundSupportWidth=m.groundSupportWidth,groundSupportMaterial=m.groundSupportMaterial});
                    }
                    recipe.lanes=recipe.lanes.Concat(request.dressing.lanes.Select(l=>new SettlementLane{name=l.name,width=l.width,points=(Vector2[])l.points.Clone()})).ToArray();
                    recipe.openCourts=recipe.openCourts.Concat(request.dressing.openSpaces).ToArray();
                }
                // Optional household clutter must yield to circulation and required buildings.
                var bounds=placements.ToDictionary(p=>p.name,ProjectedBounds);
                var accepted=placements.Where(p=>!p.name.Contains(" detail ")).ToList();
                foreach(var detail in placements.Where(p=>p.name.Contains(" detail ")))
                {
                    var box=bounds[detail.name];
                    if(accepted.Any(p=>Overlap(box,bounds[p.name],.08f)))continue;
                    bool blocks=false;
                    foreach(var lane in recipe.lanes)for(int i=1;i<lane.points.Length;i++)
                    {
                        var a=lane.points[i-1];var b=lane.points[i];
                        var road=new Bounds(new Vector3((a.x+b.x)*.5f,0,(a.y+b.y)*.5f),new Vector3(Mathf.Abs(a.x-b.x)+lane.width,1,Mathf.Abs(a.y-b.y)+lane.width));
                        if(Overlap(box,road,.08f))blocks=true;
                    }
                    if(!blocks)accepted.Add(detail);
                }
                recipe.modules=accepted.ToArray(); recipe.entrances=entrances.ToArray();
                var rotation=Quaternion.Euler(0,request.orientation,0);var offset=new Vector3(request.offset.x,0,request.offset.y);
                Vector2 Point(Vector2 p){var v=rotation*new Vector3(p.x,0,p.y)+offset;return new Vector2(v.x,v.z);}
                foreach(var m in recipe.modules){m.offset=rotation*m.offset+offset;m.yaw+=request.orientation;}
                foreach(var e in recipe.entrances)e.laneJoin=Point(e.laneJoin);
                foreach(var l in recipe.lanes)l.points=l.points.Select(Point).ToArray();
                recipe.openCourts=recipe.openCourts.Select(c=>
                {
                    var x=rotation*Vector3.right*c.size.x;var z=rotation*Vector3.forward*c.size.z;
                    return new Bounds(rotation*c.center+offset,new Vector3(Mathf.Abs(x.x)+Mathf.Abs(z.x),c.size.y,Mathf.Abs(x.z)+Mathf.Abs(z.z)));
                }).ToArray();
                return recipe;
            }
            catch { UnityEngine.Object.DestroyImmediate(recipe); throw; }
        }

        static uint Hash(int seed,string key)
        {
            unchecked { uint h=2166136261u^(uint)seed; foreach(char c in key) h=(h^c)*16777619u; return h; }
        }
        static Bounds ProjectedBounds(SettlementModulePlacement p)
        {
            var obj=UnityEngine.Object.Instantiate(p.prefab);
            try
            {
                obj.transform.SetPositionAndRotation(p.offset,Quaternion.Euler(0,p.yaw,0));obj.transform.localScale=p.scale;
                return SettlementCompositionBaker.BoundsOf(obj);
            }
            finally{UnityEngine.Object.DestroyImmediate(obj);}
        }
        static bool Overlap(Bounds a,Bounds b,float tolerance)=>
            Mathf.Min(a.max.x,b.max.x)-Mathf.Max(a.min.x,b.min.x)>tolerance && Mathf.Min(a.max.z,b.max.z)-Mathf.Max(a.min.z,b.min.z)>tolerance;
    }
}
