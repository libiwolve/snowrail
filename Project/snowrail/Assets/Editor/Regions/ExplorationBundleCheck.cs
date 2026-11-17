using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class ExplorationBundleCheck
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            world.persist=false;world.Initialize();
            var plan=world.Plan;string before=JsonUtility.ToJson(plan),memory=JsonUtility.ToJson(world.Memory);
            string folder="../../美术/探险组合包/"+plan.worldId;Directory.CreateDirectory(folder);
            var region=world.initialRegions[0];
            var tree=world.LoadFacts(region.index).cells.First(c=>c.tree);
            var forest=Capture(world,plan.CellPosition(region.index,tree.column,tree.row,tree.height),4);
            Require(forest.forest.cells.Any(c=>c.sandboxTree),"真实林地缺少树记录");
            var trace=plan.traces.First(t=>!string.IsNullOrEmpty(t.relatedLegId));
            var freight=Capture(world,trace.position,0);
            Require(freight.traces.traces.Any(t=>t.id==trace.id&&t.relatedLegId==trace.relatedLegId),"货场丢失线路关联");
            Require(freight.traces.traces.Any(t=>t.footprintCells.Any(id=>!freight.context.Area.Cells.Any(c=>c.CellId==id))),"未覆盖跨局部范围的完整占地记录");
            var closure=plan.fallout.closures.First(c=>c.waterUnsafe);
            var site=plan.sites.Single(s=>s.id==closure.siteId);
            var fallout=Capture(world,plan.nature.cells[site.waterSource].position,12);
            Require(fallout.fallout.cells.Any(c=>c.waterUnsafe)&&fallout.fallout.supplyClosures.Any(c=>c.siteId==site.id),"污染取水或补给状态遗漏");
            Require(!fallout.context.MapEntrySuitable,"水面未保留下车拒绝");
            var damage=Capture(world,plan.routeDamage[0].position,0);
            Require(damage.routeDamage.damage.Any(),"断轨现场遗漏");
            var samples=new[]{forest,freight,fallout,damage};var names=new[]{"forest","freight","fallout","damage"};
            for(int i=0;i<samples.Length;i++){
                string json=samples[i].ToJson();Require(AtlasExplorationBundle.FromJson(json).ToJson()==json,"JSON往返改变数据");
                File.WriteAllText(folder+"/"+names[i]+".json",samples[i].ToJson(true));
            }
            Reject(forest,b=>b.forest.worldId="different-world");
            Reject(forest,b=>b.traces.areaId="different-area");
            Reject(forest,b=>b.schemaVersion=9);
            Reject(forest,b=>b.fallout.cells[0].cellId=b.fallout.cells[1].cellId);
            Reject(forest,b=>b.forest.cells=null);
            Reject(freight,b=>b.traces.traces[0].id="unrelated-place");
            Reject(damage,b=>b.routeDamage.damage[0].footprint=new[]{int.MaxValue});
            fallout.fallout.supplyClosures[0].waterUnsafe=false;
            freight.traces.traces[0].footprintCells[0]=-1;
            damage.routeDamage.damage[0].footprint[0]=-1;
            forest.forest.cells[0].sandboxTree=!forest.forest.cells[0].sandboxTree;
            var separate=AtlasFalloutContext.Capture(world,fallout.context);separate.supplyClosures[0].siteId="edited-copy";
            Require(before==JsonUtility.ToJson(plan),"返回副本修改了权威世界");
            Require(memory==JsonUtility.ToJson(world.Memory),"查询改变探索或路况知识");
            Require(!AtlasExplorationBundle.TryCapture(world,new Vector3(float.NaN,0,0),4,Vector2.zero,Vector2.up,1,"check",0,out var invalid,out var error)&&invalid==null&&error=="InvalidPosition","无效坐标未拒绝");
            File.WriteAllText(folder+"/passed.txt",plan.worldId+"\nPASS: forest/freight/fallout/route-damage; partial footprints; water refusal retained; JSON roundtrip; mismatched identity/version/cells/place rejected; independent copies; unchanged world and exploration memory.\nSaved-world Editor data check only; no map rebuild, travel run or exploration consumer integration.");
            Debug.Log("EXPLORATION_BUNDLE_PASS "+folder);
        }
        static AtlasExplorationBundle Capture(RegionAtlasWorld world,Vector3 position,int radius)
        {
            if(!AtlasExplorationBundle.TryCapture(world,position,radius,Vector2.zero,Vector2.up,1,"bundle-example-v1",0,out var bundle,out var error))
                throw new InvalidDataException(error);
            return bundle;
        }
        static void Reject(AtlasExplorationBundle source,Action<AtlasExplorationBundle> change)
        {
            var copy=AtlasExplorationBundle.FromJson(source.ToJson());change(copy);
            try{AtlasExplorationBundle.FromJson(JsonUtility.ToJson(copy));}catch(ArgumentException){return;}
            throw new InvalidDataException("无效组合包未拒绝");
        }
        static void Require(bool success,string message){if(!success)throw new InvalidDataException(message);}
    }
}
