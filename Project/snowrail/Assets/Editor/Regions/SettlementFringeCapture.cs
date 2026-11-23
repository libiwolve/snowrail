using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class SettlementFringeCapture
    {
        public static bool OnlyFringe{get;private set;}
        static string baseline;
        const string Output="../../美术/地区远征-聚落自然边缘";
        public static void InstallAndBuild(){
            baseline=Path.GetDirectoryName(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            string path=RegionAtlasScene.Art+"/SettlementFringe.asset";
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasSettlementFringeProfile>(path);
            if(!cfg){cfg=ScriptableObject.CreateInstance<AtlasSettlementFringeProfile>();AssetDatabase.CreateAsset(cfg,path);}
            p.settlementFringe=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(baseline+"/Expedition.unity");
            var before=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(before.document.text);
            Photos(plan,Camera.main,Output+"/before-"+plan.worldId);
            OnlyFringe=true;try{RegionAtlasScene.Build();}finally{OnlyFringe=false;}
        }
        static void Photos(RegionAtlasPlan plan,Camera camera,string folder){
            Directory.CreateDirectory(folder);
            foreach(string id in new[]{"site-n1487","site-n7096","site-n1935"}){
                var s=plan.sites.Single(x=>x.id==id);
                RegionSceneCapture.Frame(camera,s.position+Vector3.up,s.scale=="City"?16:12);
                RegionSceneCapture.Capture(camera,Path.Combine(folder,id+".png"));
            }
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder=Output+"/"+plan.worldId;Photos(plan,camera,folder);
            var oldPlan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(baseline+"/Atlas.json"));
            var oldField=new RegionAtlasField(oldPlan,world.profile);var field=new RegionAtlasField(plan,world.profile);
            int changed=0,addedTrees=0;float maxChange=0;
            foreach(var r in world.initialRegions){
                var oldData=JsonUtility.FromJson<AtlasRegionData>(File.ReadAllText(baseline+"/"+plan.regions[r.index].id+".json"));
                var data=JsonUtility.FromJson<AtlasRegionData>(r.document.text);
                for(int i=0;i<data.cells.Length;i++){
                    var a=oldData.cells[i];var b=data.cells[i];
                    if(a.height!=b.height){if(a.water||b.water)throw new InvalidDataException("自然边缘改变了水面");changed++;maxChange=Mathf.Max(maxChange,Mathf.Abs(a.height-b.height));}
                    if(a.tree!=b.tree){if(a.tree||string.IsNullOrEmpty(b.siteId))throw new InvalidDataException("出现非聚落边缘树木改动");addedTrees++;}
                }
            }
            // Protect actual authored model bounds and saved edge footprints, not just town centers.
            int supports=0;
            foreach(var s in plan.sites){
                foreach(var m in world.profile.Template(s.scale,s.livelihood,s.natureCell).modules){
                    var b=AtlasSettlementEdges.ModuleBounds(m);
                    for(int k=0;k<4;k++){var p=s.position+b.center+new Vector3((k%2==0?-1:1)*b.extents.x,0,(k<2?-1:1)*b.extents.z);
                        if(Mathf.Abs(oldField.HeightAt(p)-field.HeightAt(p))>.001f)throw new InvalidDataException("建筑支撑改变："+s.id);supports++;}
                }
            }
            foreach(var edge in plan.settlementEdges)foreach(int id in edge.footprint){
                int width=plan.regionColumns*plan.cellColumns;int col=id%width%plan.cellColumns,row=id/width%plan.cellRows;
                var a=oldField.Sample(edge.regionIndex,col,row);var b=field.Sample(edge.regionIndex,col,row);
                if(a.height!=b.height||b.tree)throw new InvalidDataException("旧迹占地支撑改变："+edge.id);
            }
            File.WriteAllText(Path.Combine(folder,"result.txt"),plan.worldId+"\nbaseline="+oldPlan.worldId+"\ninitialHeightChanges="+changed+"; maxDelta="+maxChange+"; addedFringeTrees="+addedTrees+
                "; protectedModuleCorners="+supports+"; water/edge supports=PASS. No full trip or performance run.");
        }
    }
}
