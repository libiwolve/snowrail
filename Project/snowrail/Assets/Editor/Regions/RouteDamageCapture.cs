using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.Regions;
using Snowrail.Map.PCG;
namespace Snowrail.ArtTools.Regions
{
    public static class RouteDamageCapture
    {
        public static bool OnlyDamage{get;private set;}
        public static void RefreshWatershed(){
            var scene=File.ReadAllText(RegionAtlasScene.Local+"/WatershedStudy/latest.txt").Trim();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene);
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();bool persist=world.persist;
            world.persist=false;world.Initialize();var plan=world.Plan;
            if(!File.Exists(scene+".before-rail-remains"))File.Copy(scene,scene+".before-rail-remains");
            string folder=Path.GetDirectoryName(scene)+"/RailRemains-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            foreach(var block in world.initialRegions){
                var ids=plan.routeDamage.Where(d=>d.regionIndex==block.index).Select(d=>"["+d.id+"]").ToArray();
                foreach(var root in block.visual.GetComponentsInChildren<Transform>().Where(t=>ids.Any(id=>t.name.EndsWith(id))).ToArray())
                    UnityEngine.Object.DestroyImmediate(root.gameObject);
                var temp=new GameObject("断轨外观刷新");AtlasRouteDamageView.Build(plan,world.profile,block.index,world.Field,temp.transform);
                int n=0;foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,folder+"/"+block.index+"-"+n+++".asset");owner.transient=false;
                }
                while(temp.transform.childCount>0)temp.transform.GetChild(0).SetParent(block.visual.transform,false);
                UnityEngine.Object.DestroyImmediate(temp);
            }
            world.persist=persist;AssetDatabase.SaveAssets();
            if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene()))throw new IOException("断轨外观保存失败。");
            Capture(world,plan,Camera.main);
        }
        public static void CaptureWatershed(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/WatershedStudy/latest.txt").Trim());
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        public static void CaptureCurrent(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        public static void InstallAndBuild(){
            string folder=RegionAtlasScene.Art+"/RouteDamage";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasRouteDamageProfile>(folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasRouteDamageProfile>();
                Material Mat(string id,Color color){var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);AssetDatabase.CreateAsset(m,folder+"/"+id+".mat");return m;}
                cfg.concrete=Mat("OldRetainingStone",new Color(.36f,.39f,.39f));cfg.rust=Mat("BrokenRail",new Color(.34f,.25f,.2f));cfg.charredWood=Mat("CharredSleepers",new Color(.15f,.16f,.16f));
                AssetDatabase.CreateAsset(cfg,folder+"/Settings.asset");
            }
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);p.routeDamage=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            OnlyDamage=true;try{RegionAtlasScene.Build();}finally{OnlyDamage=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-断路现场/"+plan.worldId;Directory.CreateDirectory(folder);
            var lines=new List<string>{"world="+plan.worldId};var field=new RegionAtlasField(plan,world.profile);
            int expected=plan.legs.Sum(l=>Enumerable.Range(0,3).Count(c=>l.BreakArc(c)>0));
            Require(plan.routeDamage.Length==expected,"有断路未生成对应现场。");
            world.persist=false;world.Initialize();
            var previews=new List<GameObject>();var position=camera.transform.position;var rotation=camera.transform.rotation;
            float size=camera.orthographicSize,fov=camera.fieldOfView;bool ortho=camera.orthographic;int mask=camera.cullingMask;
            camera.cullingMask&=~(1<<31); // Authoring photos, not an exploration-fog reveal in the saved game.
            try{
                foreach(var damage in plan.routeDamage){
                    if(!world.initialRegions.Any(b=>b.index==damage.regionIndex)&&!previews.Any(g=>g.name=="断路地区"+damage.regionIndex)){
                        var go=new GameObject("断路地区"+damage.regionIndex);previews.Add(go);var data=field.Generate(damage.regionIndex);
                        var build=RegionAtlasVisuals.Build(plan,world.profile,data,field,go.transform);while(build.MoveNext()){}
                    }
                    var leg=plan.legs[damage.legIndex];Require(leg.End(damage.choice)==AtlasRouteEnd.BrokenTrack,"现场与线路状态不一致。");
                    Require(Vector3.Distance(leg.DriveLine(damage.choice).Last(),damage.stopPosition)<.001f,"现场停车点偏移。");
                    Require(!plan.InRailGap(damage.stopPosition),"停车点进入断口。");
                    if(damage.kind==AtlasRouteDamageKind.MilitaryBlast)Require(plan.impacts.Any(i=>i.id==damage.relatedImpactId&&i.legIndex==damage.legIndex),"爆炸断路缺少军事遗址依据。");
                    float arc=leg.BreakArc(damage.choice);
                    for(float probe=Mathf.Max(0,arc-damage.radius-leg.stopBeforeGap-2);probe<arc-damage.radius;probe+=.4f){
                        var point=AtlasRailGeometry.At(leg.Branch(damage.choice),probe);
                        Require(field.HeightAt(point)<point.y+.15f,"从停车点到断口的保留线路被地形掩埋。");
                    }
                    foreach(int id in damage.footprint){
                        int width=plan.regionColumns*plan.cellColumns,row=id/width,col=id%width,ri=row/plan.cellRows*plan.regionColumns+col/plan.cellColumns;
                        var cell=field.Sample(ri,col%plan.cellColumns,row%plan.cellRows);
                        Require(cell.routeDamageId==damage.id&&!cell.tree,"断口身份或净空不一致。");
                        Require(plan.InRailGap(plan.CellPosition(ri,col%plan.cellColumns,row%plan.cellRows,0)),"断口记录超出已有阻断范围。");
                    }
                    Require(UnityEngine.Object.FindObjectsOfType<Transform>().Any(t=>t.name.EndsWith("["+damage.id+"]")),"实际场景没有断路表现。");
                    Require(RegionAtlasExploration.TryCapture(world,damage.position,10,Vector2.zero,Vector2.up,1,"route-damage-v1",0,out var area,out var error),error);
                    PcgExplorationContext.FromJson(area.ToJson());var extra=AtlasRouteDamageContext.Capture(world,area);
                    Require(extra.damage.Any(d=>d.id==damage.id),"局部交接丢失断路。");
                    File.WriteAllText(Path.Combine(folder,damage.id+"-area.json"),area.ToJson(true));File.WriteAllText(Path.Combine(folder,damage.id+"-damage.json"),JsonUtility.ToJson(extra,true));
                    camera.orthographic=true;RegionSceneCapture.Frame(camera,damage.position,19);
                    RegionSceneCapture.Capture(camera,Path.Combine(folder,damage.id+"-俯视.png"));
                    camera.orthographic=false;camera.fieldOfView=58;
                    var eye=damage.stopPosition+Vector3.up*1.35f;camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(damage.position+Vector3.up*.4f-eye));
                    RegionSceneCapture.Capture(camera,Path.Combine(folder,damage.id+"-停车处.png"));
                    lines.Add(damage.id+" kind="+damage.kind+" region="+damage.regionIndex+" footprint="+damage.footprint.Length+" relatedImpact="+damage.relatedImpactId);
                    var report=new AtlasReport{legIndex=damage.legIndex,choice=damage.choice,source="断路专项检查"};
                    Require(AtlasRouteIntel.Text(plan,report).Contains(damage.Summary),"路况文字没有使用同源断路信息。");
                }
            }finally{
                camera.cullingMask=mask;camera.orthographic=ortho;camera.fieldOfView=fov;camera.orthographicSize=size;camera.transform.SetPositionAndRotation(position,rotation);
                foreach(var go in previews)UnityEngine.Object.DestroyImmediate(go);
            }
            lines.Add("PASS: closure identity, existing stop, gap footprint/tree clearance, actual scene, local exploration + companion JSON, report wording. No new route closures, no repair/radiation simulation, no full-trip or performance rerun.");
            File.WriteAllLines(Path.Combine(folder,"result.txt"),lines);
        }
        static void Require(bool value,string message){if(!value)throw new InvalidDataException(message);}
    }
}
