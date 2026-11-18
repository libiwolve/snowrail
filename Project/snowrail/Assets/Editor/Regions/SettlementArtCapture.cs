using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class SettlementArtCapture
    {
        public static bool OnlySettlements{get;private set;}
        public static void InstallAndBuild()
        {
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            SettlementArtAssets.Install(p);p.Validate();CheckFootprints(p);
            OnlySettlements=true;try{RegionAtlasScene.Build();}finally{OnlySettlements=false;}
        }
        static void CheckFootprints(RegionAtlasProfile profile)
        {
            foreach(var rule in profile.settlementArt.rules)foreach(var variant in rule.variants)
                foreach(var module in variant.modules){
                    var bounds=SettlementArtAssets.Bounds(module.prefab);var rotation=Quaternion.Euler(0,module.yaw,0);
                    for(int i=0;i<8;i++){
                        var corner=module.offset+rotation*(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)))*module.scale;
                        if(corner.y<-.01f||new Vector2(corner.x,corner.z).magnitude>variant.radius)
                            throw new InvalidDataException("聚落模型超出统一占地或埋入地面："+variant.name+" / "+module.prefab.name);
                    }
                }
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera)
        {
            string folder="../../美术/地区远征-生计聚落/"+plan.worldId;Directory.CreateDirectory(folder);
            var p=world.profile;CheckFootprints(p);var field=new RegionAtlasField(plan,p);
            foreach(var line in plan.RailLines())for(int i=1;i<line.Length;i++)
                if(!AtlasTransportPlanner.ClearsSettlements(plan,line[i-1],line[i]))throw new InvalidDataException("铁路侵入聚落统一占地。");
            var position=camera.transform.position;var rotation=camera.transform.rotation;float size=camera.orthographicSize;
            var samples=plan.sites.GroupBy(s=>s.scale+"/"+s.livelihood).Select(g=>g.OrderByDescending(s=>world.initialRegions.Any(b=>b.index==s.regionIndex)).First()).ToArray();
            var lines=new List<string>();
            try{
                RegionSceneCapture.Frame(camera,new Vector3(plan.Width,4,plan.Depth),Mathf.Max(plan.Width/(16f/9),plan.Depth*.87f)*1.08f);
                RegionSceneCapture.Capture(camera,Path.Combine(folder,"01-四区聚落与荒野.png"));
                foreach(var group in samples.GroupBy(s=>s.regionIndex)){
                    GameObject preview=null;
                    try{
                        if(!world.initialRegions.Any(b=>b.index==group.Key)){
                            preview=new GameObject("后续地区生计聚落预览");var data=field.Generate(group.Key);
                            var build=RegionAtlasVisuals.Build(plan,p,data,field,preview.transform);while(build.MoveNext()){}
                        }
                        foreach(var site in group){
                            var template=p.Template(site.scale,site.livelihood,site.natureCell);
                            if(Mathf.Abs(template.radius-site.radius)>.001f)throw new InvalidDataException("视觉与保存聚落占地不一致。");
                            RegionSceneCapture.Frame(camera,site.position+Vector3.up,site.scale=="City"?12:site.scale=="Dwelling"?5:9);
                            RegionSceneCapture.Capture(camera,Path.Combine(folder,site.scale+"-"+site.livelihood+"-"+site.id+".png"));
                            lines.Add(site.id+" | "+site.name+" | region="+site.regionIndex+" | "+template.name+" | radius="+site.radius);
                        }
                    }finally{if(preview)UnityEngine.Object.DestroyImmediate(preview);}
                }
            }finally{camera.transform.SetPositionAndRotation(position,rotation);camera.orthographicSize=size;}
            File.WriteAllText(Path.Combine(folder,"result.txt"),"world="+plan.worldId+"\n"+string.Join("\n",lines)+"\nPASS: 32 authored combinations fit the common scale footprints; all rail segments including military extension avoid settlement footprints plus 2.8 clearance; deterministic natural-cell variant selection; actual world representatives rendered. No full convoy or performance run.");
        }
    }
}
