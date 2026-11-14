using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    [Serializable]
    public sealed class PcgLandmarkPlacement
    {
        public string id;
        public int cellId;
        public int[] footprintCells;
        public Vector3 position;
        public float yaw,routeS,railDistance,groundRelief,radius;

        public static List<PcgLandmarkPlacement> Plan(MapData map,PcgWorldPresentation world,PcgLandmarkProfile profile,RailCurveSource rail,PcgLandscapeData landscape=null,IMapSurface surface=null,Func<PcgLandmarkPlacement,bool> additionalClearance=null)
        {
            profile.Validate();var result=new List<PcgLandmarkPlacement>();
            if(!profile.enabled)return result;
            if(rail.Curves.Count()!=1)throw new InvalidOperationException("地标配方需明确单一路线。");
            var curve=rail.Curves.First();var points=new Vector3[curve.p.Length/3];
            for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[3*i],curve.p[3*i+1],curve.p[3*i+2])-rail.RootOffset;
            var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
            var forest=world.vegetation;
            if(world.landscape&&(landscape==null||surface==null))throw new InvalidOperationException("地标净空与落地需要当前山系适生森林和同源地表。");
            if(surface!=null&&!ReferenceEquals(surface.Map,map))throw new InvalidOperationException("地标落地表面不是同一地图。");
            var trees=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,world.world.settings.biome,forest,0,0,map.Cols,map.Rows,landscape),forest);
            foreach(var request in profile.landmarks.Where(x=>x.enabled))
            {
                if(request.fixedAppearance)
                {
                    var fixedSite=request.fixedAppearance;
                    if(surface==null || fixedSite.centerCell<0 || fixedSite.centerCell>=map.Cells.Length || fixedSite.rotation!=Vector3.zero)
                        throw new InvalidOperationException("固定遗址需要同源地表、有效中心格和未旋转外观："+request.id);
                    var fixedBounds=PrefabBounds(fixedSite.prefab);fixedBounds.center+=fixedSite.position;
                    var covered=PcgFootprintCells.Cover(map,new[]{fixedBounds},Array.Empty<int>());
                    var reserved=new HashSet<int>(fixedSite.reservedCells);
                    if(covered.Any(id=>!reserved.Contains(id)) || fixedSite.reservedCells.Any(id=>id<0 || id>=map.Cells.Length))
                        throw new InvalidOperationException("固定遗址模型超出明确占地："+request.id);
                    foreach(int id in fixedSite.reservedCells)
                    {
                        var c=map.Cells[id];
                        if(c.HasWater || c.IsLake || map.Layout.IsSettlementCell(id) || map.Placement.Blocks(c.X,c.Z,false))
                            throw new InvalidOperationException("固定遗址与水面、聚落或线路冲突："+request.id);
                        if(!surface.TrySample(c.X,c.Z,out float y) || y>fixedSite.position.y+.02f || y<fixedBounds.min.y)
                            throw new InvalidOperationException("固定遗址基础与共同地表不符："+request.id);
                    }
                    foreach(var tree in trees)
                    {
                        var treeBounds=forest.Model(tree).bounds;
                        float crown=new Vector2(treeBounds.extents.x,treeBounds.extents.z).magnitude*tree.height/forest.referenceHeight+profile.treeMargin;
                        var padded=fixedBounds;padded.Expand(new Vector3(crown*2,0,crown*2));
                        if(tree.position.x>padded.min.x && tree.position.x<padded.max.x && tree.position.z>padded.min.z && tree.position.z<padded.max.z)
                            throw new InvalidOperationException("固定遗址与共同森林冲突："+request.id);
                    }
                    if(result.Any(p=>p.footprintCells.Any(reserved.Contains)))throw new InvalidOperationException("固定遗址与其他地标重叠。");
                    result.Add(new PcgLandmarkPlacement{id=request.id,cellId=fixedSite.centerCell,footprintCells=fixedSite.reservedCells,
                        position=fixedSite.position,yaw=0,routeS=spline.Project(fixedSite.position),radius=fixedBounds.extents.magnitude});
                    continue;
                }
                var bounds=PrefabBounds(request.prefab);
                float radius=new Vector2(Mathf.Max(Mathf.Abs(bounds.min.x),Mathf.Abs(bounds.max.x)),Mathf.Max(Mathf.Abs(bounds.min.z),Mathf.Abs(bounds.max.z))).magnitude;
                var candidates=new List<PcgLandmarkPlacement>();var seen=new HashSet<int>();
                float target=curve.length*request.routeFraction;
                for(float s=Mathf.Max(120,target-profile.routeSearchRadius);s<Mathf.Min(curve.length-120,target+profile.routeSearchRadius);s+=8)
                {
                    var anchor=spline.PositionAt(s);var forward=spline.PositionAt(s+.5f)-spline.PositionAt(s-.5f);forward.y=0;
                    var side=Vector3.Cross(Vector3.up,forward.normalized)*(request.leftSide?-1:1);
                    for(float offset=profile.minimumRailClearance+radius;offset<=profile.maximumOffset;offset+=4)
                    {
                        var wanted=anchor+side*offset;var cell=PcgWorldTerrainGeometry.SampleCell(map,wanted.x,wanted.z);
                        if(!seen.Add(cell.Index) || cell.HasWater || cell.IsLake || map.Placement.Blocks(cell.X,cell.Z,false,radius))continue;
                        float distance=map.Placement.RailDistance(cell.X,cell.Z,profile.maximumOffset+radius);
                        if(distance<profile.minimumRailClearance+radius || distance>profile.maximumOffset)continue;
                        var center=new Vector3(cell.X,cell.Height,cell.Z);float actualS=spline.Project(center);
                        if(Mathf.Abs(actualS-target)>profile.routeSearchRadius || result.Any(p=>Mathf.Abs(p.routeS-actualS)<profile.minimumRouteSeparation))continue;
                        if(cell.X-radius<0 || cell.Z-radius<0 || cell.X+radius>(map.Cols-1)*map.CellW || cell.Z+radius>(map.Rows-1)*1.5f)continue;
                        var ids=PcgFootprintCells.Cover(map,new[]{new Bounds(center,new Vector3(radius*2,1,radius*2))},new int[0]);
                        if(ids.Length==0 || ids.Any(id=>map.Cells[id].HasWater || map.Cells[id].IsLake || map.Layout.IsSettlementCell(id)))continue;
                        float Height(int id){var c=map.Cells[id];if(surface==null)return c.Height;if(!surface.TrySample(c.X,c.Z,out float y))throw new InvalidOperationException("地标范围超出当前地表。");return y;}
                        float low=ids.Min(Height),high=ids.Max(Height);
                        if(high-low>profile.maximumGroundRelief || high-low> -bounds.min.y)continue;
                        bool touchesTree=false;
                        foreach(var tree in trees)
                        {
                            var b=forest.Model(tree).bounds;
                            float crown=new Vector2(Mathf.Max(Mathf.Abs(b.min.x),Mathf.Abs(b.max.x)),Mathf.Max(Mathf.Abs(b.min.z),Mathf.Abs(b.max.z))).magnitude*tree.height/forest.referenceHeight;
                            float dx=tree.position.x-cell.X,dz=tree.position.z-cell.Z;
                            if(dx*dx+dz*dz<Mathf.Pow(radius+crown+profile.treeMargin,2)){touchesTree=true;break;}
                        }
                        if(touchesTree)continue;
                        var candidate=new PcgLandmarkPlacement{id=request.id,cellId=cell.Index,position=new Vector3(cell.X,high,cell.Z),
                            yaw=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg,routeS=actualS,railDistance=distance,groundRelief=high-low,radius=radius,footprintCells=ids};
                        if(additionalClearance==null||additionalClearance(candidate))candidates.Add(candidate);
                    }
                }
                var best=candidates.OrderBy(p=>Mathf.Abs(p.routeS-target)+3*Mathf.Abs(p.railDistance-request.preferredOffset)+p.groundRelief*30).ThenBy(p=>p.cellId).FirstOrDefault();
                if(best==null)throw new InvalidOperationException("地标无可用落点，保留世界不强塞："+request.id);
                result.Add(best);
            }
            return result;
        }
        public static Bounds PrefabBounds(GameObject prefab)
        {
            bool any=false;var result=new Bounds();
            foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh)continue;
                var b=filter.sharedMesh.bounds;var matrix=prefab.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                for(int i=0;i<8;i++)
                {
                    var p=matrix.MultiplyPoint3x4(b.center+new Vector3((i&1)==0?-b.extents.x:b.extents.x,(i&2)==0?-b.extents.y:b.extents.y,(i&4)==0?-b.extents.z:b.extents.z));
                    if(!any){result=new Bounds(p,Vector3.zero);any=true;}else result.Encapsulate(p);
                }
            }
            if(!any || result.min.y>=0)throw new InvalidOperationException("地标需要网格和向下延伸的基础："+prefab.name);
            return result;
        }
    }
}
