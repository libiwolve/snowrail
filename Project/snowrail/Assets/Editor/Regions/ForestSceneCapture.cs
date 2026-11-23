using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools.Regions
{
    public static class ForestSceneCapture
    {
        public static bool OnlyForest{get;private set;}
        const string Folder=RegionAtlasScene.Art+"/Forest";
        public static void InstallAndBuild()
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var config=AssetDatabase.LoadAssetAtPath<AtlasForestProfile>(Folder+"/Settings.asset");
            if(!config){
                config=ScriptableObject.CreateInstance<AtlasForestProfile>();
                config.templates=new PcgBiomeTreeTemplate[profile.nature.biome.Count];
                float[] heights={3.4f,1.1f,1.5f,1.7f,4.4f,4.2f,3.8f,3.5f,2.6f,1.6f};
                for(int i=0;i<config.templates.Length;i++){
                    int source=i==0?4:i;
                    string path=source==5?"Assets/Art/WinterJourneySource/Trees/Biome5Template.asset":
                        "Assets/Art/"+(source>=6&&source<=8?"WinterBirch":"WinterFringe")+"/Biome"+source+".asset";
                    var original=AssetDatabase.LoadAssetAtPath<PcgBiomeTreeTemplate>(path);
                    if(!original)throw new InvalidOperationException("缺少已完成的群落树模板："+path);
                    var template=UnityEngine.Object.Instantiate(original);template.source=profile.nature.biome;template.biome=i;
                    template.referenceHeight=heights[i];template.name=profile.nature.biome.NameOf(i);
                    AssetDatabase.CreateAsset(template,Folder+"/Biome"+i+".asset");config.templates[i]=template;
                }
                config.unclassified=config.templates[9];AssetDatabase.CreateAsset(config,Folder+"/Settings.asset");
                // Wet forest is not automatically a peat bog. Require wet, gentle land near a watercourse.
                var peat=profile.nature.biome.rules[8];peat.moisture=new Vector2(.58f,1);peat.maxSlope=.16f;peat.maxWaterDist=2;
                EditorUtility.SetDirty(profile.nature.biome);
            }
            profile.forest=config;EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
            OnlyForest=true;try{RegionAtlasScene.Build();}finally{OnlyForest=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera)
        {
            string folder="../../美术/地区远征-群落林相/"+plan.worldId;Directory.CreateDirectory(folder);
            var lines=new System.Collections.Generic.List<string>();
            var fields=world.initialRegions.Select(block=>JsonUtility.FromJson<AtlasRegionData>(block.document.text)).ToArray();
            var position=camera.transform.position;var rotation=camera.transform.rotation;float size=camera.orthographicSize;
            try{
                RegionSceneCapture.Frame(camera,new Vector3(plan.Width,4,plan.Depth),Mathf.Max(plan.Width/(16f/9),plan.Depth*.87f)*1.08f);
                RegionSceneCapture.Capture(camera,Path.Combine(folder,"01-四区林相.png"));
                foreach(var group in plan.nature.cells.GroupBy(c=>c.biome).OrderBy(g=>g.Key)){
                    int biome=group.Key;string name=world.profile.nature.biome.NameOf(biome);
                    var trees=fields.SelectMany(data=>data.cells.Where(c=>c.tree&&c.biome==biome).Select(cell=>new{data.index,cell})).ToArray();
                    lines.Add(name+": whole-world coarse cells="+group.Count()+"; initial-region trees="+trees.Length);
                    if(trees.Length==0)continue;
                    // Prefer the interior of a grove, so a close-up shows the actual local association.
                    var sample=trees.OrderByDescending(t=>plan.nature.cells[t.cell.natureCell].neighbours.Count(n=>plan.nature.cells[n].biome==biome))
                        .ThenByDescending(t=>plan.nature.cells[t.cell.natureCell].forest).First();
                    var p=plan.CellPosition(sample.index,sample.cell.column,sample.cell.row,sample.cell.height);
                    RegionSceneCapture.Frame(camera,p,13);RegionSceneCapture.Capture(camera,Path.Combine(folder,"群落-"+biome+"-"+name+".png"));
                }
            }finally{camera.transform.SetPositionAndRotation(position,rotation);camera.orthographicSize=size;}
            int checkedTrees=0;
            foreach(var data in fields)foreach(var cell in data.cells){
                if(!cell.tree)continue;
                if(cell.water||!string.IsNullOrEmpty(cell.siteId)||!string.IsNullOrEmpty(cell.traceId)||!string.IsNullOrEmpty(cell.reportId)||!string.IsNullOrEmpty(cell.impactId)||!string.IsNullOrEmpty(cell.sanctuaryId)||cell.sanctuaryRoad)
                    throw new InvalidDataException("群落植被侵入地点或水面。");
                int x=plan.regions[data.index].x*plan.cellColumns+cell.column,z=plan.regions[data.index].z*plan.cellRows+cell.row;
                float r=RegionExpeditionGenerator.Random01(plan.seed,x,z,8);
                var prefab=AtlasForestView.Choose(world.profile,cell.biome,r);
                if(!world.profile.forest.Template(cell.biome).prefabs.Contains(prefab))throw new InvalidDataException("树形与自然群落不一致。");
                checkedTrees++;
            }
            world.persist=false;world.Initialize();
            var first=fields.SelectMany(d=>d.cells.Where(c=>c.tree).Select(c=>new{d.index,cell=c})).First();
            var point=plan.CellPosition(first.index,first.cell.column,first.cell.row,first.cell.height);
            if(!RegionAtlasExploration.TryCapture(world,point,5,Vector2.zero,Vector2.up,1,"forest",0,out var area,out var error))throw new InvalidDataException(error);
            File.WriteAllText(Path.Combine(folder,"area.json"),area.ToJson(true));
            File.WriteAllText(Path.Combine(folder,"result.txt"),"world="+plan.worldId+"\n"+string.Join("\n",lines)+"\nPASS: "+checkedTrees+" tree placements use their biome templates and avoid shared clearances; exploration snapshot produced. No convoy replay or performance run.");
        }
    }
}
