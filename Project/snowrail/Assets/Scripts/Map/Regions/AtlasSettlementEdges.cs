using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasSettlementEdges
    {
        public static AtlasSettlementEdge[] Select(RegionAtlasPlan plan,RegionAtlasProfile profile)
        {
            var cfg=profile.settlementEdges;if(!cfg.enabledLayer)return Array.Empty<AtlasSettlementEdge>();
            var field=new RegionAtlasField(plan,profile);var result=new List<AtlasSettlementEdge>();
            foreach(var site in plan.sites){
                var template=profile.Template(site.scale,site.livelihood,site.natureCell);int placed=0;
                var bounds=template.modules.Select(m=>ModuleBounds(m)).ToArray();
                float phase=RegionExpeditionGenerator.Random01(plan.seed,site.natureCell,0,204)*60;
                var towardStation=(site.railPosition-site.position).normalized;
                for(int k=0;k<18&&placed<cfg.Count(site.scale);k++){
                    float angle=(phase+k*137.5f)*Mathf.Deg2Rad;
                    var direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    if(Vector3.Dot(direction,towardStation)>.7f)continue;
                    var local=direction*(site.radius-cfg.footprintRadius-1.1f);
                    float clearance=cfg.footprintRadius+cfg.buildingGap;
                    if(bounds.Any(b=>HorizontalDistance(b,local)<clearance))continue;
                    var p=site.position+local;
                    if(result.Any(e=>e.siteId==site.id&&AtlasTracePlanner.Horizontal(e.position,p)<cfg.footprintRadius*2+1))continue;
                    if(!plan.Coordinates(p,out int ri,out int col,out int row)||ri!=site.regionIndex)continue;
                    if(!TryFootprint(site,p,ri,col,row,out var footprint))continue;
                    int variant=(site.natureCell+k)%cfg.fragments.Length;
                    result.Add(new AtlasSettlementEdge{id=site.id+"-edge-"+placed,siteId=site.id,regionIndex=ri,position=p,yaw=30+Mathf.Round((angle*Mathf.Rad2Deg)/60)*60,
                        variant=variant,footprint=footprint.Distinct().OrderBy(i=>i).ToArray()});placed++;
                }
                if(cfg.showEntrances && (site.scale=="City" || site.scale=="Town")){
                    var line=AtlasStationAccess.ServingLine(plan,site.id);
                    if(line==null || AtlasStationAccess.Entrance(plan,site,line,field.Sample).Count==0)continue;
                    foreach(float angle in new[]{20f,-20f,35f,-35f}){
                        var direction=Quaternion.Euler(0,angle,0)*towardStation;direction.y=0;direction.Normalize();
                        var local=direction*(site.radius-cfg.footprintRadius-1.1f);
                        var p=site.position+local;
                        if(bounds.Any(b=>HorizontalDistance(b,local)<cfg.footprintRadius+cfg.buildingGap) ||
                            result.Any(e=>AtlasTracePlanner.Horizontal(e.position,p)<cfg.footprintRadius*2+1))continue;
                        if(!plan.Coordinates(p,out int ri,out int col,out int row)||ri!=site.regionIndex||
                            !TryFootprint(site,p,ri,col,row,out var footprint))continue;
                        var facing=site.railPosition-p;facing.y=0;
                        result.Add(new AtlasSettlementEdge{id=site.id+"-entrance",siteId=site.id,regionIndex=ri,entrance=true,
                            position=p,yaw=Quaternion.LookRotation(facing).eulerAngles.y,variant=site.natureCell%cfg.entranceMarkers.Length,
                            footprint=footprint.Distinct().OrderBy(i=>i).ToArray()});
                        break;
                    }
                }
            }
            return result.ToArray();

            bool TryFootprint(AtlasSite site,Vector3 p,int ri,int col,int row,out List<int> footprint){
                footprint=new List<int>();bool valid=true;
                for(int dr=-2;dr<=2&&valid;dr++)for(int dc=-2;dc<=2;dc++){
                    var q=plan.CellPosition(ri,col+dc,row+dr,0);if(AtlasTracePlanner.Horizontal(q,p)>cfg.footprintRadius+plan.hexRadius)continue;
                    if(!plan.Coordinates(q,out int r,out int c,out int z)||r!=ri){valid=false;break;}
                    var cell=field.Sample(r,c,z);
                    if(cell.water||cell.siteId!=site.id||Mathf.Abs(cell.height-site.position.y)>.1f||
                        !string.IsNullOrEmpty(cell.traceId)||!string.IsNullOrEmpty(cell.impactId)||!string.IsNullOrEmpty(cell.reportId)||!string.IsNullOrEmpty(cell.sanctuaryId)||plan.InRailGap(q)||
                        plan.RailLines().Any(line=>RailDistance(line,q)<cfg.railClearance)){valid=false;break;}
                    footprint.Add((plan.regions[r].z*plan.cellRows+z)*plan.regionColumns*plan.cellColumns+plan.regions[r].x*plan.cellColumns+c);
                }
                return valid&&footprint.Count>0;
            }
        }
        static float RailDistance(Vector3[] line,Vector3 p)
        {
            float best=float.MaxValue;p.y=0;
            for(int i=1;i<line.Length;i++){var a=line[i-1];var b=line[i];a.y=b.y=0;var d=b-a;
                float t=Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(.00001f,d.sqrMagnitude));best=Mathf.Min(best,(p-a-t*d).sqrMagnitude);}
            return Mathf.Sqrt(best);
        }
        static float HorizontalDistance(Bounds bounds,Vector3 p){p.y=bounds.center.y;var nearest=bounds.ClosestPoint(p);return Vector3.Distance(p,nearest);}
        public static Bounds ModuleBounds(CompactSiteModule module)
        {
            var prefab=module.prefab;var bounds=new Bounds();bool first=true;
            var pose=Matrix4x4.TRS(module.offset,Quaternion.Euler(0,module.yaw,0),Vector3.one*module.scale);
            foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>()){
                var b=filter.sharedMesh.bounds;var matrix=pose*prefab.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                for(int i=0;i<8;i++){var point=matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                    if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);}
            }
            return bounds;
        }
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform root)
        {
            foreach(var edge in plan.settlementEdges??Array.Empty<AtlasSettlementEdge>()){
                if(edge.regionIndex!=region)continue;var go=UnityEngine.Object.Instantiate((edge.entrance?profile.settlementEdges.entranceMarkers:profile.settlementEdges.fragments)[edge.variant],root);
                go.name="聚落旧迹 ["+edge.id+"]";go.transform.SetPositionAndRotation(edge.position,Quaternion.Euler(0,edge.yaw,0));
            }
        }
    }
}
