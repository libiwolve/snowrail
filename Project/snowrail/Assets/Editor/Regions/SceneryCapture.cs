using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class SceneryCapture
    {
        public static bool OnlyScenery{get;private set;}
        public static void InstallAndBuild(){
            const string folder=RegionAtlasScene.Art+"/Scenery";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasSceneryProfile>(folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasSceneryProfile>();
                Material Mat(string name,Color color){var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);AssetDatabase.CreateAsset(m,folder+"/"+name+".mat");return m;}
                cfg.iceEdge=Mat("PressedIce",new Color(.64f,.82f,.87f));cfg.exposedRock=Mat("ColdShale",new Color(.33f,.38f,.40f));
                cfg.riverIceFace=AssetDatabase.LoadAssetAtPath<Material>(RegionAtlasScene.Art+"/Glacier/BlueIceBandV2.mat");
                cfg.riverIceLip=AssetDatabase.LoadAssetAtPath<Material>(RegionAtlasScene.Art+"/Glacier/OldGlacialIceV2.mat");
                AssetDatabase.CreateAsset(cfg,folder+"/Settings.asset");
            }
            p.scenery=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();OnlyScenery=true;
            try{RegionAtlasScene.Build();}finally{OnlyScenery=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera cam){
            string folder="../../美术/地区远征-自然风貌/"+plan.worldId;Directory.CreateDirectory(folder);
            var field=new RegionAtlasField(plan,world.profile);var counts=new Dictionary<AtlasAccent,int>();
            var shots=new Dictionary<AtlasAccent,(Vector3 focus,int neighbours)>();
            var lines=new List<string>{plan.worldId};
            foreach(var region in plan.regions){var f=region.landscapeFacts;
                lines.Add($"{region.id} {region.name} | natural={f.cells} lake={f.lakeCells} river={f.riverCells} wide={f.wideRiverCells} woodland={f.woodlandCells} relief={f.relief:F1}");}
            if(plan.regions.Sum(r=>r.landscapeFacts.cells)!=plan.nature.cells.Length||plan.regions.Sum(r=>r.landscapeFacts.lakeCells)!=plan.nature.cells.Count(c=>c.lake))
                throw new InvalidDataException("地区分界漏算或重复统计自然格。");
            foreach(var block in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(block.document.text);var picks=new List<(AtlasAccent kind,Vector3 p)>();
                foreach(var cell in data.cells){
                    var kind=AtlasSceneryView.At(plan,world.profile,data,field,cell);if(kind==AtlasAccent.None)continue;
                    counts.TryGetValue(kind,out int n);counts[kind]=n+1;
                    picks.Add((kind,plan.CellPosition(data.index,cell.column,cell.row,cell.height)));
                }
                foreach(var group in picks.GroupBy(t=>t.kind)){
                    string meshName=group.Key==AtlasAccent.LakeIce?"湖冰挤压脊":group.Key==AtlasAccent.RiverGravel?"冷河岸砾":"坡地露岩";
                    if(!block.visual.transform.Find(meshName))throw new InvalidDataException("实际地区无预期小景网格："+meshName);
                    foreach(var v in group){
                        int nearby=group.Count(g=>(g.p-v.p).sqrMagnitude<120);
                        if(!shots.TryGetValue(v.kind,out var prev)||nearby>prev.neighbours)shots[v.kind]=(v.p,nearby);
                    }
                }
            }
            var pos=cam.transform.position;var rot=cam.transform.rotation;float size=cam.orthographicSize;
            try{foreach(var item in shots){
                RegionSceneCapture.Frame(cam,item.Value.focus,6);RegionSceneCapture.Capture(cam,Path.Combine(folder,item.Key+".png"));
                lines.Add(item.Key+": "+counts[item.Key]+" cells in initial regions, photo at "+item.Value.focus);
            }}finally{cam.transform.SetPositionAndRotation(pos,rot);cam.orthographicSize=size;}
            File.WriteAllLines(Path.Combine(folder,"result.txt"),lines);
        }
    }
}
