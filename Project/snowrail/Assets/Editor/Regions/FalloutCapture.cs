using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Snowrail.Map.PCG;
namespace Snowrail.ArtTools.Regions
{
    public static class FalloutCapture
    {
        public static bool OnlyFallout{get;private set;}
        public static void Build(){OnlyFallout=true;try{RegionAtlasScene.Build();}finally{OnlyFallout=false;}}
        public static void CaptureLatest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan p,Camera camera){
            if(p.fallout==null||p.fallout.closures.Length==0)throw new InvalidDataException("当前种子没有水源或补给失效实例");
            string folder="../../美术/地区远征-污染取水口/"+p.worldId;Directory.CreateDirectory(folder);
            var closure=p.fallout.closures.First(s=>s.waterUnsafe);
            var site=p.sites.Single(s=>s.id==closure.siteId);var zone=p.fallout.zones.Single(z=>z.sourceId==closure.sourceId);
            if(!zone.Fouled(site.waterSource)||!closure.hasMarker)throw new InvalidDataException("缺少相符取水源或封闭水口");
            // Each non-seed contaminated water cell must be downstream of contamination or part of its connected lake.
            foreach(int id in zone.waterCells){
                var c=p.nature.cells[id];
                if(!c.Wet)throw new InvalidDataException("干地被当成水体污染");
                if(zone.InPlume(c.position))continue;
                if(!p.nature.cells.Any(a=>zone.Fouled(a.id)&&(a.downstream==id||c.lake&&a.lake&&a.neighbours.Contains(id)&&Mathf.Abs(a.lakeSurface-c.lakeSurface)<.001f)))
                    throw new InvalidDataException("水体污染没有连通来源");
            }
            var field=new RegionAtlasField(p,world.profile);
            var preview=new GameObject("污染取水口所在地区预览");
            try{
                if(world.initialRegions.Any(b=>b.index==closure.markerRegion))preview.SetActive(false);
                else{var build=RegionAtlasVisuals.Build(p,world.profile,field.Generate(closure.markerRegion),field,preview.transform);while(build.MoveNext()){}}
                var focus=closure.marker+Vector3.up*.65f;camera.orthographic=true;camera.aspect=16f/9;camera.orthographicSize=1.7f;
                camera.transform.position=focus+Quaternion.Euler(0,closure.yaw,0)*new Vector3(2,3,-5);
                camera.transform.LookAt(focus);RegionSceneCapture.Capture(camera,folder+"/封闭取水口.png");
                RegionSceneCapture.Frame(camera,(site.position+zone.origin)*.5f,37);RegionSceneCapture.Capture(camera,folder+"/弹坑冰湖与住户.png");
            }finally{UnityEngine.Object.DestroyImmediate(preview);}
            world.persist=false;world.Initialize();
            if(!RegionAtlasExploration.TryCapture(world,p.nature.cells[site.waterSource].position,12,Vector2.zero,Vector2.up,1,"fallout",0,out var area,out var error))throw new InvalidDataException(error);
            var ctx=AtlasFalloutContext.Capture(world,area);
            // Isolated resource-rule probe: this actual lake currently has no sensitive resource entries.
            // Do not mutate geographic data merely to create a demonstration fish stock.
            var probe=new RegionCell{natureCell=site.waterSource,water=true,resources=(1<<p.nature.resourceIds.Length)-1};
            if(AtlasFalloutRules.UnusableResources(p,p.nature.cells[site.waterSource].position,probe)!=p.fallout.sensitiveMask)
                throw new InvalidDataException("污染没有隔离敏感资源与地质资源");
            if(!ctx.cells.Any(c=>c.waterUnsafe)||!ctx.supplyClosures.Any(s=>s.siteId==site.id)||
                !area.Area.Cells.Any(c=>c.RadiationBand=="Caution")||!area.Area.Places.Any(s=>s.PlaceId==p.worldId+"/"+site.id&&s.DesignStatus=="SupplySuspendedByLocalFallout"))
                throw new InvalidDataException("探险接收到的水与聚落失效状态不一致");
            var firstSite=p.sites.First(s=>s.id==p.legs[0].startSiteId);
            if(AtlasFalloutRules.Closure(p,firstSite.id)!=null||AtlasFalloutRules.Read(p,firstSite.position,firstSite.natureCell,false,out _,out _)!=PcgRadiationBand.OutsideLocalZone)
                throw new InvalidDataException("污染错误扩散至首站");
            File.WriteAllText(folder+"/area.json",area.ToJson(true));File.WriteAllText(folder+"/fallout-context.json",ctx.ToJson());
            File.WriteAllText(folder+"/result.txt",p.worldId+"\nclosed="+string.Join(",",p.fallout.closures.Select(s=>s.siteId))+"\nsource="+zone.sourceId+" waterCells="+zone.waterCells.Length+
                "\nintake="+site.waterSource+" marker="+closure.marker+" markerRegion="+closure.markerRegion+"\nPASS lake adjacency/downstream provenance; local hazard and supply context; first city outside local zone. No dose or resource consumption.");
        }
    }
}
