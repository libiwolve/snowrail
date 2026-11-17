using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class ImpactSceneCapture
    {
        public static bool OnlyImpact{get;private set;}
        public static void InstallAndBuild(){
            string folder=RegionAtlasScene.Art+"/Impact";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasImpactProfile>(folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasImpactProfile>();
                Material Mat(string id,Color color){var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetColor("_BaseColor",color);AssetDatabase.CreateAsset(mat,folder+"/"+id+".mat");return mat;}
                cfg.ash=Mat("Ash",new Color(.24f,.27f,.28f));cfg.concrete=Mat("Concrete",new Color(.43f,.47f,.46f));cfg.rust=Mat("Rust",new Color(.31f,.22f,.17f));
                AssetDatabase.CreateAsset(cfg,folder+"/Settings.asset");
            }
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);p.impact=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            OnlyImpact=true;try{RegionAtlasScene.Build();}finally{OnlyImpact=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            if(plan.impacts.Length==0)throw new InvalidOperationException("没有满足干地与既有支线约束的弹坑候选。");
            var s=plan.impacts.Single();string folder="../../美术/地区远征-军事遗址/"+plan.worldId;Directory.CreateDirectory(folder);
            var field=new RegionAtlasField(plan,world.profile);var block=world.initialRegions.FirstOrDefault(r=>r.index==s.regionIndex);GameObject preview=null;
            AtlasRegionData data;
            if(block!=null)data=JsonUtility.FromJson<AtlasRegionData>(block.document.text);
            else{data=field.Generate(s.regionIndex);preview=new GameObject("军事遗址后续地区预览");var build=RegionAtlasVisuals.Build(plan,world.profile,data,field,preview.transform);while(build.MoveNext()){} }
            var neighbors=new System.Collections.Generic.List<GameObject>();
            var routeRegions=plan.legs[s.legIndex].spur.Select(point=>{plan.Coordinates(point,out int r,out _,out _);return r;}).Distinct();
            foreach(int r in routeRegions){if(r<0||r==s.regionIndex||world.initialRegions.Any(b=>b.index==r))continue;
                var other=new GameObject("军事线路邻区预览");neighbors.Add(other);var otherData=field.Generate(r);
                var build=RegionAtlasVisuals.Build(plan,world.profile,otherData,field,other.transform);while(build.MoveNext()){}
            }
            var pos=camera.transform.position;var rot=camera.transform.rotation;float size=camera.orthographicSize;
            try{
                RegionSceneCapture.Frame(camera,s.position,33);RegionSceneCapture.Capture(camera,Path.Combine(folder,"01-弹坑与军事残迹.png"));
                RegionSceneCapture.Frame(camera,s.basePosition,12);RegionSceneCapture.Capture(camera,Path.Combine(folder,"02-井口与破围栏.png"));
                var leg=plan.legs[s.legIndex];RegionSceneCapture.Frame(camera,(s.position+leg.spur.First())*.5f,Mathf.Max(48,Vector3.Distance(s.position,leg.spur.First())*.6f));
                RegionSceneCapture.Capture(camera,Path.Combine(folder,"03-连接主线的支线.png"));
                RegionSceneCapture.Frame(camera,s.stopPosition,20);RegionSceneCapture.Capture(camera,Path.Combine(folder,"04-停车点与断轨.png"));
            }finally{camera.transform.SetPositionAndRotation(pos,rot);camera.orthographicSize=size;}
            var route=plan.legs[s.legIndex];if(route.End(2)!=AtlasRouteEnd.BrokenTrack||!plan.InRailGap(route.spurBreakPosition)||
                Vector3.Distance(route.spur[0],route.fork)>.01f||Vector3.Distance(route.DriveLine(2).Last(),s.stopPosition)>.01f)
                throw new InvalidDataException("军事支线的分叉/断轨/停车数据不一致。");
            if(RegionAtlasPlan.Length(route.DriveLine(2))>=route.spurBreak-route.gapLength*.5f)throw new InvalidDataException("停车越过断口。");
            foreach(var cell in data.cells){if(cell.impactId!=s.id)continue;if(cell.water||cell.tree)throw new InvalidDataException("弹坑水域/树林冲突。");}
            world.persist=false;world.Initialize();
            if(!RegionAtlasExploration.TryCapture(world,s.position,12,Vector2.zero,Vector2.up,1,"impact",0,out var ctx,out var error)||!ctx.Area.Places.Any(p=>p.PlaceId==plan.worldId+"/"+s.id))throw new InvalidDataException("遗址接口失败 "+error);
            File.WriteAllText(Path.Combine(folder,"area.json"),ctx.ToJson(true));File.WriteAllText(Path.Combine(folder,"impact.json"),JsonUtility.ToJson(s,true));
            File.WriteAllText(Path.Combine(folder,"result.txt"),$"world={plan.worldId}; impact={s.id}; region={s.regionIndex}; leg={s.legIndex}; edited={s.footprint.Length}; branchFork/GAP/stop/clearance/exploration=PASS. Data check only; no full convoy replay, radiation simulation or nuclear damage gameplay.");
            if(preview)UnityEngine.Object.DestroyImmediate(preview);foreach(var go in neighbors)UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
