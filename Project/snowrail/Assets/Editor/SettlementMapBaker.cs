using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Checks a generated town against the authoritative map, then registers its baked appearance.</summary>
    public static class SettlementMapBaker
    {
        [MenuItem("Snowrail/聚落/将选中生成配置烘焙并登记到地图")]
        public static void BakeSelected()
        {
            var request=Selection.activeObject as SettlementGenerationRequest;
            if(!request) throw new InvalidOperationException("请先选中聚落生成配置资产。");
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            var data=LoadMap(settings);
            string folder=SettlementGenerationPreview.Root+"/Map_"+request.siteId;
            var existing=settings.siteAppearances.FirstOrDefault(a=>a && a.centerCell==request.siteId);
            if(existing && AssetDatabase.GetAssetPath(existing)!=folder+"/Appearance.asset")
                throw new InvalidOperationException("此据点已有独立美术样板；请另选城镇，避免覆盖。" );
            if(!settings.settlementCatalog)throw new InvalidOperationException("请先配置聚落设定目录。");
            var recipe=SettlementRecipeGenerator.Generate(request);SettlementCompositionBaker.Result result=null;
            try
            {
                result=Prepare(request,recipe,data);
                Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                var origin=result.root.transform.position;
                var zones=result.footprints.Select((b,i)=>new PcgSiteZone{purpose="Generated town clearance "+i,bounds=b}).ToList();
                result.root.transform.position=Vector3.zero;
                var prefab=PrefabUtility.SaveAsPrefabAsset(result.root,folder+"/Town.prefab");
                var appearance=existing ? existing : ScriptableObject.CreateInstance<PcgSiteAppearance>();
                appearance.centerCell=request.siteId;appearance.position=origin;appearance.rotation=Vector3.zero;appearance.prefab=prefab;
                appearance.reservedCells=PcgFootprintCells.Cover(data,zones.Select(z=>z.bounds),data.Layout.Footprint(request.siteId));appearance.zones=zones.ToArray();
                appearance.treeTransitionWidth=request.dressing ? request.dressing.treeTransitionWidth : 0;
                appearance.treeEdgeDensity=request.dressing ? request.dressing.treeEdgeDensity : .15f;
                if(!existing)AssetDatabase.CreateAsset(appearance,folder+"/Appearance.asset");EditorUtility.SetDirty(appearance);
                SettlementGenerationPreview.SaveAsset(recipe,folder+"/Composition.asset");
                settings.siteAppearances=settings.siteAppearances.Where(a=>a.centerCell!=request.siteId).Concat(new[]{appearance}).ToArray();
                settings.settlementCatalog.sites=settings.settlementCatalog.sites.Where(b=>b.siteId!=request.siteId).Concat(new[]{
                    new SettlementBinding{siteId=request.siteId,displayName=request.layout.displayName,seed=request.seed,definition=request.definition}}).ToArray();
                EditorUtility.SetDirty(settings);EditorUtility.SetDirty(settings.settlementCatalog);
                var legacy=AssetDatabase.LoadAssetAtPath<PcgSettings>("Assets/Settings/PcgSettings.asset");
                if(legacy){EditorUtility.CopySerialized(settings,legacy);EditorUtility.SetDirty(legacy);}
                AssetDatabase.SaveAssets();PcgLayoutPreparation.Apply(data,settings);
                Selection.activeObject=appearance;
                Debug.Log("城镇已登记；后续聚落层重建会使用它。当前已打开的场景尚未重建。");
            }
            finally{if(result!=null)Object.DestroyImmediate(result.root);if(!AssetDatabase.Contains(recipe))Object.DestroyImmediate(recipe);}
        }
        public static MapData LoadMap(PcgSettings settings)
        {
            var map=MapDataLoader.LoadFromStreamingAssets();PcgClimate.Apply(map,settings.climate);
            PcgLakeBasin.Apply(map,settings);PcgBiome.Apply(map,settings.biome);PcgLayoutPreparation.Apply(map,settings);return map;
        }
        public static SettlementCompositionBaker.Result Prepare(SettlementGenerationRequest request,SettlementComposition recipe,MapData map)
        {
            var site=map.Layout.Settlements.centers.SingleOrDefault(c=>c.i==request.siteId);
            if(site==null || site.lost || !map.Settlements.TryGet(request.siteId,out var info) || info.Scale!=SettlementScale.Town)
                throw new InvalidOperationException("当前只生成统一设定中明确为Town的有人聚落（含起终点）。");
            var result=SettlementCompositionBaker.Build(recipe,map);
            try
            {
                SettlementGenerationChecks.Geometry(recipe,result,map);
                result.footprints.AddRange(recipe.openCourts.Select(b=>new Bounds(result.root.transform.position+b.center,b.size)));
                foreach(var renderer in result.root.GetComponentsInChildren<MeshRenderer>())
                    CheckSurface(map,SettlementGenerationChecks.Footprint(renderer.transform),renderer.name);
                foreach(var bounds in result.footprints)
                {
                    // Vegetation exclusion padding is not physical geometry; it may touch rail/water margins.
                    foreach(var other in map.Layout.Appearances.Where(a=>a.centerCell!=request.siteId))
                        if(other.zones.Any(z=>Overlap(bounds,z.bounds)))throw new InvalidOperationException("生成范围占用其他聚落外观。");
                    foreach(var other in map.Layout.Settlements.centers.Where(c=>c.i!=request.siteId))
                        foreach(int id in map.Layout.Footprint(other.i))
                        {var c=map.Layout.Cells[id];if(bounds.min.x-.9f<c.X && bounds.max.x+.9f>c.X && bounds.min.z-.9f<c.Z && bounds.max.z+.9f>c.Z)throw new InvalidOperationException("生成范围占用其他据点。");}
                    foreach(var scatter in map.Layout.Settlements.scatter ?? new SettlementLayer.ScatterDto[0])
                    {var c=map.Layout.Cells[scatter.i];if(bounds.min.x-.8f<c.X && bounds.max.x+.8f>c.X && bounds.min.z-.8f<c.Z && bounds.max.z+.8f>c.Z)throw new InvalidOperationException("生成范围占用零散住所。");}
                }
                var stationRow=request.layout.rows.First(r=>r.facility==SettlementFacility.Station);
                var station=recipe.modules.First(m=>m.name.StartsWith(stationRow.id+"/",StringComparison.Ordinal));
                var p=result.root.transform.position+station.offset;
                if(map.Placement.RailDistance(p.x,p.z,6)>4)throw new InvalidOperationException("车站离铁路过远，请调整布局朝向或偏移。");
                return result;
            }
            catch{Object.DestroyImmediate(result.root);throw;}
        }
        static void CheckSurface(MapData map,Vector2[] corners,string name)
        {
            int nx=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(corners[0],corners[1])/.3f));
            int nz=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(corners[0],corners[3])/.3f));
            for(int x=0;x<=nx;x++)for(int z=0;z<=nz;z++)
            {
                var p=corners[0]+(corners[1]-corners[0])*(x/(float)nx)+(corners[3]-corners[0])*(z/(float)nz);
                if(p.x<0||p.y<0||p.x>(map.Cols-1)*map.CellW||p.y>(map.Rows-1)*1.5f)throw new InvalidOperationException("模型超出地图："+name);
                if(map.Placement.RailDistance(p.x,p.y)<.62f)throw new InvalidOperationException("模型侵入铁路净空："+name);
                int row=Mathf.Clamp(Mathf.RoundToInt(p.y/1.5f),0,map.Rows-1),col=Mathf.Clamp(Mathf.RoundToInt(p.x/map.CellW-(row&1)*.5f),0,map.Cols-1);
                var c=map.Layout.Cells[row*map.Cols+col];
                var nearest=new[]{c.Index}.Concat(c.Neighbours).Select(id=>map.Layout.Cells[id]).OrderBy(n=>(n.X-p.x)*(n.X-p.x)+(n.Z-p.y)*(n.Z-p.y)).First();
                // FlatWet is a thin ground-level ice patch, not a river/lake basin; stone foundations still rest on terrain.
                if(nearest.IsRiver || nearest.IsLake)throw new InvalidOperationException("模型落在河湖："+name+" cell="+nearest.Index+" point="+p.ToString("F2"));
            }
        }
        static bool Overlap(Bounds a,Bounds b)=>a.min.x<b.max.x && a.max.x>b.min.x && a.min.z<b.max.z && a.max.z>b.min.z;
    }
}
