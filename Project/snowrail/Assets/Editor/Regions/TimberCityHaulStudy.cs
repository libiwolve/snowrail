using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class TimberCityHaulStudy
    {
        const string Output="../../美术/地区远征-林业城站口搬运";
        const string Config="Assets/Art/RegionAtlasV02/WatershedStudy/CityLogHaul.asset";
        public static void Preview()=>Capture(false);
        public static void Review()=>Capture(true);
        static AtlasLogHaulProfile Trial(RegionAtlasProfile p){
            var cfg=Object.Instantiate(p.logHaul);cfg.name="CityLogHaul";cfg.settlementScale="City";cfg.livelihood="forestry";
            cfg.label="锯木厂至站旁拖材雪迹";cfg.maximumLength=24;cfg.maximumRise=.45f;cfg.halfWidth=.4f;
            cfg.stationSteps=false;cfg.maximumLoadingRise=.65f;
            cfg.timberYards=new[]{0,1}.Select(i=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/RegionAtlasV02/SettlementArt/CitySawmills/Sawmill-"+i+".prefab")).ToArray();cfg.Validate();return cfg;
        }
        public static void Install(){
            if(!File.Exists(Output+"/preview.txt")||File.ReadAllLines(Output+"/preview.txt").Count(l=>l.Contains("cells, length="))!=2)throw new InvalidOperationException("先检查当前两城实际预览。");
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(CurrentSandbox.ProfilePath);
            if(AssetDatabase.LoadMainAssetAtPath(Config))throw new IOException("城市拖材配置已经存在。");
            var cfg=Trial(p);AssetDatabase.CreateAsset(cfg,Config);p.cityLogHaul=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            Capture(true);
        }
        static void Capture(bool installed){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部制作。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var cfg=installed?p.cityLogHaul:Trial(p);if(!cfg)throw new InvalidDataException("城市拖材配置缺失。");
            var notes=new List<string>{plan.worldId,"Static full-knowledge source-built later regions. No train drive or scene save."};
            var view=Object.FindObjectOfType<RegionAtlasView>();var cam=view.mapCamera;cam.aspect=16f/9;cam.orthographic=true;cam.cullingMask&=~(1<<31);
            try{
                foreach(var site in plan.sites.Where(s=>s.scale=="City"&&s.livelihood=="forestry")){
                    var data=field.Generate(site.regionIndex);var path=AtlasLogHaulPath.Find(plan,p,data,site,cfg);
                    notes.Add(site.id+" region="+site.regionIndex+" path="+(path==null?"none":path.Length+" cells, length="+RegionAtlasPlan.Length(path)));
                    if(site.id=="site-n8691")continue;
                    var root=new GameObject("城市拖材局部制作 "+site.id);
                    try{
                        var build=RegionAtlasVisuals.Build(plan,p,data,field,root.transform);while(build.MoveNext()){}
                        if(site.id=="site-n8742"){var neighbor=RegionAtlasVisuals.Build(plan,p,field.Generate(6),field,root.transform);while(neighbor.MoveNext()){} }
                        if(!installed){Frame(23);Photo("before-map");Frame(12);Photo("before-city");}
                        var holder=installed?root.transform.Find(cfg.label+" ["+site.id+"]")?.gameObject:AtlasLogHaulView.Build(cfg,site,path,root.transform);
                        if(!installed&&holder&&cfg.stationSteps)AtlasHaulSteps.Build(plan,p,cfg,data,site,path[path.Length-1],holder.transform);
                        if((path!=null)!=(holder!=null))throw new InvalidDataException("路径与正常生成不一致。");
                        if(holder){
                            foreach(var filter in holder.GetComponentsInChildren<MeshFilter>()){
                                var mesh=filter.sharedMesh;var vertices=mesh.vertices;var triangles=mesh.triangles;
                                for(int j=0;j<triangles.Length;j+=3){var center=(vertices[triangles[j]]+vertices[triangles[j+1]]+vertices[triangles[j+2]])/3;
                                    if(!plan.Coordinates(center,out int ri,out int x,out int z)||ri!=data.index||data.cells[z*plan.cellColumns+x].water||AtlasLateTraceSpace.RailDistance(plan,center)<1.25f)throw new InvalidDataException("搬运模型越出干地或铁路净空。");
                                    if(filter.name=="作业场拖橇压雪"||filter.name=="断续双橇痕"){
                                        var cell=data.cells[z*plan.cellColumns+x];if(cell.tree||Mathf.Abs(center.y-cell.groundHeight-.021f)>.009f)throw new InvalidDataException("雪迹离开实际干地顶面。");
                                    }
                                }
                            }
                            notes.Add("steps="+(holder.transform.Find("站旁搬运木踏步")!=null));
                            File.WriteAllText(Output+"/"+site.id+"-path.json",JsonUtility.ToJson(new Line{points=path},true));
                        }
                        string tag=installed?"saved":"after";Frame(23);Photo(tag+"-map");Frame(12);Photo(tag+"-city");
                        if(path!=null){RegionSceneCapture.Frame(cam,(path[0]+path.Last())*.5f,5);Photo(tag+"-haul");}
                        void Frame(float size)=>view.FrameSandbox(plan,field,size<20?(site.position+site.railPosition)*.5f:site.railPosition,size,true);
                        void Photo(string name){RegionSceneCapture.Capture(cam,Output+"/warmup.png");RegionSceneCapture.Capture(cam,Output+"/"+site.id+"-"+name+".png");}
                    }finally{
                        foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);}Object.DestroyImmediate(root);
                    }
                }
                File.WriteAllLines(Output+(installed?"/review.txt":"/preview.txt"),notes);Debug.Log(installed?"CITY_LOG_HAUL_REVIEWED":"CITY_LOG_HAUL_PREVIEWED");
            }finally{if(!installed)Object.DestroyImmediate(cfg);}
        }
        [Serializable] sealed class Line{public Vector3[] points;}
    }
}
