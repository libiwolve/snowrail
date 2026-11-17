using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class SettlementEdgeCapture
    {
        public static bool OnlyEdges{get;private set;}
        public static void InstallAndBuild()
        {
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            SettlementEdgeAssets.Install(p);
            foreach(var prefab in p.settlementEdges.fragments){
                var bounds=SettlementArtAssets.Bounds(prefab);
                for(int i=0;i<4;i++){var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,0,(i&2)==0?-1:1));
                    if(new Vector2(corner.x,corner.z).magnitude>p.settlementEdges.footprintRadius||bounds.min.y<-.04f)throw new InvalidDataException("旧损模型超出配置范围："+prefab.name);}
            }
            OnlyEdges=true;try{RegionAtlasScene.Build();}finally{OnlyEdges=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera)
        {
            var p=world.profile;var field=new RegionAtlasField(plan,p);var cfg=p.settlementEdges;
            string folder="../../美术/地区远征-聚落旧迹/"+plan.worldId;Directory.CreateDirectory(folder);
            foreach(var edge in plan.settlementEdges){
                var site=plan.sites.Single(s=>s.id==edge.siteId);
                if(AtlasTracePlanner.Horizontal(site.position,edge.position)+cfg.footprintRadius>site.radius)throw new InvalidDataException("旧迹扩大聚落范围。");
                foreach(int id in edge.footprint){int width=plan.regionColumns*plan.cellColumns;int rr=id/width,cc=id%width;
                    var cell=field.Sample(edge.regionIndex,cc%plan.cellColumns,rr%plan.cellRows);
                    if(cell.water||cell.tree||cell.siteId!=site.id||Mathf.Abs(cell.height-edge.position.y)>.1f)throw new InvalidDataException("旧迹与已有聚落事实不一致。");}
            }
            var samples=plan.sites.Where(s=>plan.settlementEdges.Any(e=>e.siteId==s.id)&&world.initialRegions.Any(b=>b.index==s.regionIndex)).ToArray();
            if(samples.Length==0)throw new InvalidDataException("开局地区未找到旧迹，不能完成实景检查。");
            var position=camera.transform.position;var rotation=camera.transform.rotation;float size=camera.orthographicSize;
            try{
                foreach(var site in samples){RegionSceneCapture.Frame(camera,site.position+Vector3.up,site.scale=="City"?12:site.scale=="Dwelling"?5:9);
                    RegionSceneCapture.Capture(camera,Path.Combine(folder,site.scale+"-"+site.livelihood+"-"+site.id+".png"));}
                var edge=plan.settlementEdges.First(e=>samples.Any(s=>s.id==e.siteId));RegionSceneCapture.Frame(camera,edge.position,3);
                RegionSceneCapture.Capture(camera,Path.Combine(folder,"01-聚落边缘残迹.png"));
            }finally{camera.transform.SetPositionAndRotation(position,rotation);camera.orthographicSize=size;}
            world.persist=false;world.Initialize();var sample=plan.settlementEdges[0];
            if(!RegionAtlasExploration.TryCapture(world,sample.position,3,Vector2.zero,Vector2.up,1,"settlement-edge",0,out var context,out var error)||
                !context.Area.Places.Any(place=>place.PlaceId==plan.worldId+"/"+sample.siteId))throw new InvalidDataException("旧迹没有归属原聚落："+error);
            File.WriteAllText(Path.Combine(folder,"area.json"),context.ToJson(true));
            File.WriteAllText(Path.Combine(folder,"result.txt"),"world="+plan.worldId+"; edges="+plan.settlementEdges.Length+"; sites="+plan.settlementEdges.Select(e=>e.siteId).Distinct().Count()+
                "; PASS dry/flat/treeless footprint, existing settlement identity, prefab extent, actual initial-region screenshots. No additional settlements, no event triggers, no full trip/performance check.\n"+
                string.Join("\n",plan.settlementEdges.GroupBy(e=>e.siteId).Select(g=>g.Key+"="+g.Count())));
        }
    }
}
