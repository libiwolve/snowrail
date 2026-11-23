using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class ForestPatchCapture
    {
        public static bool OnlyPatches{get;private set;}
        public static void CaptureLatest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            OnlyPatches=true;try{Capture(Object.FindObjectOfType<RegionAtlasWorld>(),Camera.main);}finally{OnlyPatches=false;}
        }
        public static void Build(){
            EditorSceneManager.OpenScene(RegionAtlasScene.Local+"/atlas-v6-C08367CE8B06/Expedition.unity");
            Capture(Object.FindObjectOfType<RegionAtlasWorld>(),Camera.main);
            OnlyPatches=true;try{RegionAtlasScene.Build();}finally{OnlyPatches=false;}
        }
        internal static void Capture(RegionAtlasWorld world,Camera camera){
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var field=new RegionAtlasField(plan,world.profile);
            var settings=world.profile.forest.patches;
            var cells=world.initialRegions.SelectMany(b=>JsonUtility.FromJson<AtlasRegionData>(b.document.text).cells.Select(c=>new {b.index,cell=c,p=plan.CellPosition(b.index,c.column,c.row,c.height)})).ToArray();
            // Same natural forest and route in both images, independent of the changed tree draw.
            var line=plan.legs[0].north;float length=RegionAtlasPlan.Length(line);
            var route=Enumerable.Range(0,41).Select(i=>AtlasRailGeometry.At(line,length*i/40)).ToArray();
            var available=cells.Where(t=>Array.IndexOf(settings.biomes,t.cell.biome)>=0&&!t.cell.water&&string.IsNullOrEmpty(t.cell.siteId)&&
                string.IsNullOrEmpty(t.cell.traceId)&&string.IsNullOrEmpty(t.cell.reportId)&&string.IsNullOrEmpty(t.cell.sanctuaryId)&&
                !t.cell.sanctuaryRoad&&!t.cell.sanctuaryRidge&&field.RailDistance(t.p)>2.6f).ToArray();
            var focus=route.Where(p=>plan.sites.All(s=>Flat(p,s.position)>s.radius+12))
                .OrderByDescending(p=>available.Where(t=>Flat(t.p,p)<16).Sum(t=>(settings.Factor(plan.seed,t.p,t.cell.biome)-1)*plan.nature.cells[t.cell.natureCell].forest)).First();
            string folder="../../美术/地区远征-林团/"+plan.worldId;Directory.CreateDirectory(folder);
            RegionSceneCapture.Frame(camera,focus,23);RegionSceneCapture.Capture(camera,folder+"/沿轨林团.png");
            RegionSceneCapture.Frame(camera,focus,11);RegionSceneCapture.Capture(camera,folder+"/林缘近处.png");
            RegionSceneCapture.CaptureJourneyInScene();
            int trees=cells.Count(t=>t.cell.tree),near=cells.Count(t=>t.cell.tree&&Flat(t.p,focus)<16);
            if(OnlyPatches||plan.forestPatchRevision==0){
                if(OnlyPatches&&(plan.forestPatches==null||plan.forestPatchRevision!=1))throw new InvalidDataException("林团设置未保存到世界。");
                // Stored field and actual future region sampling must agree, including shared reservations.
                foreach(var t in cells){
                    if(field.Sample(t.index,t.cell.column,t.cell.row).tree!=t.cell.tree)throw new InvalidDataException("保存后的植被与查询不一致。");
                    if(t.cell.tree&&(t.cell.water||!string.IsNullOrEmpty(t.cell.traceId)||!string.IsNullOrEmpty(t.cell.reportId)||
                        !string.IsNullOrEmpty(t.cell.impactId)||!string.IsNullOrEmpty(t.cell.routeDamageId)||t.cell.sanctuaryRoad||!string.IsNullOrEmpty(t.cell.sanctuaryId)||field.RailDistance(t.p)<=2.6f))
                        throw new InvalidDataException("树木侵入原有净空。");
                }
                foreach(var pole in plan.linePoles){
                    plan.Coordinates(pole.foot,out int ri,out int c,out int r);
                    if(field.Sample(ri,c,r).tree)throw new InvalidDataException("通信杆与林团占地冲突。");
                }
                world.persist=false;
                if(!RegionAtlasExploration.TryCapture(world,focus,8,Vector2.zero,Vector2.up,1,"forest-patches",0,out var area,out var error))
                    throw new InvalidDataException(error);
                var forest=AtlasForestContext.Capture(world,area);
                if(forest.cells.Length!=area.Area.Cells.Count)throw new InvalidDataException("林团附加数据漏格。");
                foreach(var c in forest.cells){
                    var cell=area.Area.Cells.Single(v=>v.CellId==c.cellId);
                    world.TryCell(cell.MapLocalCenter,out _,out var fact);
                    if(c.sandboxTree!=fact.tree||Mathf.Abs(c.patchMultiplier-plan.ForestPatchFactor(cell.MapLocalCenter,fact.biome))>.00001f)
                        throw new InvalidDataException("林团附加数据与沙盘不一致。");
                }
                File.WriteAllText(folder+"/forest-context.json",forest.ToJson());
            }
            File.WriteAllText(folder+"/result.txt",plan.worldId+" initialTrees="+trees+" focus="+focus+" treesWithin16="+near+
                "; patchRevision="+plan.forestPatchRevision+"; static map renders, no travel/performance run.");
        }
        static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;
    }
}
