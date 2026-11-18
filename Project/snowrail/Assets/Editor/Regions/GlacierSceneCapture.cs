using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class GlacierSceneCapture
    {
        public static bool OnlyGlacier{get;private set;}
        public static void InstallAndBuild(){
            const string folder=RegionAtlasScene.Art+"/Glacier";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasGlacierProfile>(folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasGlacierProfile>();
                AssetDatabase.CreateAsset(cfg,folder+"/Settings.asset");
            }
            Material Mat(string id,Color c){string path=folder+"/"+id+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
                m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",c);AssetDatabase.CreateAsset(m,path);return m;}
            cfg.surface=Mat("OldGlacialIceV2",new Color(.76f,.84f,.85f));cfg.edge=Mat("BlueIceBandV2",new Color(.56f,.69f,.72f));cfg.crack=Mat("IceSeam",new Color(.35f,.51f,.55f));EditorUtility.SetDirty(cfg);
            p.glacier=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            OnlyGlacier=true;try{RegionAtlasScene.Build();}finally{OnlyGlacier=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-山地冰源/"+plan.worldId;Directory.CreateDirectory(folder);
            var field=new RegionAtlasField(plan,world.profile);var patches=new List<(Vector3 p,int source,int region)>();
            foreach(var r in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(r.document.text);int count=0;
                foreach(var cell in data.cells)if(AtlasGlacierView.At(plan,world.profile,data,field,cell)){
                    patches.Add((plan.CellPosition(data.index,cell.column,cell.row,cell.height),cell.natureCell,data.index));count++;
                }
                if(count>0&&!r.visual.transform.Find("冰川来源 · 露冰面"))throw new InvalidDataException("来源数据有露冰但实际地区缺网格");
            }
            if(patches.Count==0)throw new InvalidDataException("开局没有合适冰源，不能把模板当实际画面。");
            // Photograph an actual group with nearby source patches, rather than an isolated blue hex.
            var pick=patches.OrderByDescending(a=>patches.Count(b=>(a.p-b.p).sqrMagnitude<225)).First();
            RegionSceneCapture.Frame(camera,pick.p,10);RegionSceneCapture.Capture(camera,Path.Combine(folder,"冰源近景.png"));
            RegionSceneCapture.Frame(camera,pick.p,28);RegionSceneCapture.Capture(camera,Path.Combine(folder,"山地冰源全景.png"));
            var source=plan.nature.cells[pick.source];var chain=new List<int>();var seen=new HashSet<int>();int index=source.id;
            while(index>=0&&seen.Add(index)){
                chain.Add(index);if(plan.nature.cells[index].river||plan.nature.cells[index].lake)break;
                index=plan.nature.cells[index].downstream;
            }
            File.WriteAllText(Path.Combine(folder,"source.json"),JsonUtility.ToJson(source,true));
            File.WriteAllText(Path.Combine(folder,"result.txt"),plan.worldId+"\ninitialExposedCells="+patches.Count+"; sourceCells="+patches.Select(x=>x.source).Distinct().Count()+
                "\nphotoRegion="+pick.region+" source="+source.id+" cover="+source.glacierCover+" melt="+source.glacierMelt+"\ndrainage="+string.Join(" -> ",chain)+
                "\nInitial actual mesh capture; no terrain/water/route edits, no full-trip/performance run.");
        }
    }
}
